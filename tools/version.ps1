<#
.SYNOPSIS
    The version of the program or of the module, as the tags and the commits say.
.DESCRIPTION
    GitVersion counts from the last tag, v1.1.0 for the program and module-v0.2.0 for the module, over the commits
    that touch what is shipped; .config\GitVersion.*.yml lists what is not. Shipped files changed and not committed
    add "-dirty".
.PARAMETER Tag
    Shows the git command that releases this version. It names the commit: a tag on one that does not count, a change
    of the docs, say, is not seen by GitVersion.
#>
param(
    [Parameter(Mandatory = $true, Position = 0)]
    [ValidateSet('app', 'module')]
    [string]$Product,
    [switch]$Tag
)
$ErrorActionPreference = 'Stop'
# Back to where the caller was at the end: a script run at the prompt shares its location
Push-Location (Join-Path $PSScriptRoot '..')
try {
    $config = ".config\GitVersion.$Product.yml"
    $prefix = @{ app = 'v'; module = 'module-v' }[$Product]
    $notShipped = Get-Content $config | Where-Object { $_ -match '^\s+- \^' } | ForEach-Object { $_.Trim().Substring(2) }

    function Test-Shipped([string]$Path) {
        foreach ($pattern in $notShipped) {
            if ($Path -match $pattern) { return $false }
        }
        return $true
    }

    $json = dotnet gitversion --config $config --no-fetch --no-cache --verbosity Quiet | Out-String
    if ($LASTEXITCODE -ne 0) { throw "GitVersion: $json" }
    $version = $json | ConvertFrom-Json

    $changed = git -c core.quotepath=off status --porcelain --untracked-files=all | ForEach-Object { $_.Substring(3) }
    $dirty = @($changed | Where-Object { Test-Shipped ($_ -replace '^.* -> ').Trim('"') }).Count -gt 0

    if (-not $Tag) {
        return $version.SemVer + $(if ($dirty) { '-dirty' })
    }
    if ($dirty) { throw 'Commit first: shipped files have changes that are not in any commit' }
    $name = $prefix + $version.MajorMinorPatch
    if (git tag --list $name) { return "Nothing to release: $name is there and no shipped file has changed since" }
    $commit = $null
    foreach ($line in git -c core.quotepath=off log --format='commit %h' --name-only) {
        if ($line -match '^commit (\w+)$') { $commit = $Matches[1] }
        elseif ($line -and (Test-Shipped $line)) { break }
    }
    "git tag -m `"$name`" $name $commit"
}
finally {
    Pop-Location
}
