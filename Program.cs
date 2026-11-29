using System.Management;
using System.Drawing;
using System.Text;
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

    private readonly Dictionary<string, string> _reportData = new();
    private readonly Font _boldFont = new("Segoe UI", 10f, FontStyle.Bold);

    public InstallDateForm()
    {
        Text = "When I Installed Windows?";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(600, 380);
        Font = new Font("Segoe UI", 10f);

        var registryDate = TryReadFromRegistry();
        var wmiDate = TryReadFromWmi();
        var sourceOsDate = TryReadFromSetupSourceOs();

        var absoluteEarliest = PickEarliest(PickEarliest(registryDate, wmiDate), sourceOsDate);

        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 9,
            Padding = new Padding(16)
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));

        AddRow(table, 0, "Windows version:", GetProductName() ?? "unavailable");
        AddRow(table, 1, "Architecture:", Environment.Is64BitOperatingSystem ? "64-bit" : "32-bit");
        AddRow(table, 2, "Install date (registry):", FormatDate(registryDate));
        AddRow(table, 3, "Install date (WMI):", FormatDate(wmiDate));
        AddRow(table, 4, "Earliest install (Source OS):", FormatDate(sourceOsDate));
        AddRow(table, 5, "Absolute earliest detected:", FormatDate(absoluteEarliest));
        AddRow(table, 6, "BIOS release date:", GetBiosDate() ?? "unavailable");
        AddRow(table, 7, "Time since last boot:", GetUptimeText());

        var copyButton = new Button
        {
            Text = "Copy report",
            Dock = DockStyle.Bottom,
            Height = 40,
            FlatStyle = FlatStyle.System
        };
        copyButton.Click += (_, _) => CopyReportToClipboard();

        Controls.Add(copyButton);
        Controls.Add(table);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _boldFont.Dispose();
        }
        base.Dispose(disposing);
    }

    private void AddRow(TableLayoutPanel table, int row, string label, string value)
    {
        _reportData[label] = value;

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
            Font = _boldFont
        }, 1, row);
    }

    private void CopyReportToClipboard()
    {
        var sb = new StringBuilder();
        sb.AppendLine("When I Installed Windows? Report");
        sb.AppendLine(new string('-', 40));
        foreach (var kvp in _reportData)
        {
            sb.AppendLine($"{kvp.Key,-30} {kvp.Value}");
        }

        try
        {
            Clipboard.SetText(sb.ToString());
            MessageBox.Show("Report copied to clipboard.", "WIIW", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to copy report: {ex.Message}", "WIIW", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static RegistryKey OpenLocalMachine64() =>
        RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);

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
        using var baseKey = OpenLocalMachine64();
        using var key = baseKey.OpenSubKey(RegistryKeyPath);
        if (key?.GetValue("ProductName") is not string name)
            return null;

        var displayVersion = key.GetValue("DisplayVersion") as string;
        var build = key.GetValue("CurrentBuildNumber") as string;
        var ubr = key.GetValue("UBR") is int ubrValue ? ubrValue.ToString() : null;

        if (int.TryParse(build, out var buildNumber) && buildNumber >= 22000)
        {
            name = name.Replace("Windows 10", "Windows 11", StringComparison.OrdinalIgnoreCase);
        }

        var parts = new List<string> { name };
        if (!string.IsNullOrEmpty(displayVersion)) parts.Add(displayVersion);

        if (!string.IsNullOrEmpty(build))
        {
            parts.Add(string.IsNullOrEmpty(ubr) ? $"build {build}" : $"build {build}.{ubr}");
        }

        return string.Join(", ", parts);
    }

    private static string? GetBiosDate()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT ReleaseDate FROM Win32_BIOS");
            using var results = searcher.Get();
            foreach (var bios in results)
            {
                using (bios)
                {
                    if (bios["ReleaseDate"] is string raw)
                    {
                        var dt = ManagementDateTimeConverter.ToDateTime(raw);
                        return dt.ToString("yyyy-MM-dd");
                    }
                }
            }
        }
        catch (ManagementException)
        {
        }
        return null;
    }

    private static string GetUptimeText()
    {
        var uptime = TimeSpan.FromMilliseconds(Environment.TickCount64);
        return $"{uptime.Days} d {uptime.Hours} h {uptime.Minutes} m";
    }

    private static DateTimeOffset? TryReadFromRegistry()
    {
        using var baseKey = OpenLocalMachine64();
        using var key = baseKey.OpenSubKey(RegistryKeyPath);
        if (key?.GetValue(RegistryValueName) is not int seconds || seconds <= 0)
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
            using var searcher = new ManagementObjectSearcher("SELECT InstallDate FROM Win32_OperatingSystem");
            using var results = searcher.Get();
            foreach (var os in results)
            {
                using (os)
                {
                    if (os["InstallDate"] is not string raw)
                        continue;
                    return new DateTimeOffset(ManagementDateTimeConverter.ToDateTime(raw));
                }
            }
        }
        catch (ManagementException)
        {
        }
        return null;
    }

    private static DateTimeOffset? TryReadFromSetupSourceOs()
    {
        try
        {
            using var baseKey = OpenLocalMachine64();
            using var setupKey = baseKey.OpenSubKey(@"SYSTEM\Setup");
            if (setupKey == null) return null;

            DateTimeOffset? oldestDate = null;
            foreach (var subKeyName in setupKey.GetSubKeyNames())
            {
                if (!subKeyName.StartsWith("Source OS", StringComparison.OrdinalIgnoreCase))
                    continue;

                using var sourceOsKey = setupKey.OpenSubKey(subKeyName);
                if (sourceOsKey == null)
                    continue;

                var rawValue = sourceOsKey.GetValue(RegistryValueName);
                if (rawValue is not int)
                {
                    using var nestedKey = sourceOsKey.OpenSubKey(@"Microsoft\Windows NT\CurrentVersion");
                    rawValue = nestedKey?.GetValue(RegistryValueName);
                }

                if (rawValue is int seconds && seconds > 0)
                {
                    try
                    {
                        var date = DateTimeOffset.FromUnixTimeSeconds(seconds);
                        if (oldestDate == null || date < oldestDate)
                            oldestDate = date;
                    }
                    catch (ArgumentOutOfRangeException)
                    {
                    }
                }
            }
            return oldestDate;
        }
        catch (Exception)
        {
            return null;
        }
    }
}
