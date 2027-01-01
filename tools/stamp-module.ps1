<#
.SYNOPSIS
    Writes the version into a published module's manifest: 0.2.0-1-dirty is ModuleVersion 0.2.0, Prerelease pre1dirty.
#>
param(
    [Parameter(Mandatory = $true)][string]$Manifest,
    [Parameter(Mandatory = $true)][string]$Version
)
$ErrorActionPreference = 'Stop'
# .NET has a current folder of its own, not the one PowerShell is in
$Manifest = (Resolve-Path $Manifest).Path
$number, $rest = $Version -split '-', 2
# A manifest takes letters and digits only here
$label = $rest -replace '[^0-9A-Za-z]'
if ($label -match '^\d') { $label = "pre$label" }
$text = [IO.File]::ReadAllText($Manifest)
foreach ($pair in @('ModuleVersion', $number), @('Prerelease', $label)) {
    $pattern = "(?m)^(\s*$($pair[0])\s*=\s*)'[^']*'"
    if ([regex]::Matches($text, $pattern).Count -ne 1) { throw "$Manifest has no single line for $($pair[0])" }
    $text = [regex]::Replace($text, $pattern, "`$1'$($pair[1])'")
}
[IO.File]::WriteAllText($Manifest, $text)
