<#
.SYNOPSIS
  Exports data types, tag tables and blocks of one PLC into folders, for example to put under git.
.DESCRIPTION
  The project is not saved. -Compile compiles first, which blocks must be to export.
.EXAMPLE
  .\examples\Export-Plc.ps1 -Project C:\Projects\Line1\Line1.ap21 -Out .\export -Compile
#>
param(
    [Parameter(Mandatory)] [string] $Project,
    [Parameter(Mandatory)] [string] $Out,
    [string] $Device,
    [string[]] $Unit = @(),
    [switch] $Compile
)
. (Join-Path $PSScriptRoot 'Common.ps1')

$root = Get-FullPath $Out
$plc = if ($Device) { ' --device "{0}"' -f $Device } else { '' }

$commands = @()
if ($Compile) { $commands += "compile$plc" }
# The PLC itself, then each named software unit.
foreach ($scope in @('') + $Unit) {
    $base = if ($scope) { Join-Path $root "units\$scope" } else { $root }
    $option = if ($scope) { '{0} --unit "{1}"' -f $plc, $scope } else { $plc }
    foreach ($kind in 'types', 'tags', 'blocks') {
        $commands += '{0} export "{1}"{2}' -f $kind, (Join-Path $base $kind), $option
    }
}

Invoke-TiaSession $commands -SessionOptions '--project', (Get-FullPath $Project), '--no-save'
