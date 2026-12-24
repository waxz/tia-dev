<#
.SYNOPSIS
  Imports what Export-Plc.ps1 wrote into a PLC of another (or the same) project and compiles it.
.DESCRIPTION
  Existing objects of the same name are overwritten. The project is saved when everything succeeded.
.EXAMPLE
  .\examples\Import-Plc.ps1 -Project C:\Projects\Line2\Line2.ap21 -From .\export
#>
param(
    [Parameter(Mandatory)] [string] $Project,
    [Parameter(Mandatory)] [string] $From,
    [string] $Device
)
. (Join-Path $PSScriptRoot 'Common.ps1')

$root = Get-FullPath $From
$plc = if ($Device) { ' --device "{0}"' -f $Device } else { '' }

# Types before tags before blocks: each may use the ones before.
$commands = @(foreach ($kind in 'types', 'tags', 'blocks') {
    $folder = Join-Path $root $kind
    if (Test-Path -LiteralPath $folder) { '{0} import "{1}"{2}' -f $kind, $folder, $plc }
})
if (-not $commands) { throw "Nothing to import in $root" }

Invoke-TiaSession ($commands + "compile$plc") -SessionOptions '--project', (Get-FullPath $Project)
