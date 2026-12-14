#!/bin/bash
set -euo pipefail
src=$(cd "$(dirname "$0")" && pwd); out=$(realpath -m "${1:?pass a new output MSI path}"); test ! -e "$out"; mkdir -p "$(dirname "$out")"
cd "$(mktemp -d "${TMPDIR:-/tmp}/printtray-build.XXXXXXXX")"; printf 'Build workspace: %s\n' "$PWD"
(cd "$src" && sha256sum -c CORE-SHA256.txt)
dot=${DOTNET:-dotnet}; export XDG_DATA_HOME="$PWD/profile" PRINTTRAY_TEST_PROFILE="$PWD/profile"; mkdir "$PWD/profile"
opts=(-c Release --artifacts-path "$PWD/artifacts" -p:NuGetAudit=false)
for proj in buildsrc/Tests/Tests.csproj local-lab/Checks/Checks.csproj; do "$dot" run --project "$src/$proj" "${opts[@]}"; done
"$dot" publish "$src/local-lab/Tray/Tray.csproj" "${opts[@]}" -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -o "$PWD/publish"
cp "$src/PrintTray.wxs" .; wixl -a x64 -o package.msi PrintTray.wxs
python3 "$src/verify.py" package.msi publish/SchoolPrint.LocalLab.exe
cp package.msi "$out"; sha256sum "$out"
