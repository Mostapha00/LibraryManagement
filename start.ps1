param(
    [switch]$SqlServer,
    # Used by make-staff.ps1: change an account's role instead of starting the website.
    [string]$MakeStaff,
    [string]$MakeReader
)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot

# Prefer an installed SDK; use the workspace SDK when running this prepared copy.
# The installed one must also have the ASP.NET Core 8 runtime: a newer SDK alone can
# build this .NET 8 app but cannot run it.
$dotnetCommand = Get-Command dotnet -ErrorAction SilentlyContinue
$dotnetPath = if ($dotnetCommand) { $dotnetCommand.Source } else { $null }
$localSdk = Join-Path $PSScriptRoot '..\tmp\dotnet-sdk\runtime\dotnet.exe'
$installedCanRun = $false
if ($dotnetPath -and (& $dotnetPath --list-sdks)) {
    $runtimes = & $dotnetPath --list-runtimes
    $aspNet = $runtimes | ForEach-Object { if ($_ -match '^Microsoft\.AspNetCore\.App (8\.\d+\.\d+)') { $Matches[1] } }
    $core = $runtimes | ForEach-Object { if ($_ -match '^Microsoft\.NETCore\.App (8\.\d+\.\d+)') { $Matches[1] } }
    $installedCanRun = [bool]($aspNet | Where-Object { $core -contains $_ })
}
if (-not $installedCanRun) {
    if (Test-Path -LiteralPath $localSdk) {
        $dotnetPath = (Resolve-Path -LiteralPath $localSdk).Path
        $env:DOTNET_ROOT = Split-Path -Parent $dotnetPath
    } else {
        throw 'Install the .NET 8 SDK, then run this script again. See README.md.'
    }
}

$provider = if ($SqlServer) { 'SqlServer' } else { 'Sqlite' }
$project = Join-Path $PSScriptRoot 'LibraryManagement.csproj'
if ($MakeStaff -or $MakeReader) {
    $roleArgs = if ($MakeStaff) { @('make-staff', $MakeStaff) } else { @('make-reader', $MakeReader) }
    & $dotnetPath run --project $project -v q -- @roleArgs --Database:Provider=$provider
} else {
    Write-Host "Starting Library Desk at http://localhost:5180 with $provider. Press Ctrl+C to stop."
    & $dotnetPath run --project $project -- --Database:Provider=$provider
}
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
