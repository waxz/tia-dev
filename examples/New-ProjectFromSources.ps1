<#
.SYNOPSIS
  Creates a TIA project with one CPU, generates its blocks from text sources and compiles it.
.EXAMPLE
  .\examples\New-ProjectFromSources.ps1 -Directory C:\Temp\demo
#>
param(
    [Parameter(Mandatory)] [string] $Directory,
    [string] $Name = 'Demo',
    [string] $Cpu = 'OrderNumber:6ES7 511-1AK02-0AB0/V2.9',
    [string] $Sources = (Join-Path $PSScriptRoot 'source')
)
. (Join-Path $PSScriptRoot 'Common.ps1')

$folder = Get-FullPath $Sources
# Order matters: data types, then the blocks using them, then instance data blocks.
$files = foreach ($extension in '.udt', '.scl', '.db') {
    Get-ChildItem -LiteralPath $folder -File | Where-Object Extension -EQ $extension | Sort-Object Name
}
if (-not $files) { throw "No .udt, .scl or .db files in $folder" }
$quoted = ($files | ForEach-Object { '"{0}"' -f $_.FullName }) -join ' '

Invoke-TiaSession @(
    'project new "{0}" "{1}"' -f (Get-FullPath $Directory), $Name
    'device add "{0}" PLC_1' -f $Cpu
    "source import $quoted"
    'compile'
    'blocks list'
)
