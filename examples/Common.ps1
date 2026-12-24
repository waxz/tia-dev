# Shared by the examples: runs a list of tia commands in one TIA Portal session.

$ErrorActionPreference = 'Stop'

function Get-FullPath([string] $Path) {
    $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Path)
}

function Invoke-TiaSession([string[]] $Commands, [string[]] $SessionOptions = @()) {
    $tia = Join-Path $PSScriptRoot '..\bin\Release\net48\tia.exe'
    if (-not (Test-Path $tia)) { throw "Build first: dotnet build -c Release (no $tia)" }

    # The shell stops at the first command that fails and returns its exit code.
    $Commands | & $tia shell @SessionOptions
    if ($LASTEXITCODE -ne 0) { throw "tia failed with exit code $LASTEXITCODE" }
}
