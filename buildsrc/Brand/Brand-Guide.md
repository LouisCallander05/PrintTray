# PrintTray / Desktop printer

The upright feed sheet sits behind a wide teal housing. A stepped notch cuts into the navy output mouth; the second sheet projects toward the viewer. The cyan bar is the power indicator, not an application status signal.

## Use
- `PrintTray.svg` and `PrintTray-Reverse.svg` are horizontal signatures with custom vector lettering. Use the former on white or paper and the latter on navy. No installed font is needed. Allow at least one-quarter of the symbol height in clear space for display signatures.
- `PrintTray-Mark.svg` and `PrintTray-Mark-Reverse.svg` are the standalone display marks. The reverse version brightens the housing for dark surfaces. `PrintTray-Wordmark.svg` is lettering without the printer.
- `PrintTray-Micro-{16,20,24}.svg` and their correspondingly sized files in `PNG/` use individual pixel grids. `PrintTray-Micro.svg` is the 16 px default. Use native frames rather than shrinking the lockup. The same notification artwork works on both backgrounds.
- `PrintTray.ico` embeds 16, 20, 24, 32, 40, 48, 64, 96, 128 and 256 px frames. `Notification-Proof.png` presents the smallest three at 1:1 on white and navy. View at 100% zoom.
- `Packaging/Assets`: Square44, StoreLogo and Square150 retain their package names and transparent backgrounds. No package manifests or apps are included.

## Color
Ink #203245 · Housing #137C83 · Signal #68E2E3 · Paper #F5FAF8. Reverse housing: #28A6AC. Do not remove the output notch, tint the sheets to match the housing, or add a backing tile or shadow.

## Rebuild
In the kit's folder layout, run `python Brand/build_identity.py` (Pillow, libcairo, DejaVu Sans and DejaVu Sans Mono required). The two fonts are used only for specimen captions. An optional output-folder argument also writes the ZIP and previews.
