<#
  Starts pwnlabs so other devices in the same local network (a laptop, a VM) can use it.
  The database, the API, the client and the labs all run on this PC.

  Usage:  ./scripts/start-lan.ps1
          ./scripts/start-lan.ps1 -Address 192.168.1.50    (when the PC has several networks)
  Stop:   Ctrl+C in this window. It also stops the API window.
#>
param([string]$Address)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$ruleName = 'pwnlabs from LAN'
$ports = '4200', '20000-20999'

# The address of the network card that leads to the router.
if (-not $Address) {
    $route = Get-NetRoute -DestinationPrefix '0.0.0.0/0' |
        Sort-Object { $_.RouteMetric + $_.InterfaceMetric } | Select-Object -First 1
    if (-not $route) { throw 'This PC is not connected to a network.' }
    $Address = (Get-NetIPAddress -InterfaceIndex $route.ifIndex -AddressFamily IPv4 | Select-Object -First 1).IPAddress
}
$card = Get-NetIPAddress -IPAddress $Address -ErrorAction SilentlyContinue
if (-not $card) { throw "This PC does not have the address $Address." }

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

if (-not (Get-NetFirewallRule -DisplayName $ruleName -ErrorAction SilentlyContinue)) {
    Write-Warning "Other devices cannot connect yet. Run this once, in PowerShell as Administrator:"
    Write-Host "New-NetFirewallRule -DisplayName '$ruleName' -Direction Inbound -Protocol TCP -LocalPort $($ports -join ',') -RemoteAddress LocalSubnet -Profile Private -Action Allow`n"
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
    Server__PublicUrl   = "https://${Address}:4200"
}
$labSettings.GetEnumerator() | ForEach-Object { Set-Item "env:$($_.Key)" $_.Value }

$api = Start-Process dotnet -PassThru -WorkingDirectory $root `
    -ArgumentList 'run', '--project', 'server/src/Pwnlabs.Api', '--launch-profile', 'https'

try {
    Write-Host "`nOpen on every device:  https://${Address}:4200" -ForegroundColor Green
    Write-Host "The browser warns about the certificate the first time. Accept it.`n"
    Push-Location (Join-Path $root 'client')
    # Small files: a whole class downloads them over the network. Works without internet too.
    npx ng serve --host $Address --configuration lan
}
finally {
    Pop-Location
    taskkill /PID $api.Id /T /F 2>$null | Out-Null
    $labSettings.Keys | ForEach-Object { Remove-Item "env:$_" -ErrorAction SilentlyContinue }
}
