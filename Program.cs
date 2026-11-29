using System.Management;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Wiiw;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new InstallDateForm());
    }
}

internal sealed class InstallDateForm : Form
{
    private const string RegistryKeyPath = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion";
    private const string RegistryValueName = "InstallDate";

    public InstallDateForm()
    {
        Text = "When i installed windows?";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(560, 240);
        Font = new Font("Segoe UI", 10f);

        var registryDate = TryReadFromRegistry();
        var wmiDate = TryReadFromWmi();
        var mostReliable = PickEarliest(registryDate, wmiDate);

        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 5,
            Padding = new Padding(16)
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));

        AddRow(table, 0, "Windows version:", GetProductName() ?? "unavailable");
        AddRow(table, 1, "Install date (registry):", FormatDate(registryDate));
        AddRow(table, 2, "Install date (WMI):", FormatDate(wmiDate));
        AddRow(table, 3, "Likely original install:", FormatDate(mostReliable));
        AddRow(table, 4, "Time since last boot:", GetUptimeText());

        Controls.Add(table);
    }

    private static void AddRow(TableLayoutPanel table, int row, string label, string value)
    {
        table.Controls.Add(new Label
        {
            Text = label,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Padding = new Padding(0, 6, 0, 6)
        }, 0, row);

        table.Controls.Add(new Label
        {
            Text = value,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Padding = new Padding(0, 6, 0, 6),
            Font = new Font("Segoe UI", 10f, FontStyle.Bold)
        }, 1, row);
    }

    private static string FormatDate(DateTimeOffset? value)
    {
        if (value is null)
            return "unavailable";
        return value.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss") + " local";
    }

    private static DateTimeOffset? PickEarliest(DateTimeOffset? a, DateTimeOffset? b)
    {
        if (a is null) return b;
        if (b is null) return a;
        return a.Value <= b.Value ? a : b;
    }

    private static string? GetProductName()
    {
        using var key = Registry.LocalMachine.OpenSubKey(RegistryKeyPath);
        if (key?.GetValue("ProductName") is not string name)
            return null;

        var displayVersion = key.GetValue("DisplayVersion") as string;
        var build = key.GetValue("CurrentBuildNumber") as string;

        var parts = new List<string> { name };
        if (!string.IsNullOrEmpty(displayVersion)) parts.Add(displayVersion);
        if (!string.IsNullOrEmpty(build)) parts.Add("build " + build);
        return string.Join(", ", parts);
    }

    private static string GetUptimeText()
    {
        var uptime = TimeSpan.FromMilliseconds(Environment.TickCount64);
        return $"{uptime.Days} d {uptime.Hours} h {uptime.Minutes} m";
    }

    private static DateTimeOffset? TryReadFromRegistry()
    {
        using var key = Registry.LocalMachine.OpenSubKey(RegistryKeyPath);
        if (key?.GetValue(RegistryValueName) is not int seconds)
            return null;
        try
        {
            return DateTimeOffset.FromUnixTimeSeconds(seconds);
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    private static DateTimeOffset? TryReadFromWmi()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(
                "SELECT InstallDate FROM Win32_OperatingSystem");
            foreach (var os in searcher.Get())
            {
                if (os["InstallDate"] is not string raw)
                    continue;
                return new DateTimeOffset(ManagementDateTimeConverter.ToDateTime(raw));
            }
        }
        catch (ManagementException)
        {
        }
        return null;
    }
}
