# PrintTray: package, sign and pilot

For the read-only probe and the short two-user acceptance sheet, see [STAGING.md](STAGING.md).

**Sideload release gate:** use the school-signed MSIX, not the loose EXE or unsigned inspection package. Start with one supported, Intune-enrolled x64 Windows desktop and a standard test user who can already print to the approved queues. Record build, edition, user, PFN, signed package hash, queue baseline and driver readiness before changing anything. Never weaken Point and Print restrictions, deploy drivers as this user, or grant local admin to make a test pass.

## Build and sign (Windows, from the source root)

Use the .NET 10 SDK and x64 Windows SDK packaging tools. Use an empty publish folder. Pin the source revision and exact SDK versions in the release record and retain the output hashes. This is a repeatable recipe, **not** a promise of identical signed bytes, particularly with timestamps. Self-contained publishing bundles the runtime; the native-library option lets it travel in the single executable.[8]

```powershell
dotnet publish .\Tray\Tray.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false -o .\out\publish
if ($LASTEXITCODE -ne 0) { throw 'Publish failed' }
$sdk = Read-Host 'Full path to pinned Windows Kits bin\<SDK version>\x64'
$thumb = Read-Host 'Approved code-signing certificate thumbprint (40 hex digits)'
$cert = Get-Item -LiteralPath "Cert:\CurrentUser\My\$thumb"
$common = @{ PublishedDir='.\out\publish'; Publisher=$cert.Subject; Version='1.4.1.0'; SdkBin=$sdk }
# Optional unsigned inspection build:
.\Packaging\Build-Msix.ps1 @common -OutputFile .\out\SchoolPrint-inspect.msix
# Release; add -TimestampUrl with the school's approved RFC3161 endpoint.
.\Packaging\Build-Msix.ps1 @common -OutputFile .\out\SchoolPrint-signed.msix -CertificateThumbprint $thumb
```

For a school signer in `LocalMachine\My`, change the certificate lookup and pass `-CertificateStore LocalMachine`. Use a properly authorized signing station and approved code-signing key; thumbprint selects it, not a password or key export. No certificate generation, trust installation or sideload-policy change occurs. SHA-256 is the package/signature digest; `/sha1` selects the cert by thumbprint. Use an approved timestamp for release; confirm certificate trust and deployment policy separately on pilot endpoints. Manifest publisher must match the certificate subject exactly.[6][7][12]

Identity is `PrintTray`, architecture `x64`, application ID `Tray`. The checked-in `CN=SchoolPrint Pilot` is for the isolated pilot only, not production; use the approved subject before first enrollment. Record that exact name/publisher pair and real installed PFN. Keep them unchanged, retain the application ID and increase the four-part package version for each upgrade; never treat a newly named publisher as an in-place update. If an identity change is unavoidable, plan a separate migration/re-targeting, including outstanding managed queues. Do not ship two identities concurrently managing the same queues. A package upgrade does not require editing printer lists.[7][11]

The corrected `PrintTray_ngptde13qw5qe` family is **not an in-place update** to `SchoolPrint.Tray_ngptde13qw5qe`, even with the same signer and version. Old policy URIs and package-scoped data do not follow the rename. Record the queue baseline; retire old assignments and verify cleanup under the old client before removing it. Do not run both mappers. Install and verify the new family, then target its new user OMA-URIs. Recheck adopted and unrelated queues per user.

**Linux, unsigned inspection only:** With an approved packaging-enabled Microsoft MSIX SDK `makemsix` and Python 3.11+, publish as above (use `/` paths), then `MAKEMSIX=/absolute/path/to/makemsix bash Packaging/Pack-Unsigned.sh out/publish out/SchoolPrint-inspect.msix`. Create `out` first. The script packs, unpacks with unsigned checking explicitly allowed **only for inspection**, compares the EXE, checks manifest, PNG dimensions, x64 PE and ZIP integrity. Do not rename a ZIP, install the inspection MSIX or sign its placeholder identity for production. A real Windows MakeAppx/SignTool build remains the release path.[9][12][13]

## Verify signed install and deploy

1. The school PKI owner must verify the signer's public chain on the target by its normal trust process. Stop if not trusted. On an approved test device, run as the pilot user, **not** SYSTEM or elevated. Use the actual approved package path, SDK path (if available), and subject recorded at signing:

   ```powershell
   $file = (Resolve-Path .\SchoolPrint-signed.msix).Path
   Get-FileHash $file -Algorithm SHA256  # compare with signed release record
   & "$sdk\SignTool.exe" verify /pa /v $file  # on verification station
   if ($LASTEXITCODE -ne 0) { throw 'Signature verification failed' }
   Add-AppxPackage -Path $file -ErrorAction Stop
   $publisher = Read-Host 'Exact approved publisher subject'
   $pkg = @(Get-AppxPackage -Name PrintTray | Where-Object { $_.Publisher -ceq $publisher -and $_.Architecture -eq 'X64' })
   if ($pkg.Count -ne 1) { throw 'Expected exactly one matching current-user x64 package' }
   $pkg | Select-Object Name,Publisher,Version,Architecture,PackageFamilyName,Status
   $pfn = $pkg[0].PackageFamilyName
   explorer.exe "shell:AppsFolder\$pfn!Tray"
   ```

2. For the managed pilot, add a Windows **Line-of-business app** in Intune and upload the **signed** `.msix`. Choose User install context for this pilot where offered; assign only the pilot user group. Verify installation under the actual user even when deployment status says Installed. Open PrintTray from Start once, then sign out and in and confirm the tray appears. The manifest startup task is not a service or first-logon guarantee; users can disable it in Startup Apps and policy may block it. Do not force it back on.[2][11]

3. Open `ConfigTool/ProfileBuilder.html` offline. Choose **Sideload / signed LOB (nonStore)** for this pilot, or **Microsoft Store (AppStore)** only for a Store-distributed install. The **PackageFamilyName is required**: copy it from the installed package for that channel. The Store name and publisher may differ from the pilot, so do not reuse or guess its PFN. Switching channels clears the PFN and generated fields. Do not target both identities at one user.

   Create a Windows **Templates > Custom** configuration profile, assign it to the intended **user group**, and paste the generated OMA-URI and **String** value. Use one stable `Printers-...` key per audience. Do not target one user with conflicting values at the same URI. The sideload URI is:

   ```text
   ./User/Vendor/MSFT/EnterpriseModernAppManagement/AppManagement/nonStore/<installed-PFN>/AppSettingPolicy/Printers-Pilot
   ```

   For Store installs use `AppStore` in place of `nonStore` and the installed Store PFN. Both user-context leaves deliver a string to `Managed.App.Settings` in app LocalSettings.[1][5] Value example (paste both lines in **one String**, no JSON, revision, server header or escaping):

   ```text
   \\print.example\Queue A
   \\other.example\Queue B
   ```

   Upgrade all targeted clients before switching from legacy JSON to plain text. MDM delivery must be demonstrated on the actual packaged client; a generated URI or successful upload does not prove delivery. This is a local pilot, not a Store submission. For future Store packaging, obtain the real reserved package Name, Publisher and publisher display name; the sideload template is not an associated Store package. Keep school names, server paths, printer names, tenant details and identifiable screenshots out of any public listing or examples.

## Acceptance and rollback

1. **Baseline and upgrade.** Stop OPD for the pilot accounts; do not run both mappers simultaneously. On a shared pilot PC, sign in as each of two standard users and record `Get-Printer | Select Name,Type,PortName`. Include one manually connected exact assigned UNC and a different unassigned manual connection. Upgrade an installed 1.1.0.0 pilot in place to signed 1.4.1.0 (no uninstall or state reset). Confirm the version changed but PFN, publisher and application ID did not; check existing list state and startup after sign-in.
2. **Adoption and overlap.** Assign two distinct keys to user A with one shared queue; also assign the test queue to user B independently. Trigger Windows MDM sync (Access work or school > connected account > Info > Sync), then tray > **Sync now** > **Status and queue details**. Verify the exact pre-existing assigned path is managed, the unassigned manual path is untouched, and a held print job is attributed to the right user. MDM delivery and tray sync are separate. For an edited list replace the String at the same key, without a revision.
3. **Leave and rejoin.** Remove A from one audience while the other key remains. Record whether and when Intune actually deletes the key locally. Only a successful enumeration of an existing container establishes that a missing key has withdrawn. Check that the shared queue stays and a queue unique to the withdrawn list disappears, even if originally mapped manually at that exact path. Rejoin A without editing the policy: the identical UNC list should restore its queue. Check B can still print and A’s unrelated manual connection remains throughout.
4. **Final key.** Withdraw A’s last assignment after clearing any other test assignment. Record the baseline and observed result after MDM sync, tray sync and sign-out/in: does Intune leave the old key, leave a **present empty** `Managed.App.Settings` container, or remove the **container itself**? A successfully enumerated empty container withdraws all prior lists. An absent or unreadable container means no printer or management-state mutations; a still-delivered key remains assigned. Do not infer delivery from Intune status or edit the settings store to simulate it. Test offline/print-server-unavailable operation and retries separately. Stop for unexpected deletion, driver elevation or cross-user changes.
5. **Explicit retirement fallback.** Never send a blank String. If a key persists, deliver a compatibility clear at the same key: `{"schema":1,"revision":1,"queues":[]}` for a key that has only ever used plain text. If the key has any JSON history, use a revision higher than its last accepted JSON revision, including revisions from before any plain-text edits. This manual exception is not the normal profile format. Keep the retirement policy assigned until cleanup is verified for every affected user/device, including offline ones. Overlapping active lists still protect their queues. For delivery problems check PFN, account, user scope, per-setting status and DeviceManagement-Enterprise-Diagnostics-Provider/Admin; for installation failures check AppXDeployment-Server/Operational.[1][11]

- **Application rollback:** for a bad release, stop expansion, exit the tray if active, and prefer rebuilding the previous known-good binary with the same identity and a *higher* package version. Upload to the same LOB app entry and verify on one device. For final removal, retire mappings while the working agent is still installed, inspect the manual baseline, remove the app's Required assignment, then target Uninstall. Uninstall is not printer cleanup; do not delete other users' queues or a shared certificate. If local removal is approved, run as that same user:[11]

  ```powershell
  $family = Read-Host 'Paste recorded pilot PackageFamilyName'
  $a = @(Get-AppxPackage -Name PrintTray | Where-Object PackageFamilyName -ceq $family)
  if ($a.Count -ne 1) { throw 'No unique exact pilot identity: stop' }
  Remove-AppxPackage -Package $a[0].PackageFullName -ErrorAction Stop
  if (Get-AppxPackage -Name PrintTray | Where-Object PackageFamilyName -ceq $family) { throw 'Still installed' }
  Get-Printer | Select-Object Name,Type,PortName
  ```

  Do not rely on installing a lower version in place, wiping local ownership records or uninstalling first: losing ownership history may leave connections that need individual review. Record exceptions rather than blanket-removing printers. No live Intune, signature, Windows installation, printer or startup test is claimed by the Linux package checks.

## Sources

[1] https://learn.microsoft.com/en-us/windows/client-management/mdm/enterprisemodernappmanagement-csp
[2] https://learn.microsoft.com/en-us/uwp/api/windows.applicationmodel.startuptask
[5] https://learn.microsoft.com/intune/device-configuration/templates/configure-custom-settings-windows
[6] https://learn.microsoft.com/en-us/windows/msix/package/sign-app-package-using-signtool
[7] https://learn.microsoft.com/en-us/windows/msix/package/signing-known-issues
[8] https://learn.microsoft.com/en-us/dotnet/core/deploying/single-file
[9] https://github.com/microsoft/msix-packaging
[11] https://learn.microsoft.com/en-us/windows/msix/desktop/managing-your-msix-deployment-intune
[12] https://learn.microsoft.com/en-us/windows/msix/package/create-app-package-with-makeappx-tool
[13] https://learn.microsoft.com/en-us/windows/msix/msix-sdk/msix-linux
