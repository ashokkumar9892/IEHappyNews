# Builds and deploys the IE Happy News API (iehappynews-api), which also hosts BidAggregator under /api/bid
# and TakeoffXpress under /api/takeoff (TAKEOFFXPRESS_DEPLOYMENT.md; pass -TakeoffSiteUrl the first time to switch it on).
#
# Needs: .NET 10 SDK and the Azure CLI, signed in (az login). Run from the repo root:
#
#   .\deploy\deploy-api.ps1
#
# The first time, it adds BidAggregator's settings (BidAggregator__...) to iehappynews-api. Settings already there are never
# changed, and the newspaper's own settings are never touched. If the old separate app bidaggregator-api still exists, its
# BidAggregator settings are copied from it.

param(
    [string]$ResourceGroup = "TradeAlgoResource",
    [string]$AppName = "iehappynews-api",
    [string]$OldApp = "bidaggregator-api",
    [string]$BidSiteUrl = "https://bidaggregator.netlify.app",
    [string]$TakeoffSiteUrl = ""
)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root "backend\src\IEHappyNews.Api"

# Named Invoke-Az, not Az: PowerShell ignores case, so a function called Az would call itself.
function Invoke-Az { $out = & az.cmd @args; if ($LASTEXITCODE -ne 0) { throw "az $($args -join ' ') failed" }; return ($out -join "`n") }
function New-Secret([int]$bytes) {
    $b = New-Object byte[] $bytes
    [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b)
    return [Convert]::ToBase64String($b).Replace("/", "_").Replace("+", "-").TrimEnd("=")
}
function Get-Settings([string]$app) {
    $map = @{}
    (Invoke-Az webapp config appsettings list -g $ResourceGroup -n $app | ConvertFrom-Json) | ForEach-Object { $map[$_.name] = $_.value }
    return $map
}

Write-Host "Checking Azure sign-in..."
Write-Host "  Subscription: $(Invoke-Az account show --query name -o tsv)"

# ---- BidAggregator settings on iehappynews-api (only the missing ones) ----
$current = Get-Settings $AppName
$ErrorActionPreference = "Continue"
$oldExists = (& az.cmd webapp list -g $ResourceGroup --query "[?name=='$OldApp'].name" -o tsv)
$ErrorActionPreference = "Stop"
$old = if ($oldExists) { Write-Host "  Copying BidAggregator settings from $OldApp"; Get-Settings $OldApp } else { @{} }

$wanted = [ordered]@{
    "App__PublicUrl"      = $BidSiteUrl
    # Signs the answer links in emails. Never change it once notices have gone out, or those links stop working.
    "App__Secret"         = New-Secret 48
    "App__WebhookPassword" = New-Secret 24
    "App__SenderAddress"  = "BidAggregator (postal address to be added)"
    "App__InboundAddress" = $null
    "Email__Host"         = $null
    "Email__Port"         = $null
    "Email__Username"     = $null
    "Email__Password"     = $null
    "Email__From"         = $null
    "Anthropic__ApiKey"   = $null
}
$add = @()
foreach ($k in $wanted.Keys) {
    $name = "BidAggregator__$k"
    if ($current.ContainsKey($name)) { continue }
    $value = if ($old.ContainsKey($k) -and $old[$k]) { $old[$k] } else { $wanted[$k] }
    if ($value) { $add += @{ name = $name; value = $value; slotSetting = $false } }
}
$hasMail = $current.ContainsKey("BidAggregator__Email__Host") -or ($add | Where-Object { $_.name -eq "BidAggregator__Email__Host" })
if (-not $hasMail -and -not $current.ContainsKey("BidAggregator__Email__SaveToFolder")) {
    Write-Warning "No mail server for BidAggregator: notices are saved in /home/data/bidaggregator/outbox and NOT sent. Set BidAggregator__Email__Host later."
    $add += @{ name = "BidAggregator__Email__SaveToFolder"; value = "true"; slotSetting = $false }
    $add += @{ name = "BidAggregator__Email__Folder"; value = "/home/data/bidaggregator/outbox"; slotSetting = $false }
}

# ---- TakeoffXpress settings (only the missing ones, and only once it has a website address) ----
if ($TakeoffSiteUrl -or $current.ContainsKey("TakeoffXpress__App__PublicUrl")) {
    $takeoff = [ordered]@{
        "App__PublicUrl"       = $TakeoffSiteUrl
        "App__WebhookPassword" = New-Secret 24
        # Under /home but outside wwwroot, so a deployment never touches the plans.
        "Storage__PlansPath"   = "/home/data/takeoffxpress/plans"
    }
    if (-not $current.ContainsKey("TakeoffXpress__Email__Host")) {
        Write-Warning "No mail server for TakeoffXpress: lists are saved in /home/data/takeoffxpress/outbox and NOT sent. Set TakeoffXpress__Email__Host later."
        $takeoff["Email__SaveToFolder"] = "true"
        $takeoff["Email__Folder"] = "/home/data/takeoffxpress/outbox"
    }
    foreach ($k in $takeoff.Keys) {
        if (-not $current.ContainsKey("TakeoffXpress__$k")) { $add += @{ name = "TakeoffXpress__$k"; value = $takeoff[$k]; slotSetting = $false } }
    }
}
if ($add.Count -gt 0) {
    Write-Host "Adding $($add.Count) BidAggregator and TakeoffXpress setting(s) to $AppName (the newspaper's settings are not changed)..."
    # Passed as a file: passwords can contain characters (; & ^) that the command line would break.
    $settingsFile = Join-Path $env:TEMP "iehn-bidagg-settings.json"
    ConvertTo-Json -InputObject @($add) | Set-Content -Path $settingsFile -Encoding UTF8
    try { Invoke-Az webapp config appsettings set -g $ResourceGroup -n $AppName --settings "@$settingsFile" -o none }
    finally { Remove-Item $settingsFile -Force -ErrorAction SilentlyContinue }
}

# ---- Build and upload ----
$publish = Join-Path $env:TEMP "iehappynews-api-publish"
$zip = Join-Path $env:TEMP "iehappynews-api.zip"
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
Write-Host "Uploading to $AppName..."
Invoke-Az webapp deploy -g $ResourceGroup -n $AppName --src-path $zip --type zip -o none

$api = "https://$AppName.azurewebsites.net"
Write-Host ""
Write-Host "Deployed: $api" -ForegroundColor Green
Write-Host "Check:  $api/api/health  -> ok (newspaper)"
Write-Host "        $api/api/bid/auth/me  -> 401 (BidAggregator is on). 404 means its settings are missing."
Write-Host "        $api/api/takeoff/auth/me  -> 401 (TakeoffXpress is on). 404 means it is not switched on."
