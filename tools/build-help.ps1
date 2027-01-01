#Requires -Version 7.6
#Requires -Modules @{ ModuleName = 'Microsoft.PowerShell.PlatyPS'; ModuleVersion = '1.0.4' }
<#
.SYNOPSIS
    Makes what Get-Help reads from the Markdown in src\ChargerUps.PowerShell\help.
.DESCRIPTION
    Edit the Markdown, run this, commit both. The result is in the repository, so a build does not need PlatyPS.
    Once per computer: Install-PSResource Microsoft.PowerShell.PlatyPS
#>
$ErrorActionPreference = 'Stop'

# PlatyPS 1.0.4 leaves an example's code among its text, fences and all; Get-Help prints dev:code as code
function Set-ExampleCode([xml]$Maml) {
    foreach ($example in $Maml.GetElementsByTagName('command:example')) {
        $text = $example.GetElementsByTagName('maml:introduction')[0]
        $lines = [Collections.Generic.List[string]]::new()
        foreach ($para in @($text.GetElementsByTagName('maml:para'))) {
            if ($para.InnerText -match '(?s)^```\w*\n(.*?)\n```$') {
                $example.GetElementsByTagName('dev:code')[0].InnerText = $Matches[1]
            }
            # A lone U+0080 is how it writes a blank line
            elseif ($para.InnerText.Trim([char]0x80, ' ')) {
                $lines.Add($para.InnerText)
            }
        }
        [void]$text.RemoveAll()
        $remarks = $example.GetElementsByTagName('dev:remarks')[0]
        foreach ($line in $lines) {
            $para = $Maml.CreateElement('maml', 'para', $text.NamespaceURI)
            $para.InnerText = $line
            [void]$remarks.AppendChild($para)
        }
    }
}

$module = Join-Path $PSScriptRoot '..\src\ChargerUps.PowerShell' -Resolve
$temp = Join-Path ([IO.Path]::GetTempPath()) "chargerups-help-$PID"
try {
    foreach ($culture in Get-ChildItem "$module\help" -Directory) {
        $help = Import-MarkdownCommandHelp -Path "$($culture.FullName)\*.md"
        $made = Export-MamlCommandHelp $help -OutputFolder "$temp\$($culture.Name)" -Force
        $maml = [xml]::new()
        $maml.PreserveWhitespace = $true
        $maml.LoadXml((Get-Content $made.FullName -Raw).ReplaceLineEndings("`n"))
        Set-ExampleCode $maml
        # LF and no BOM, as in the rest of the repository
        [IO.File]::WriteAllText("$module\$($culture.Name)\$($made.Name)", $maml.OuterXml.TrimEnd() + "`n")
        "$($culture.Name): $($help.Count) cmdlets"
    }
}
finally {
    Remove-Item $temp -Recurse -Force -ErrorAction Ignore
}
