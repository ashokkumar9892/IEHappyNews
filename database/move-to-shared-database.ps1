<#
Copies the IE Happy News data into its own schema inside another database on the same Azure SQL server.

  - The other application's tables are never read or changed.
  - It all happens in one transaction: if anything fails, the target database is left as it was.
  - The source database is only read. Nothing is deleted from it.
  - Passwords are asked for here and are not saved anywhere.

Run from the repository folder:   .\database\move-to-shared-database.ps1
#>
param(
    [string]$Server = "tradealgo-sql8892.database.windows.net",
    [string]$SourceDatabase = "iehappynews",
    [string]$TargetDatabase = "ceustampsdb",
    [string]$Schema = "iehn",
    [string]$AppUser = "iehappynews_app"
)
$ErrorActionPreference = "Stop"

function ConvertTo-Plain([securestring]$s) { [System.Net.NetworkCredential]::new("", $s).Password }
function New-ConnectionString([string]$database, [string]$user, [string]$password) {
    $b = New-Object System.Data.Common.DbConnectionStringBuilder
    $b["Server"] = "tcp:$Server,1433"; $b["Database"] = $database; $b["User ID"] = $user; $b["Password"] = $password
    $b["Encrypt"] = "True"; $b["TrustServerCertificate"] = "False"; $b["Connect Timeout"] = "60"
    $b.get_ConnectionString()  # not $b.ConnectionString: PowerShell would look for a key of that name
}

Write-Host "Copy '$SourceDatabase' into schema '$Schema' of '$TargetDatabase' on $Server" -ForegroundColor Cyan
$admin = Get-Credential -Message "SQL admin login for $Server"
$p1 = ConvertTo-Plain (Read-Host "New password for the website's login '$AppUser' in $TargetDatabase (12+ characters)" -AsSecureString)
$p2 = ConvertTo-Plain (Read-Host "Type it again" -AsSecureString)
if ($p1 -cne $p2) { throw "The passwords do not match." }
if ($p1.Length -lt 12) { throw "Use at least 12 characters." }

try {
    $adminPassword = $admin.GetNetworkCredential().Password
    $env:IEHN_MOVE_SOURCE = New-ConnectionString $SourceDatabase $admin.UserName $adminPassword
    $env:IEHN_MOVE_TARGET = New-ConnectionString $TargetDatabase $admin.UserName $adminPassword
    $env:IEHN_MOVE_SCHEMA = $Schema
    $env:IEHN_MOVE_APP_USER = $AppUser
    $env:IEHN_MOVE_APP_PASSWORD = $p1
    dotnet run --project "$PSScriptRoot\..\backend\src\IEHappyNews.Api" --configuration Release --no-launch-profile -- move-to-shared-database
    if ($LASTEXITCODE -ne 0) { throw "The copy failed. '$TargetDatabase' was not changed." }
}
finally {
    "IEHN_MOVE_SOURCE", "IEHN_MOVE_TARGET", "IEHN_MOVE_SCHEMA", "IEHN_MOVE_APP_USER", "IEHN_MOVE_APP_PASSWORD" |
        ForEach-Object { Remove-Item "Env:$_" -ErrorAction SilentlyContinue }
}

Write-Host "`nThe website still uses '$SourceDatabase'. To switch it, see 'Sharing a database' in DEPLOYMENT.md." -ForegroundColor Green
