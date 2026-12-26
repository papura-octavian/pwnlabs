# Used by pwnlabs.ps1 and scripts/start-lan.ps1: which address of this PC the other devices open.

# The name and the address in Tailscale. It also warns before Tailscale signs this PC out.
function Get-TailscalePlace {
    $command = Get-Command tailscale -ErrorAction SilentlyContinue
    if (-not $command) { throw 'Tailscale is not installed on this PC. Get it from https://tailscale.com/download' }
    $status = & $command.Source status --json | ConvertFrom-Json
    if ($status.BackendState -ne 'Running') { throw "Tailscale is not connected ($($status.BackendState)). Open it and sign in." }

    # After this day the PC leaves the Tailscale network until somebody signs in on it again.
    if ($status.Self.KeyExpiry) {
        # Windows PowerShell gives the date as text, PowerShell 7 as a date.
        $expires = ([datetime]$status.Self.KeyExpiry).ToLocalTime()
        if ($expires -lt (Get-Date).AddDays(60)) {
            Write-Warning "Tailscale signs this PC out on $($expires.ToString('d MMMM yyyy')). To stop that: https://login.tailscale.com/admin/machines, the menu of this PC, Disable key expiry."
        }
    }

    $address = $status.Self.TailscaleIPs | Where-Object { $_ -notlike '*:*' } | Select-Object -First 1
    # The name stays the same when the address changes, but only devices with MagicDNS know it.
    $name = if ($status.CurrentTailnet.MagicDNSEnabled) { $status.Self.DNSName.TrimEnd('.') } else { $address }
    [pscustomobject]@{ Address = $address; Name = $name }
}

# A certificate that browsers know, from Let's Encrypt. Tailscale keeps it and renews it when it is about to expire.
function Save-TailscaleCertificate([string]$Name, [string]$Folder) {
    tailscale cert --cert-file "$Folder/tailscale.pem" --key-file "$Folder/tailscale.key" $Name
    if ($LASTEXITCODE -ne 0) { throw 'Tailscale gave no certificate. Turn on HTTPS Certificates at https://login.tailscale.com/admin/dns, or start without -TrustedCertificate.' }
}

# The address of the network card that leads to the router.
function Get-LanAddress {
    $route = Get-NetRoute -DestinationPrefix '0.0.0.0/0' -ErrorAction SilentlyContinue |
        Sort-Object { $_.RouteMetric + $_.InterfaceMetric } | Select-Object -First 1
    if ($route) { (Get-NetIPAddress -InterfaceIndex $route.ifIndex -AddressFamily IPv4 | Select-Object -First 1).IPAddress }
}

# The name of the network of an address when Windows marks it as public, otherwise nothing.
function Get-PublicNetwork([string]$Address) {
    $card = Get-NetIPAddress -IPAddress $Address -ErrorAction SilentlyContinue
    if (-not $card) { throw "This PC does not have the address $Address." }

    $network = Get-NetConnectionProfile -InterfaceIndex $card.InterfaceIndex -ErrorAction SilentlyContinue
    if ($network -and $network.NetworkCategory -eq 'Public') { $network.Name }
}

# The networks of homes, schools and VPNs. 100.64.0.0/10 is the one of Tailscale.
function Test-PrivateAddress([string]$Address) {
    $Address -match '^(10\.|192\.168\.|172\.(1[6-9]|2\d|3[01])\.|100\.(6[4-9]|[7-9]\d|1[01]\d|12[0-7])\.)'
}

# The name of the network card of an address when it is not a real one, as with a VPN. Windows calls such networks public.
function Get-VirtualCard([string]$Address) {
    $card = Get-NetIPAddress -IPAddress $Address -ErrorAction SilentlyContinue
    if (-not $card) { return }
    $adapter = Get-NetAdapter -InterfaceIndex $card.InterfaceIndex -IncludeHidden -ErrorAction SilentlyContinue
    if ($adapter -and -not $adapter.HardwareInterface) { $adapter.Name }
}

# The command that lets the network in, when no rule with this name exists yet: the local one, or that of a VPN card.
function Show-FirewallHint([string]$RuleName, [string[]]$Ports, [string]$Card) {
    if (Get-NetFirewallRule -DisplayName $RuleName -ErrorAction SilentlyContinue) { return }
    $who = if ($Card) { "-InterfaceAlias '$Card'" } else { '-RemoteAddress LocalSubnet -Profile Private' }
    Write-Warning 'Other devices cannot connect yet. Run this once, in PowerShell as Administrator:'
    Write-Host "New-NetFirewallRule -DisplayName '$RuleName' -Direction Inbound -Protocol TCP -LocalPort $($Ports -join ',') $who -Action Allow`n"
}
