# PrintTray: configure shared printers with Intune

Use one Intune profile per group of users who need the same printers. A single setting can hold every share for that group.

## 1. Prepare one pilot laptop

1. On the print server, open **Printer properties → Sharing** and copy the **Share name**. If the printer is called *Careers Printer* but the share name is `Careers`, use `\\print.example.org\Careers`.
2. Confirm the pilot user can reach the server and has permission to print. Deploy the approved matching driver separately. PrintTray does not install drivers; do not relax Point and Print restrictions.
3. Install your organisation’s **signed, managed PrintTray MSIX** on the pilot laptop. Use **1.6 or later** for the Add and Remove examples below. Do not use an unsigned build or the Local Lab installer. Stop any other mapper for the same queues on the pilot.
4. Sign in as the pilot user, open **PrintTray** from Start and check its tray icon. If it must run at sign-in, check **Settings → Apps → Startup → PrintTray** and verify it after signing out and back in.

## 2. Assign printers to a group

In the **Intune admin centre**:

1. Open **Devices → Manage devices → Configuration → Create → New policy**.
2. Choose **Windows 10 and later → Templates → Custom**. Name the profile for its audience, e.g. `PrintTray – Staff`.
3. Under **Configuration settings**, select **Add**. Set **Name** to `Staff printers` and **Data type** to **String** (not **String (XML file)**).
4. Paste the **OMA-URI** for your installation. For the signed pilot:

   ```text
   ./User/Vendor/MSFT/EnterpriseModernAppManagement/AppManagement/nonStore/PrintTray_ngptde13qw5qe/AppSettingPolicy/Add-Staff
   ```

   For a **Microsoft Store installation only**, use the template below. Replace `<Store-PFN>` with the installed **PackageFamilyName**, not the Store product ID. To find it, run `Get-AppxPackage | Where-Object { $_.Name -like '*PrintTray*' } | Select-Object Name, PackageFamilyName` as the signed-in user. Do not assign both routes to that user.

   ```text
   ./User/Vendor/MSFT/EnterpriseModernAppManagement/AppManagement/AppStore/<Store-PFN>/AppSettingPolicy/Add-Staff
   ```

5. In **Value**, enter your real paths, **one full share per line**. Press Enter between shares; visual wrapping is not a new line. No quotes, commas or blank lines.

   ```text
   \\print.example.org\Careers
   \\print.example.org\Staff Copier
   ```

6. Save the row. Under **Assignments**, select your pilot **user group**, then **Review + create**. For a different audience, create a separate profile with its own key, e.g. `Add-Students`. Keep existing working keys; do not rename them just to match the example.

## 3. Verify before rolling out

1. On the laptop, open **Settings → Accounts → Access work or school**, select the connected account, then **Info → Sync**.
2. Once the policy arrives, open **PrintTray → Printers → Refresh**. Refresh reads settings already on the laptop; it does not sync Intune.
3. Confirm the assigned queues show **Installed**. Print a test page as the pilot user and release it if your site uses held printing. Check that an unrelated printer is still present before widening the assignment.

## 4. Change or retire printers

| What you want | What to do |
|---|---|
| Add a printer for the same group | Edit the existing **String**. Keep the other paths and add the new share on its own line. |
| Withdraw a managed printer | Remove just its line. PrintTray disconnects it after the last delivered Add assignment for that share is gone. An existing manual connection at the exact assigned share is adopted and follows the same rule. |
| Disconnect an old manual or OPD printer | First remove it from every applicable Add list and verify delivery. Add a **String** row using the same URI prefix but ending in `Remove-Retired`. Put only the exact shares to disconnect in its value. This acts on the signed-in user’s connections, not the server queue. |
| Restore a retired printer | Withdraw the Remove row, verify delivery, then add the share to an Add list. Withdrawing Remove alone does not reinstall it. |

**Never submit a blank String or list the same share in both Add and Remove.** A conflict rejects the update. If retiring the last printer, don’t assume unassigning the profile cleaned it up: if the settings container disappears, PrintTray makes no changes. Verify on the laptop before uninstalling PrintTray.

## If a printer is missing

| In PrintTray → Activity | Check first |
|---|---|
| Settings not delivered / assigned count unknown | Check the user’s group membership, Intune profile status, `./User/` scope, channel (`nonStore` or `AppStore`) and package family. Sync Intune, then refresh PrintTray. |
| Cannot identify the shared queue driver | Compare the path with **Printer properties → Sharing → Share name**. If it matches, check that the server queue reports a driver under **Advanced**. This message alone does not mean the laptop lacks the driver. |
| Matching driver not verified locally | Deploy the approved driver matching the server queue to the laptop, then refresh. |
| Connection not confirmed; not claiming ownership | Check the exact server and share under the affected Windows account. Don’t delete an existing printer or repeatedly press Install just because its display name differs. |