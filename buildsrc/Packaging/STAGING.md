# PrintTray: read-only Windows check and staged sign-off

## Read-only now: no installation or printer changes

Build on an approved build machine from the source root, using the .NET 10 SDK and an empty output directory **separate from the tray publish folder**:

```powershell
dotnet publish Tools/SpoolReadProbe/SpoolReadProbe.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:DebugType=None -o out/spool-probe
if ($LASTEXITCODE -ne 0) { throw 'Probe publish failed' }
(Get-FileHash out/spool-probe/SpoolReadProbe.exe -Algorithm SHA256).Hash
```

Compare the hash after transfer. On a Windows x64 desktop, run just `SpoolReadProbe.exe` as the intended standard user, without arguments. Do **not** start `SchoolPrint.Tray.exe`, use **Sync now**, install a certificate or relax application control for this check. If execution is blocked, record *blocked*, not *passed*.

| Exit | Output | Meaning |
|---|---|---|
| 0 | `spooler=ok connections=N` | Production `NativePort.List()` completed. Zero is valid; this is the account's connections, not all installed queues. |
| 1 | `spooler=failed` | Inventory failed; count unknown. |
| 2 | `spooler=timeout` | Read did not finish within 10 seconds after dispatch; the dedicated process exits. |
| 3 | `probe=...` | Unsupported platform/arguments; no query. |

The entry point supplies only `new NativePort().List`. That path uses `EnumPrintersW` (connections only, null server, level 4); it does not call the linked adapter's add/remove methods, enumerate drivers, send jobs, read policy, or start reconciliation. Only a count or fixed status is printed, including on errors. No log or state file is written by the helper. The test project is separate and must never be shipped as the probe. To reproduce the offline checks on a Linux x64 build host with .NET 10 and a C compiler, after the publish above:

```sh
fixture=$(mktemp -d)
cc -shared -fPIC Tray/Checks/spool_fixture.c -o "$fixture/winspool.drv.so" && \
  dotnet run --project Tools/SpoolReadChecks/Checks.csproj -- "$fixture/winspool.drv.so" Tools/SpoolReadProbe/bin/Release/net10.0/win-x64/SpoolReadProbe.dll
```

This uses an ABI test double and inspects direct calls/delegate references in the compiled helper; its only reachable spooler import must be `EnumPrintersW`. It does not call a real spooler.

**Optional local identity check** (Windows PowerShell, not elevated): use the expected values from the approved release/assignment record, not values copied from the device being checked. This checks current-user registration only and emits one status string:

```powershell
.\Tools\Get-PackageIdentityStatus.ps1 -ExpectedFamily $approvedPFN -ExpectedPublisher $approvedSubject -ExpectedVersion '1.4.1.0'
```

Only `package=match` passes. `absent`, `multiple`, `mismatch` and `failed` are distinct non-pass results. No package is required for the standalone spooler probe. Neither check inspects managed values or proves delivery, signature trust, startup, driver readiness or successful printing.

## Staging only: separate approval required; none of these gates is verified by the probe

Use an isolated, enrolled x64 PC and two standard test accounts, A and B. Use aliases in shared evidence, not account names, PFNs containing internal identifiers, UNC paths, job titles or raw logs. Keep the specific release record locally.

| Gate | Required evidence |
|---|---|
| Signed payload | Expected SHA-256, approved signer and successful Windows SDK `SignTool verify /pa /v` on that exact MSIX. Run `python Packaging/release_identity.py <file.msix> --mode signed --publisher "<approved subject>" --version 1.4.1.0`. A signature entry alone is not verification. Never deploy the unsigned inspection MSIX. |
| Identity and logon | Both users match the expected installed PFN, publisher, version and architecture. Launch the packaged app once per account; sign out/in and actually observe the tray. If disabled by the user or policy, record it; don't override it. For an upgrade require same PFN/app ID, higher version, retained state. |
| Real delivery | Independently authorise the signed LOB and user-scoped `nonStore` profiles as in `README.md`. Use different A/B assignments, an overlap for A and an unrelated manual queue. After actual MDM check-in, **then** tray sync, verify intended queues and an approved test job in each account. Intune status alone is insufficient. |
| Withdrawal and isolation | Withdraw only A's first key; its unique queue disappears, overlap stays, B and unrelated queues stay. Rejoin A with unchanged value and confirm restoration. For final withdrawal distinguish a lingering key, present empty container and missing/unreadable container; the latter must not delete anything. If delivery cannot be distinguished, record *inconclusive*. |
| Stop/rollback | Stop on unexpected deletion, elevation, identity mismatch or cross-user change. Do not broaden assignments. Follow the controlled retirement and rollback in `README.md` before removing the working agent. |

Record for each gate: UTC time, build/hash reference, account alias, pass/fail/not run and one non-identifying observation. A count alone cannot establish which queue changed.
