param([Parameter(Mandatory)][ValidatePattern('^[^\s@-][^\s@]*@[^\s@]+$')][string]$Email)
$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    dotnet run --no-launch-profile -- make-admin $Email
    if ($LASTEXITCODE) { throw 'Promotion failed.' }
} finally { Pop-Location }
