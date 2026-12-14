# Build on Windows, from a single-file self-contained win-x64 publish.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$PublishedDir,
    [Parameter(Mandatory)][ValidateNotNullOrEmpty()][string]$Publisher,
    [ValidatePattern('^\d+\.\d+\.\d+\.\d+$')][string]$Version = '1.4.1.0',
    [Parameter(Mandatory)][string]$OutputFile,
    [Parameter(Mandatory)][string]$SdkBin,
    [ValidatePattern('^[0-9A-Fa-f]{40}$')][string]$CertificateThumbprint,
    [ValidateSet('CurrentUser','LocalMachine')][string]$CertificateStore = 'CurrentUser',
    [uri]$TimestampUrl
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if ($env:OS -ne 'Windows_NT') { throw 'Requires Windows and Windows SDK x64 tools.' }
$v = [version]$Version
if ($v.Major -lt 1 -or ($Version.Split('.') | Where-Object { [long]$_ -gt 65535 }) -or $Version -cne $v.ToString()) { throw 'Use four canonical components 0..65535 and a positive major version.' }
$pub = (Get-Item -LiteralPath $PublishedDir).FullName
$files = @(Get-ChildItem -LiteralPath $pub -Force)
$other = @($files | Where-Object { $_.PSIsContainer -or ($_.Attributes -band [IO.FileAttributes]::ReparsePoint) -or ($_.Name -cne 'SchoolPrint.Tray.exe' -and $_.Extension -ine '.pdb') })
if ($other.Count) { throw 'Use a clean, single-file publish folder (only SchoolPrint.Tray.exe and optional PDBs).' }
$exe = (Get-Item -LiteralPath (Join-Path $pub 'SchoolPrint.Tray.exe')).FullName
$r = [IO.BinaryReader]::new([IO.File]::OpenRead($exe))
try {
    if ($r.ReadUInt16() -ne 0x5A4D) { throw 'Not a Windows executable.' }
    $r.BaseStream.Position=60; $offset=$r.ReadInt32(); $r.BaseStream.Position=$offset
    if ($r.ReadUInt32() -ne 0x4550 -or $r.ReadUInt16() -ne 0x8664) { throw 'Expected x64 PE executable.' }
} finally { $r.Dispose() }
$out = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputFile)
if ([IO.Path]::GetExtension($out) -ine '.msix' -or (Test-Path -LiteralPath $out)) { throw 'Output must be a NEW .msix file.' }
if ([IO.Path]::GetDirectoryName($out) -ieq $pub) { throw 'Output must be outside the publish directory.' }
$make = (Get-Item -LiteralPath (Join-Path $SdkBin 'MakeAppx.exe')).FullName
if ($TimestampUrl -and (-not $CertificateThumbprint -or $TimestampUrl.Scheme -notin @('https','http'))) { throw 'Timestamping requires a signer and an approved HTTP(S) RFC3161 endpoint.' }
if ($CertificateThumbprint) {
    $sign = (Get-Item -LiteralPath (Join-Path $SdkBin 'SignTool.exe')).FullName
    $cert = Get-Item -LiteralPath "Cert:\$CertificateStore\My\$CertificateThumbprint"
    if (-not $cert.HasPrivateKey -or $cert.Subject -cne $Publisher -or (Get-Date) -lt $cert.NotBefore -or (Get-Date) -gt $cert.NotAfter) { throw 'Signer must be valid, have its private key, and exactly match Publisher.' }
}
$work = Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString('N'))
try {
    $stage = [IO.Directory]::CreateDirectory((Join-Path $work 'stage')).FullName
    $pkg = Join-Path $work 'result.msix'
    Copy-Item -LiteralPath $exe -Destination $stage
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Assets') -Destination $stage -Recurse
    $m = [xml]::new(); $m.PreserveWhitespace=$true; $m.Load((Join-Path $PSScriptRoot 'AppxManifest.xml'))
    $id = $m.DocumentElement.SelectSingleNode("*[local-name()='Identity']")
    if ($id.GetAttribute('Name') -cne 'PrintTray') { throw 'Expected Identity Name=PrintTray' }
    $id.SetAttribute('Publisher',$Publisher); $id.SetAttribute('Version',$Version); $m.Save((Join-Path $stage 'AppxManifest.xml'))
    & $make pack /d $stage /p $pkg /h SHA256
    if ($LASTEXITCODE -ne 0) { throw "MakeAppx returned $LASTEXITCODE" }
    if ($CertificateThumbprint) {
        $options = @('sign','/fd','SHA256','/sha1',$CertificateThumbprint,'/s','My','/u','1.3.6.1.5.5.7.3.3')
        if ($CertificateStore -eq 'LocalMachine') { $options += '/sm' }
        if ($TimestampUrl) { $options += @('/tr',$TimestampUrl.AbsoluteUri,'/td','SHA256') }
        & $sign @options $pkg
        if ($LASTEXITCODE -ne 0) { throw "SignTool sign returned $LASTEXITCODE" }
        & $sign verify /pa /v $pkg
        if ($LASTEXITCODE -ne 0) { throw "SignTool verify returned $LASTEXITCODE" }
    }
    [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($out)); [IO.File]::Copy($pkg,$out,$false)
    Get-FileHash -LiteralPath $out -Algorithm SHA256
} finally { if (Test-Path -LiteralPath $work) { Remove-Item -LiteralPath $work -Recurse -Force } }
