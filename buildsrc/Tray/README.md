# PrintTray tray integration

Publish from `buildsrc`: `dotnet publish Tray/Tray.csproj -c Release -f net10.0-windows10.0.19041.0 -r win-x64 --self-contained true -o <payload>`. Package the **entire publish directory**, not just the EXE. MSIX desktop application and startupTask launch `SchoolPrint.Tray.exe` with **no arguments**, at the relative path actually chosen in the package. Run with package identity and a normal interactive user token. This code does not register a startup task, request elevation, install drivers or edit policy.

A SID-specific mutex excludes concurrent instances across sessions on this machine. The initial and manual sync run off the UI thread. Timer interval: 15 minutes after the last attempt finishes. A blocked network call delays the next sync and graceful exit but does not block the status window or launch a parallel sync. Double-click the PrintTray icon or select **View printers**. **My printers** shows full paths from the current accepted policy, not historical ownership. Select a row to see and copy its full path in the read-only field below the list. A failed inventory read shows **Unknown**, not a missing printer. **Install** acts on a missing assignment; installed rows offer **… → Reinstall** with confirmation. **Logs** shows the per-user printer history. Closing the window leaves the tray running.


The tray reads the existing `ApplicationData.Current.LocalSettings.Containers["Managed.App.Settings"].Values`; it never creates a missing container. A complete, valid snapshot is authoritative, **including an existing empty container**: Core can retire previously owned queues whose assignments have disappeared. A missing or inaccessible container, interrupted enumeration, unexpected key (not `Printers-`, case insensitive), duplicate key, non-string value or exceeded size limit stops the attempt before reconciliation. None of those conditions is an empty assignment. Printer policy strings are passed unchanged so Core can validate the whole policy set; malformed policy must suspend reconciliation, not authorize deletion. The reader does not inspect installed printers, infer ownership or adopt existing connections.

Prior ownership data lives in the package's per-user `LocalState/SchoolPrint/owned-v1.json`; same-directory rename publishes a flushed replacement. Checksums detect accidental corruption, not deliberate edits by the same user. Do not remove a damaged file expecting automatic ownership recovery.

Native preflight enumerates server shares and driver inventories, requires a matching local driver name, environment, model, date and version, and skips the connect call if verification fails. The adapter accepts DNS-style hosts, ASCII share names containing letters, numbers, spaces and `_-.()`, bounded to 128 share characters and 255 total. As a result, some valid Windows shares/drivers are deliberately skipped. Driver inventory is not an atomic reservation. Winspool/Point and Print can still transfer files or reject the request; Windows policy remains authoritative. The app cannot distinguish an external manual add that races its inventory check and connect, or an identical UNC removed and manually re-added wholly between syncs. Avoid overlapping ownership with another deployment mechanism. Apps in a second session of the same user won't show a second icon.

## Verification

`dotnet run --project Tray/Checks` exercises the production read boundary against an in-memory storage fixture (including authoritative empty, missing, denied, interrupted and malformed reads), plus guard and persistence, including corruption preservation and ownership round-trip. Optional Linux x64 test double, from `Tray/`:

```
dotnet build Checks
cc -std=c11 -Wall -Werror -shared -fPIC Checks/spool_fixture.c -o Checks/bin/Debug/net10.0/winspool.drv.so
dotnet run --project Checks -- --native-double
```

The double exercises the adapter's actual P/Invoke path but is not Windows and never connects a printer. It is excluded from the production project. Windows acceptance is still required: packaged sign-in activation, managed-settings delivery, concurrent manual sync, status during slow/offline RPC, add with a matching installed driver, denied/missing driver, removal of an owned queue and preservation of a manual one.

## Native window / DPI verification

The two tray commands are **Refresh printers** and **View printers**. In the window, **Refresh** runs the same operation. Search filters the current report locally by queue name or UNC, ignoring case. **Logs** contains activity, the last refresh time and **Exit PrintTray**. An exit requested during a printer operation waits for it to finish.

From `buildsrc/Tray`:

1. Run `python Checks/layout_contract.py` for the source-level layout and tray-menu guards.
2. On a Windows desktop with the .NET 10 SDK, run `dotnet run --project Checks/WindowProbe -c Release` at 100%, 150% and 200% display scale. It opens the production form with the embedded brand, synthetic reports and inert callbacks (no policy changes or spooler actions). It checks name/UNC search, selection, empty/error states, inline header geometry, repeated navigation/refresh, and the secondary exit action.
3. With the packaged client running as a normal pilot user, open the tray menu and confirm it contains only **Refresh printers**, then **View printers**. Open the window, resize to its minimum, and move it between differently scaled displays. Check the header, left-edge navigation hit targets, Tab focus, the full copyable UNC, and absence of scrollbars when the content fits. Closing the window should leave the tray icon running; **Logs → Exit PrintTray** should remove it. Check reinstall confirmation with **No** on an assigned, installed pilot queue; do not choose **Yes** for a visual test.

