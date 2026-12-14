#!/usr/bin/env bash
# Build the unsigned inspection package from the checked-in template, not a ZIP.
# Requires Microsoft MSIX SDK makemsix built with packaging support and Python 3.11+.
set -euo pipefail
[[ $# == 2 ]] || { echo 'Usage: bash Pack-Unsigned.sh SINGLE_FILE_PUBLISH_DIR NEW_OUTPUT.msix' >&2; exit 2; }
source_dir=$(cd -- "$1" && pwd); here=$(cd -- "$(dirname -- "$0")" && pwd)
outdir=$(cd -- "$(dirname -- "$2")" && pwd); out=$outdir/$(basename -- "$2")
[[ $out == *.msix && $source_dir != "$outdir" && ! -e $out ]] || { echo 'Expected new .msix outside publish folder.' >&2; exit 2; }
python3 - "$source_dir" <<'PY'
from pathlib import Path
import sys
p=Path(sys.argv[1]); exe=p/'SchoolPrint.Tray.exe'
if not exe.is_file() or any(f.is_symlink() or not f.is_file() or (f!=exe and f.suffix.lower()!='.pdb') for f in p.iterdir()):
    sys.exit('Expected only a self-contained SchoolPrint.Tray.exe and optional PDBs.')
PY
m=${MAKEMSIX:-makemsix}; tmp=$(mktemp -d "$outdir/.schoolprint.XXXXXXXX"); trap 'rm -rf -- "$tmp"' EXIT
mkdir "$tmp/stage" "$tmp/check"
cp -- "$source_dir/SchoolPrint.Tray.exe" "$here/AppxManifest.xml" "$tmp/stage/"; cp -R -- "$here/Assets" "$tmp/stage/"
"$m" pack -d "$tmp/stage" -p "$tmp/app.msix"
"$m" unpack -ss -p "$tmp/app.msix" -d "$tmp/check"
cmp -- "$source_dir/SchoolPrint.Tray.exe" "$tmp/check/SchoolPrint.Tray.exe"
python3 "$here/check_layout.py" "$tmp/app.msix" "$source_dir"
python3 "$here/release_identity.py" "$tmp/app.msix" --publisher "CN=SchoolPrint Pilot" --version 1.4.1.0 --mode unsigned
ln -- "$tmp/app.msix" "$out"; sha256sum -- "$out"
