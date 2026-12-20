# Deploys the BidAggregator API to Azure App Service as its own app on tradealgo-plan, the plan iehappynews-api uses
# (Linux, .NET 10). No extra plan to pay for.
#
# Needs: .NET 10 SDK and the Azure CLI, signed in (az login).
# First run: creates the web app and asks for the settings it cannot make up (database, sender address, mail server).
# Later runs: build and upload the new code only. Settings already on the app are kept.
#
#   .\deploy\deploy-api.ps1                      # deploy
#   .\deploy\deploy-api.ps1 -AppName my-api-name # if bidaggregator-api is taken on azurewebsites.net

param(
    [string]$ResourceGroup = "TradeAlgoResource",
    [string]$ExistingApp = "iehappynews-api",        # the API whose plan we share
    [string]$AppName = "bidaggregator-api",          # becomes https://<AppName>.azurewebsites.net
    [string]$SiteUrl = "https://bidaggregator.netlify.app"
)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root "backend\src\BidAggregator.Api"

function Az { $out = & az @args; if ($LASTEXITCODE -ne 0) { throw "az $($args -join ' ') failed" }; return $out }

Write-Host "Checking Azure sign-in..."
$account = Az account show --query name -o tsv
Write-Host "  Subscription: $account"

# ---- The plan iehappynews-api runs on ----
$planId = Az webapp show -g $ResourceGroup -n $ExistingApp --query appServicePlanId -o tsv
$plan = Az appservice plan show --ids $planId | ConvertFrom-Json
$linux = [bool]$plan.reserved
Write-Host "  Plan: $($plan.name), $($plan.sku.tier) $($plan.sku.name), $(if ($linux) { 'Linux' } else { 'Windows' })"
if ($plan.sku.tier -in @("Free", "Shared")) {
    Write-Warning "This plan tier has no 'Always on'. The API will sleep when idle, so reminders and report delivery only run while someone is using the site."
}

# ---- Create the web app once ----
$exists = (& az webapp show -g $ResourceGroup -n $AppName --query name -o tsv 2>$null)
if (-not $exists) {
    Write-Host "Creating web app $AppName on plan $($plan.name)..."
    $runtime = if ($linux) { "DOTNETCORE:10.0" } else { "dotnet:10" }
    Az webapp create -g $ResourceGroup -p $planId -n $AppName --runtime $runtime | Out-Null
    Az webapp update -g $ResourceGroup -n $AppName --https-only true | Out-Null
    if ($plan.sku.tier -notin @("Free", "Shared")) {
        Az webapp config set -g $ResourceGroup -n $AppName --always-on true | Out-Null
    }
}

# ---- Settings: only the ones that are missing are added, so a redeploy never changes them ----
$current = @{}
(Az webapp config appsettings list -g $ResourceGroup -n $AppName | ConvertFrom-Json) | ForEach-Object { $current[$_.name] = $_.value }

$keysPath = if ($linux) { "/home/data/bidaggregator/keys" } else { "D:\home\data\bidaggregator\keys" }
$outbox = if ($linux) { "/home/data/bidaggregator/outbox" } else { "D:\home\data\bidaggregator\outbox" }
$wanted = [ordered]@{
    "ASPNETCORE_ENVIRONMENT"              = "Production"
    "App__PublicUrl"                      = $SiteUrl
    # Signs the answer links in emails. Made once here; never change it, or links already sent stop working.
    "App__Secret"                         = [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(48))
    "App__WebhookPassword"                = [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(24)).Replace("/", "_").Replace("+", "-")
    "DataProtection__KeysPath"            = $keysPath
    "ForwardedHeaders__TrustAllProxies"   = "true"
    "Database__ApplyMigrationsOnStartup"  = "false"
}
$ask = [ordered]@{
    "ConnectionStrings__DefaultConnection" = "Database connection string (the iehappynews Azure SQL database, user bidagg_app)"
    "App__SenderAddress"                   = "Sender name and postal address printed on every notice, e.g. 'BidAggregator LLC, 123 Main St, Eugene, OR 97401'"
}
$add = @()
foreach ($k in $wanted.Keys) { if (-not $current.ContainsKey($k)) { $add += "$k=$($wanted[$k])" } }
foreach ($k in $ask.Keys) {
    if (-not $current.ContainsKey($k)) {
        $v = Read-Host $ask[$k]
        if (-not $v) { throw "$k is required." }
        $add += "$k=$v"
    }
}
if (-not $current.ContainsKey("Email__Host") -and -not $current.ContainsKey("Email__SaveToFolder")) {
    $smtp = Read-Host "SMTP server for notices (e.g. smtp.postmarkapp.com). Leave empty to test without sending email"
    if ($smtp) {
        $add += "Email__Host=$smtp"
        $add += "Email__Port=$(Read-Host 'SMTP port [587]' | ForEach-Object { if ($_) { $_ } else { '587' } })"
        $add += "Email__Username=$(Read-Host 'SMTP user name')"
        $add += "Email__Password=$(Read-Host 'SMTP password')"
        $add += "Email__From=$(Read-Host 'From address, e.g. notices@bidaggregator.com')"
    } else {
        Write-Warning "No mail server: notices are saved on the server in $outbox and NOT sent. Add Email__Host later in the portal."
        $add += "Email__SaveToFolder=true"
        $add += "Email__Folder=$outbox"
    }
}
if ($add.Count -gt 0) {
    Write-Host "Adding $($add.Count) setting(s) to $AppName..."
    Az webapp config appsettings set -g $ResourceGroup -n $AppName --settings @add -o none
}

# ---- Build and upload ----
$publish = Join-Path $env:TEMP "bidaggregator-api-publish"
$zip = Join-Path $env:TEMP "bidaggregator-api.zip"
Remove-Item $publish, $zip -Recurse -Force -ErrorAction SilentlyContinue
Write-Host "Building..."
dotnet publish $project -c Release -o $publish
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed" }
# Zip with forward-slash paths: Compress-Archive writes backslashes, which Linux App Service rejects.
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$archive = [IO.Compression.ZipFile]::Open($zip, "Create")
try {
    Get-ChildItem $publish -Recurse -File | ForEach-Object {
        $name = $_.FullName.Substring($publish.Length + 1).Replace("\", "/")
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $_.FullName, $name) | Out-Null
    }
} finally { $archive.Dispose() }
Write-Host "Uploading..."
Az webapp deploy -g $ResourceGroup -n $AppName --src-path $zip --type zip -o none

$apiUrl = "https://$AppName.azurewebsites.net"
Write-Host ""
Write-Host "API deployed: $apiUrl" -ForegroundColor Green
Write-Host "Check it: $apiUrl/api/auth/me should answer 401 (not signed in), not 500."
Write-Host "In Netlify, set API_INTERNAL_URL=$apiUrl and redeploy the site, if not done yet."
