<#
  Starts pwnlabs so other devices can use it: those in the same local network (a laptop, a VM),
  or, with -Tailscale, those in your Tailscale network, wherever they are.
  The database, the API, the client and the labs all run on this PC.

  Usage:  ./scripts/start-lan.ps1
          ./scripts/start-lan.ps1 -Address 192.168.1.50    (when the PC has several networks)
          ./scripts/start-lan.ps1 -Tailscale
          ./scripts/start-lan.ps1 -Tailscale -TrustedCertificate
              No certificate warning in the browser. Tailscale gets the certificate from Let's Encrypt, and the name
              of this PC then stays in the public list of certificates.
  Stop:   Ctrl+C in this window. It also stops the API window.
#>
param([string]$Address, [switch]$Tailscale, [switch]$TrustedCertificate)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$ruleName = 'pwnlabs from LAN'
$ports = '4200', '20000-20999'
$certificate = @()
. "$PSScriptRoot/network.ps1"

if ($TrustedCertificate -and -not $Tailscale) { throw '-TrustedCertificate works only together with -Tailscale.' }

if ($Tailscale) {
    $place = Get-TailscalePlace
    $Address, $siteName = $place.Address, $place.Name
}
else {
    if (-not $Address) { $Address = Get-LanAddress }
    if (-not $Address) { throw 'This PC is not connected to a network.' }
    $siteName = $Address
}

# The rooms are vulnerable on purpose, so only a network marked as private is accepted.
$public = Get-PublicNetwork $Address
if ($public) { throw "'$public' is a public network. Use a network you trust and set it to Private in the Windows network settings." }

foreach ($port in 4200, 7173) {
    if (Get-NetTCPConnection -LocalPort $port -State Listen -ErrorAction SilentlyContinue) {
        throw "Port $port is already in use. Stop the API and the client that are running, then try again."
    }
}

# Tailscale has its own rule, which lets in the devices of its network.
if (-not $Tailscale) { Show-FirewallHint $ruleName $ports }

if ($TrustedCertificate) {
    $certificate = '--ssl-cert', 'certs/tailscale.pem', '--ssl-key', 'certs/tailscale.key'
    Save-TailscaleCertificate $siteName "$root/client/certs"
}

docker compose --project-directory $root up -d
if ($LASTEXITCODE -ne 0) { throw 'The database did not start. Is Docker Desktop running?' }

docker image inspect pwnlabs/lab-gateway | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'The images are missing. Run .\rooms\build-all.ps1 first.' }

# Used by the API process only; the https profile keeps the rest of the settings.
$labSettings = @{
    Labs__BindAddress   = $Address
    Labs__PublicHost    = $Address
    Labs__HostPortRange = $ports[1]
    # For the link that creates the owner of a new installation.
    Server__PublicUrl   = "https://${siteName}:4200"
}
$labSettings.GetEnumerator() | ForEach-Object { Set-Item "env:$($_.Key)" $_.Value }

$api = Start-Process dotnet -PassThru -WorkingDirectory $root `
    -ArgumentList 'run', '--project', 'server/src/Pwnlabs.Api', '--launch-profile', 'https'

try {
    Write-Host "`nOpen on every device:  https://${siteName}:4200" -ForegroundColor Green
    if ($Tailscale) { Write-Host 'The device must have Tailscale on, in the same network as this PC.' }
    if (-not $TrustedCertificate) { Write-Host 'The browser warns about the certificate the first time. Accept it.' }
    Write-Host ''
    Push-Location (Join-Path $root 'client')
    # Small files: a whole class downloads them over the network. Works without internet too.
    npx ng serve --host $Address --configuration lan @certificate
}
finally {
    Pop-Location
    taskkill /PID $api.Id /T /F 2>$null | Out-Null
    $labSettings.Keys | ForEach-Object { Remove-Item "env:$_" -ErrorAction SilentlyContinue }
}
