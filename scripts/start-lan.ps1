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

if ($TrustedCertificate -and -not $Tailscale) { throw '-TrustedCertificate works only together with -Tailscale.' }

if ($Tailscale) {
    $command = Get-Command tailscale -ErrorAction SilentlyContinue
    if (-not $command) { throw 'Tailscale is not installed on this PC. Get it from https://tailscale.com/download' }
    $status = & $command.Source status --json | ConvertFrom-Json
    if ($status.BackendState -ne 'Running') { throw "Tailscale is not connected ($($status.BackendState)). Open it and sign in." }

    $Address = $status.Self.TailscaleIPs | Where-Object { $_ -notlike '*:*' } | Select-Object -First 1
    # The name stays the same when the address changes, but only devices with MagicDNS know it.
    $siteName = if ($status.CurrentTailnet.MagicDNSEnabled) { $status.Self.DNSName.TrimEnd('.') } else { $Address }

    # After this day the PC leaves the Tailscale network until somebody signs in on it again.
    if ($status.Self.KeyExpiry) {
        # Windows PowerShell gives the date as text, PowerShell 7 as a date.
        $expires = ([datetime]$status.Self.KeyExpiry).ToLocalTime()
        if ($expires -lt (Get-Date).AddDays(60)) {
            Write-Warning "Tailscale signs this PC out on $($expires.ToString('d MMMM yyyy')). To stop that: https://login.tailscale.com/admin/machines, the menu of this PC, Disable key expiry."
        }
    }
}

# The address of the network card that leads to the router.
if (-not $Address) {
    $route = Get-NetRoute -DestinationPrefix '0.0.0.0/0' |
        Sort-Object { $_.RouteMetric + $_.InterfaceMetric } | Select-Object -First 1
    if (-not $route) { throw 'This PC is not connected to a network.' }
    $Address = (Get-NetIPAddress -InterfaceIndex $route.ifIndex -AddressFamily IPv4 | Select-Object -First 1).IPAddress
}
$card = Get-NetIPAddress -IPAddress $Address -ErrorAction SilentlyContinue
if (-not $card) { throw "This PC does not have the address $Address." }

if (-not $Tailscale) { $siteName = $Address }

# The rooms are vulnerable on purpose, so only a network marked as private is accepted.
$network = Get-NetConnectionProfile -InterfaceIndex $card.InterfaceIndex -ErrorAction SilentlyContinue
if ($network -and $network.NetworkCategory -eq 'Public') {
    throw "'$($network.Name)' is a public network. Use a network you trust and set it to Private in the Windows network settings."
}

foreach ($port in 4200, 7173) {
    if (Get-NetTCPConnection -LocalPort $port -State Listen -ErrorAction SilentlyContinue) {
        throw "Port $port is already in use. Stop the API and the client that are running, then try again."
    }
}

# Tailscale has its own rule, which lets in the devices of its network.
if (-not $Tailscale -and -not (Get-NetFirewallRule -DisplayName $ruleName -ErrorAction SilentlyContinue)) {
    Write-Warning "Other devices cannot connect yet. Run this once, in PowerShell as Administrator:"
    Write-Host "New-NetFirewallRule -DisplayName '$ruleName' -Direction Inbound -Protocol TCP -LocalPort $($ports -join ',') -RemoteAddress LocalSubnet -Profile Private -Action Allow`n"
}

if ($TrustedCertificate) {
    $certificate = '--ssl-cert', 'certs/tailscale.pem', '--ssl-key', 'certs/tailscale.key'
    # Tailscale keeps the certificate and renews it when it is about to expire.
    & $command.Source cert --cert-file "$root/client/certs/tailscale.pem" --key-file "$root/client/certs/tailscale.key" $siteName
    if ($LASTEXITCODE -ne 0) { throw 'Tailscale gave no certificate. Turn on HTTPS Certificates at https://login.tailscale.com/admin/dns, or start without -TrustedCertificate.' }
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
