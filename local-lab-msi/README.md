# PrintTray 1.4.1 Local Lab — Windows x64 MSI

Unsigned, current-user GUI pilot. Use a disposable standard account on a Windows x64 lab PC. Follow your organisation’s unsigned-software approval process; do not disable protections or elevate. Nothing auto-starts. No separate .NET installation required. No drivers are supplied.

## GUI-only acceptance (no live printer changes)
1. Exit any already running PrintTray using its window menu → Exit. Double-click the MSI normally as the test user. Open **PrintTray Local Lab** from Start. Accept the lab warning. Check the initial setup screen, open Logs, return to My printers, minimize and restore from the tray. Refresh is read-only. Close hides the window; use **… → Exit** before upgrading or uninstalling.
2. The first accepted normal launch creates a blank `%LOCALAPPDATA%\SchoolPrint-LocalLab\config\lab-printers.txt` if missing. Edit it in Notepad: UTF-8, one complete authorised `\\server\share` per actual line, no comments or JSON. Save and click Refresh. Check search and Escape. A blank/invalid/missing list does not withdraw printers. Start, refresh, search, repair and uninstall must not silently add, adopt or disconnect printers. Install/Apply, Reinstall and Simulate withdrawal are explicit live operations; do not confirm them during GUI-only tests. Existing portable lab ownership/logs under `%LOCALAPPDATA%\SchoolPrint-LocalLab\1.3` are deliberately retained; use a fresh account to avoid old state.
3. Optional GUI smoke: in the interactive lab account run the following PowerShell. It uses disposable data, not the live spooler, and writes a report and screenshots. For the 250% scaling test, add ` 240` after the quoted output path in the argument string.

```powershell
$exe = "$env:LOCALAPPDATA\Programs\PrintTray Local Lab\SchoolPrint.LocalLab.exe"
$out = Join-Path $env:TEMP ('PrintTraySmoke-' + [guid]::NewGuid())
$p = Start-Process $exe -ArgumentList ('--ui-smoke "' + $out + '"') -Wait -PassThru
Get-Content (Join-Path $out 'result.txt')
if ($p.ExitCode -ne 0) { throw "Smoke failed: $($p.ExitCode)" }
```

4. With a known test entry saved, exit the app, repair, relaunch and verify the entry survived. Uninstall **PrintTray Local Lab** from Installed apps. Check the shortcut and executable are gone, and the edited file and existing printer connections remain. Uninstall has no printer-removal action. Explicit live testing, if wanted, requires authorised disposable shares and approved pre-staged drivers. Never test withdrawal on production queues.

## Rebuild on Linux
Extract the source ZIP, change into its root and run `bash build.sh "$PWD/PrintTray-LocalLab-1.4.1-x64.msi"` (new output path). Requires Bash, Python 3.11+, .NET SDK 10 with Windows targeting/win-x64 desktop runtime packs, wixl and msitools (tested with .NET 10.0.405 and wixl/msitools 0.106). Set `DOTNET=/absolute/path/to/dotnet` if necessary. Build runs Core and isolated fake-spooler tests, publishes a self-contained single-file Windows GUI, embeds it in the MSI, reopens the database, extracts the cabinet and checks the executable against the publish output. Only then does it copy the MSI to the requested path. A rebuild generates a fresh package GUID/timestamp, so MSI hashes can differ. No installer is run.

Source: the complete Core folder was compared byte-for-byte with `Core/` in the published `PrintTray-Pilot-1.4.1-x64.zip`. The local-lab 1.4 UI/adapter were staged separately; changes are limited to version labels/manifest, per-user list initialisation/location, setup hint and isolated tests. `CORE-SHA256.txt` pins all Core files. No production tray EXE or portable 1.4 binary is installed.

MSI upgrade family: `{F0E2D91C-38D1-4C73-BFA5-E3AF30A82F90}`. Keep this and the component GUIDs stable for future releases. Increment the three-part ProductVersion, generate a new ProductCode, and update both upgrade bounds and verification assertions. Lower versions in this MSI family are removed in the install transaction; an unrelated product with another UpgradeCode is not removed. New installations block a same/newer family version; maintenance of the registered ProductCode is allowed. Do not redistribute changed payloads at the same version. This MSI does not remove or migrate portable ZIP installations.

Verified here: build, mock tests, MSI table inspection, embedded runtime and byte-identical extracted EXE. Actual Windows install/repair/upgrade/uninstall, Start link resolution, GUI rendering and live spooler behaviour still require Windows acceptance. No user computer was accessed or modified.
