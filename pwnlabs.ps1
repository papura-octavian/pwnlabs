<#
  Installs and runs pwnlabs on this PC. It needs only Docker Desktop.

  Install:
      powershell -ExecutionPolicy Bypass -File .\pwnlabs.ps1 install
  In a downloaded version (it has a version.txt) this downloads the images of that version. In a clone of the
  repository it builds everything from the source code, and updates it after a git pull.

  Then, any time:
      .\pwnlabs.ps1 start      after the PC was restarted
      .\pwnlabs.ps1 stop
      .\pwnlabs.ps1 status

  Who can open it (for install and start):
      (nothing)                the devices of the local network
      -OnlyThisPC              nobody else
      -Address 192.168.1.50    when the PC has several networks
      -Tailscale               the devices of your Tailscale network, from anywhere
      -Tailscale -TrustedCertificate   the same, without the certificate warning of the browser

  -WithoutKali skips the Kali desktop, the largest part (about 9 GB). Install again without it to add Kali later.
#>
param(
    [Parameter(Mandatory)][ValidateSet('install', 'start', 'stop', 'status')][string]$Command,
    [string]$Address, [switch]$OnlyThisPC, [switch]$Tailscale, [switch]$TrustedCertificate, [switch]$WithoutKali
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$app = Join-Path $root 'app'
$data = Join-Path $root 'data'
$program = Join-Path $app 'Pwnlabs.Api.exe'
$log = Join-Path $data 'pwnlabs.log'
$labPorts = '20000-20999'
. "$root/scripts/network.ps1"

if ($TrustedCertificate -and -not $Tailscale) { throw '-TrustedCertificate works only together with -Tailscale.' }

function Get-Settings([string]$Name = '.env') {
    $settings = @{}
    $file = Join-Path $root $Name
    if (Test-Path $file) {
        foreach ($line in Get-Content $file -Encoding UTF8) {
            if ($line -match '^\s*([A-Za-z_]\w*)\s*=\s*(.*?)\s*$') { $settings[$Matches[1]] = $Matches[2] -replace '^([''"])(.*)\1$', '$2' }
        }
    }
    $settings
}

function New-Secret([int]$Bytes) {
    $random = New-Object byte[] $Bytes
    [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($random)
    -join ($random | ForEach-Object { $_.ToString('x2') })
}

# Writes what is missing in .env and leaves the rest as it is.
function Initialize-Settings {
    $settings = Get-Settings
    if (-not $settings.POSTGRES_PASSWORD) {
        $project = if ($env:COMPOSE_PROJECT_NAME) { $env:COMPOSE_PROJECT_NAME } else { (Split-Path $root -Leaf).ToLower() }
        if (docker volume ls --quiet --filter "name=^$($project)_pgdata$") {
            throw "The database of an earlier installation is still here (Docker volume $($project)_pgdata), but its password is not in .env. Put the old .env back."
        }
    }

    $new = [ordered]@{ POSTGRES_DB = 'pwnlabs'; POSTGRES_USER = 'pwnlabs'; POSTGRES_PASSWORD = (New-Secret 24); PWNLABS_JWT_KEY = (New-Secret 64) }
    $lines = $new.GetEnumerator() | Where-Object { -not $settings[$_.Key] } | ForEach-Object { "$($_.Key)=$($_.Value)" }
    if (-not $lines) { return }

    $file = Join-Path $root '.env'
    $before = if (Test-Path $file) { [IO.File]::ReadAllText($file).TrimEnd() + "`n" } else { '' }
    [IO.File]::WriteAllText($file, $before + ($lines -join "`n") + "`n")
}

# The program this script started, if it still runs.
function Get-Running {
    $running = Get-Process -Name 'Pwnlabs.Api' -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $program }
    $running | Select-Object -First 1
}

function Stop-Pwnlabs {
    $running = Get-Running
    if (-not $running) { return $false }
    Stop-Process -Id $running.Id -Force
    $running.WaitForExit(10000) | Out-Null
    $true
}

function Test-Health([int]$Port) { (curl.exe --silent --insecure --max-time 3 "https://localhost:$Port/health") -eq 'Healthy' }

function Start-Pwnlabs {
    if (-not (Test-Path $program)) { throw 'pwnlabs is not installed yet. Run: .\pwnlabs.ps1 install' }
    $settings = Get-Settings
    $port = if ($settings.PWNLABS_PORT) { [int]$settings.PWNLABS_PORT } else { 8443 }
    $databasePort = if ($settings.DB_PORT) { $settings.DB_PORT } else { 5433 }
    New-Item -ItemType Directory -Force $data | Out-Null

    # Where it opens.
    $place = $null
    if ($Tailscale) { $place = Get-TailscalePlace }
    elseif (-not $OnlyThisPC) {
        $found = if ($Address) { $Address } else { Get-LanAddress }
        $public = if ($found) { Get-PublicNetwork $found }
        # The rooms are vulnerable on purpose, so only a network marked as private is accepted.
        if ($public -and $Address) { throw "'$public' is a public network. Use a network you trust and set it to Private in the Windows network settings." }
        if ($public) { Write-Warning "'$public' is a public network, so pwnlabs opens only on this PC. If you trust it, set it to Private in the Windows network settings and start again." }
        elseif (-not $found) { Write-Warning 'This PC is not connected to a network, so pwnlabs opens only here.' }
        else { $place = [pscustomobject]@{ Address = $found; Name = $found } }
    }
    $url = if ($place) { "https://$($place.Name):$port" } else { "https://localhost:$port" }

    if (Stop-Pwnlabs) { Write-Host 'Stopped the pwnlabs that was running.' }
    if (Get-NetTCPConnection -LocalPort $port -State Listen -ErrorAction SilentlyContinue) {
        throw "Port $port is used by another program. Put another one in .env, for example PWNLABS_PORT=9443."
    }

    docker compose --project-directory $root up --detach --wait
    if ($LASTEXITCODE -ne 0) { throw 'The database did not start. The lines above say why.' }

    $quoted = $settings.POSTGRES_PASSWORD -replace '"', '""'
    $values = @{
        'ConnectionStrings__DefaultConnection' = "Host=127.0.0.1;Port=$databasePort;Database=$($settings.POSTGRES_DB);Username=$($settings.POSTGRES_USER);Password=`"$quoted`""
        'Jwt__Key'                             = $settings.PWNLABS_JWT_KEY
        'ASPNETCORE_ENVIRONMENT'               = 'Production'
        'ASPNETCORE_URLS'                      = "https://localhost:$port"
        'Server__PublicUrl'                    = $url
    }
    if ($place) {
        $values.ASPNETCORE_URLS += ";https://$($place.Address):$port"
        $values.Labs__BindAddress = $place.Address
        $values.Labs__PublicHost = $place.Address
        $values.Labs__HostPortRange = $labPorts
    }
    if ($TrustedCertificate) {
        Save-TailscaleCertificate $place.Name $data
        $values.Kestrel__Certificates__Default__Path = "$data/tailscale.pem"
        $values.Kestrel__Certificates__Default__KeyPath = "$data/tailscale.key"
    }

    # The secrets go only to the program, and leave this window again.
    $before = @{}
    try {
        foreach ($name in $values.Keys) { $before[$name] = [Environment]::GetEnvironmentVariable($name); Set-Item "env:$name" $values[$name] }
        # Through cmd, which writes the log: started directly with its output in a file, the program would also keep
        # the output of this script open, and whatever reads that would wait until pwnlabs stops.
        $process = Start-Process cmd.exe -ArgumentList "/d /s /c `"`"$program`" > `"$log`" 2>&1`"" -WorkingDirectory $app -WindowStyle Hidden -PassThru
    }
    finally {
        foreach ($name in $before.Keys) { if ($null -eq $before[$name]) { Remove-Item "env:$name" -ErrorAction SilentlyContinue } else { Set-Item "env:$name" $before[$name] } }
    }

    $end = (Get-Date).AddSeconds(90)
    while (-not (Test-Health $port)) {
        if ($process.HasExited -or (Get-Date) -gt $end) {
            Get-Content $log -Tail 25 | Write-Host
            throw "pwnlabs did not start. The whole log is in $log"
        }
        Start-Sleep -Milliseconds 500
    }

    Write-Host "`npwnlabs runs at  $url" -ForegroundColor Green
    if (-not $TrustedCertificate) { Write-Host 'The browser warns about the certificate the first time. Accept it.' }
    $link = Select-String -Path $log -Pattern 'https://\S+/invite/\S+' | Select-Object -First 1
    if ($link) { Write-Host "`nOpen this link to create the first account, the owner of the server:`n`n    $($link.Matches[0].Value)`n" -ForegroundColor Green }
    if ($place -and -not $Tailscale) { Show-FirewallHint 'pwnlabs' "$port", $labPorts }
}

# The images of a downloaded version, under the names that pwnlabs and the Dockerfiles of the rooms use.
function Get-Image($Version, [string[]]$Names) {
    foreach ($name in $Names) {
        $remote = "$($Version.IMAGES):$($Version.VERSION)-$name"
        Write-Host "Downloading $name"
        docker pull $remote
        if ($LASTEXITCODE -ne 0) { throw "The image $name could not be downloaded. The lines above say why." }
        docker tag $remote "pwnlabs/$($name):latest"
        if ($LASTEXITCODE -ne 0) { throw "The image $name could not be named." }
        docker rmi $remote | Out-Null
    }
}

function Build-Program {
    $kind = if ($env:PROCESSOR_ARCHITECTURE -eq 'ARM64') { 'win-arm64' } else { 'win-x64' }

    Write-Host 'Building pwnlabs. The first time takes a few minutes.'
    $new = "$app.new"
    if (Test-Path $new) { Remove-Item $new -Recurse -Force }
    docker build --quiet --file "$root/installation/Dockerfile" --build-arg "RUNTIME=$kind" --output "type=local,dest=$new" $root
    if ($LASTEXITCODE -ne 0) { throw 'Building pwnlabs failed. The lines above say why.' }
}

function Install-Pwnlabs {
    Initialize-Settings
    $version = Get-Settings 'version.txt'
    if ($version.VERSION) {
        Get-Image $version ($version.BASE_IMAGES -split ' ')
    }
    else {
        Build-Program
        & "$root/rooms/build-all.ps1" -Except kali-desktop
    }

    # The old program runs until the new one is ready. A second install of the same version has no new one.
    if (Test-Path "$app.new") {
        Stop-Pwnlabs | Out-Null
        if (Test-Path $app) { Remove-Item $app -Recurse -Force }
        Move-Item "$app.new" $app
    }
    Start-Pwnlabs

    if ($WithoutKali) { return }
    Write-Host 'You can use pwnlabs now. The last part is the Kali desktop, the largest one: a few GB.'
    try {
        if ($version.VERSION) { Get-Image $version 'kali-desktop' } else { & "$root/rooms/build-all.ps1" -Only kali-desktop }
        Write-Host 'Everything is installed.' -ForegroundColor Green
    }
    catch {
        Write-Warning "pwnlabs is installed and runs, but without the Kali desktop: $_ To try again: $(Join-Path $root 'pwnlabs.cmd') install"
    }
}

if ($Command -eq 'stop') {
    Write-Host $(if (Stop-Pwnlabs) { 'pwnlabs is stopped. The database keeps running in Docker.' } else { 'pwnlabs was not running.' })
    return
}
if ($Command -eq 'status') {
    Write-Host $(if (Get-Running) { "pwnlabs runs. Its log: $log" } else { 'pwnlabs does not run.' })
    return
}

if (-not (Get-Command docker -ErrorAction SilentlyContinue)) { throw 'Docker is not installed. Get Docker Desktop from https://docs.docker.com/desktop/ and start it.' }
$dockerVersion = docker version --format '{{.Server.Version}}'
if ($LASTEXITCODE -ne 0) { throw 'Docker does not answer. Start Docker Desktop and try again.' }
# Older ones cannot close the network of a lab completely.
if ([int]($dockerVersion -split '\.')[0] -lt 28) { throw "Docker $dockerVersion is too old. pwnlabs needs 28 or newer: update Docker Desktop." }

if ($Command -eq 'install') { Install-Pwnlabs } else { Start-Pwnlabs }
