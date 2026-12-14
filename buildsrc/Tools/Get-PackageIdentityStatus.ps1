# Current user's registration only. A match does not prove signature, policy delivery or startup.
[CmdletBinding()]param(
    [Parameter(Mandatory)][string]$ExpectedFamily,
    [Parameter(Mandatory)][string]$ExpectedPublisher,
    [Parameter(Mandatory)][version]$ExpectedVersion
)
try {
    $rows = @(Get-AppxPackage -Name 'PrintTray' -ErrorAction Stop)
    if ($rows.Count -eq 0) { return 'package=absent' }
    if ($rows.Count -ne 1) { return 'package=multiple' }
    $p = $rows[0]
    if ($p.PackageFamilyName -ceq $ExpectedFamily -and $p.Publisher -ceq $ExpectedPublisher -and
        [version]$p.Version -eq $ExpectedVersion -and [string]$p.Architecture -ieq 'X64' -and
        [string]$p.Status -ieq 'Ok') { return 'package=match' }
    return 'package=mismatch'
} catch { return 'package=failed' }
