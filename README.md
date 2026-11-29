# When I Installed Windows?

A simple, lightweight Windows utility to check when your OS was actually installed.

<img width="602" height="376" alt="image" src="https://github.com/user-attachments/assets/71ef0309-69e4-4725-bcd9-d69e791095fe" />


## Why?
Major Windows feature updates overwrite the standard installation date in the registry and WMI. Wiiw checks the current registry, WMI, and hidden `SYSTEM\Setup\Source OS` upgrade history keys to find when Windows was originally installed.

## What it shows
- Windows edition, version, and full build number (including UBR)
- OS architecture (32-bit / 64-bit)
- Registry install date & WMI install date
- Likely original install date
- BIOS release date
- System uptime
- One-click **Copy report** button to copy everything to the clipboard

## Building from source
Requires .NET 8.0 SDK on Windows:

```bash
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

## Disclaimer
Read-only tool. It only reads system info from the Registry and WMI—doesn't touch any files or send anything over the network. Provided as-is under the [Apache License 2.0](LICENSE).

