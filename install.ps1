<#
.SYNOPSIS
  Copies a built tia to a folder that stays, leaving an identical tia.exe untouched.
.DESCRIPTION
  TIA Portal approves tia.exe by path, last-write time and hash. Updates replace tia.core.dll only,
  so the approval stays. That also means the approval covers whatever tia.core.dll is in the folder:
  pick one that only you, or only administrators, can write to.
.EXAMPLE
  .\install.ps1 -Destination C:\Tools\tia
#>
param(
    [Parameter(Mandatory)] [string] $Destination
)
$ErrorActionPreference = 'Stop'
$build = Join-Path $PSScriptRoot 'bin\Release\net48'
if (-not (Test-Path (Join-Path $build 'tia.core.dll'))) { throw 'Build first: dotnet build -c Release' }
New-Item -ItemType Directory -Force $Destination | Out-Null

foreach ($name in 'tia.core.dll', 'tia.exe') {
    $from = Join-Path $build $name
    $to = Join-Path $Destination $name
    if ($name -eq 'tia.exe' -and (Test-Path $to) -and (Get-FileHash $to).Hash -eq (Get-FileHash $from).Hash) {
        "kept    $to (identical, TIA's approval stays)"
        continue
    }
    Copy-Item $from $to -Force
    "copied  $to"
}
