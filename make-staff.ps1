<#
.SYNOPSIS
Gives an existing Library Desk account staff access, or takes it away with -Remove.

.DESCRIPTION
Everyone who signs up gets a reader account. Run this in the LibraryManagement folder
to turn one of those accounts into a staff account. The account must already exist.

.EXAMPLE
.\make-staff.ps1 someone@example.com

.EXAMPLE
.\make-staff.ps1 someone@example.com -Remove
#>
param(
    [Parameter(Mandatory, Position = 0)][string]$Email,
    [switch]$Remove
)
$ErrorActionPreference = 'Stop'
$start = Join-Path $PSScriptRoot 'start.ps1'
if ($Remove) { & $start -MakeReader $Email } else { & $start -MakeStaff $Email }
exit $LASTEXITCODE
