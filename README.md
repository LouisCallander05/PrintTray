# PrintTray

A Windows notification-area app that maps assigned print-server shares for the signed-in user. Drivers are deployed separately.

- **Managed client:** [Start here](buildsrc/START-HERE.md). Source, config builder, tests, brand assets and MSIX packaging are under `buildsrc/`.
- **Deployment acceptance:** [Staging checklist](buildsrc/Packaging/STAGING.md). The pilot identity is `PrintTray`, not the earlier `SchoolPrint.Tray` prototype.
- **Standalone testing:** [Local Lab](local-lab/README.md). The committed printer list is an intentionally unusable example. Never commit a real list.
- **Local Lab MSI:** [Installer build](local-lab-msi/README.md). This directory contains the source snapshot used for the 1.4.1 MSI. It does not install the managed Intune client.

## Quick checks

With .NET 10 and Node.js installed, run from the repository root:

```sh
dotnet run --project buildsrc/Tests -c Release
node buildsrc/ConfigTool/test.cjs --emit-contract | dotnet run --project buildsrc/ConfigContractTests -c Release
```

Signing credentials and release binaries are not stored here.
