# Fixture only; never queries the installed package database.
$ErrorActionPreference = 'Stop'
$probe = Join-Path $PSScriptRoot 'Get-PackageIdentityStatus.ps1'
if (-not (Test-Path -LiteralPath $probe)) { throw 'Package identity probe missing' }
function Get-AppxPackage { [CmdletBinding()]param([string]$Name)
    if ($Name -cne 'PrintTray') { throw 'Unexpected query' }
    if ($case -eq 'failed') { throw 'private diagnostic marker' }
    if ($case -eq 'absent') { return }
    $row = [pscustomobject]@{PackageFamilyName='PrintTray_fixture'; Publisher='CN=Fixture'; Version='1.4.0.0'; Architecture='X64'; Status='Ok'}
    $row; if ($case -eq 'multiple') { $row }
}
foreach ($case in 'match','absent','multiple','failed','mismatch') {
    $version = if ($case -eq 'mismatch') { '1.0.0.0' } else { '1.4.0.0' }
    $out = @(& $probe -ExpectedFamily 'PrintTray_fixture' -ExpectedPublisher 'CN=Fixture' -ExpectedVersion $version)
    if ($out.Count -ne 1 -or $out[0] -cne "package=$case") { throw "Unexpected status for $case" }
}
'PASS registration match, mismatch, absent, ambiguous and redacted failure'
