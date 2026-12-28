<#
  Installs and runs pwnlabs on this PC. It needs only Docker Desktop.

  Install:
      powershell -ExecutionPolicy Bypass -File .\pwnlabs.ps1 install
  In a downloaded version (it has a version.txt) this downloads the images of that version. In a clone of the
  repository it builds everything from the source code, and updates it after a git pull.

  All commands and options:
      .\pwnlabs.cmd help
#>
param(
    [Parameter(Position = 0)][string]$Command, [Alias('h')][switch]$Help,
    [string]$Address, [switch]$OnlyThisPC, [switch]$Tailscale, [switch]$TrustedCertificate, [switch]$WithoutKali,
    [switch]$Yes, [switch]$DeleteData,
    [Parameter(ValueFromRemainingArguments)][string[]]$Unknown
)

$ErrorActionPreference = 'Stop'
# Only the message: where in the script it happened says nothing to the person who reads it.
trap { Write-Host $_ -ForegroundColor Red; exit 1 }
$root = $PSScriptRoot
$app = Join-Path $root 'app'
$data = Join-Path $root 'data'
$program = Join-Path $app 'Pwnlabs.Api.exe'
$log = Join-Path $data 'pwnlabs.log'
# Where the program that runs now was opened.
$linkFile = Join-Path $data 'link'
$labPorts = '20000-20999'
. "$root/scripts/network.ps1"
. "$root/scripts/windows-app.ps1"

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

# The same help is in pwnlabs.sh, with the options of Linux.
function Show-Help {
    $version = (Get-Settings 'version.txt').VERSION
    # In a clone there is no short command.
    $name = if ($version) { 'pwnlabs' } else { '.\pwnlabs.cmd' }
    Write-Host @"
pwnlabs $(if ($version) { $version } else { '(from the source code)' })
Labs for cybersecurity classes, on your own computer.

Usage:  $name <command> [options]

Every day
  start       starts it, for example after the computer was restarted
  open        starts it if it does not run, and opens the browser
  stop        stops it; the accounts and the results stay
  status      says if it runs, and at which address
  link        writes only the address, the one you give to your students

Looking after it
  update      saves the database and installs the last version
  backup      saves the accounts and the results in a file
  install     installs it, or adds the Kali desktop later
  uninstall   removes it, and asks if the accounts and the results go too
  help        shows this text

Who can open it (start, install). It remembers the choice for the next start.
  -Address auto          the devices of your local network; the first start does this
  -Address 10.8.0.1      only one network of this computer, for example a VPN
  -OnlyThisPC            nobody else
  -Tailscale             the devices of your Tailscale network, from anywhere
  -Tailscale -TrustedCertificate
                         the same, without the certificate warning in the browser

Other options
  -WithoutKali           install: skips the Kali desktop, the largest part (about 9 GB)
  -Yes                   uninstall: does not ask, and keeps the accounts and the results
  -DeleteData            uninstall: deletes the accounts, the results and the rooms too

Examples
  $name start -OnlyThisPC
  $name link | clip      copies the address

More: https://github.com/papura-octavian/pwnlabs
"@
}

if ($Help -or $Command -in '', 'help', '/?') { Show-Help; return }
$commands = 'install', 'start', 'open', 'stop', 'status', 'link', 'update', 'backup', 'uninstall'
if ($Command -notin $commands) { throw "There is no command '$Command'. To see them all: pwnlabs help" }
if ($Unknown) { throw "There is no option '$($Unknown[0])'. To see them all: pwnlabs help" }
if ($TrustedCertificate -and -not $Tailscale) { throw '-TrustedCertificate works only together with -Tailscale.' }

# Changes one value of .env, or adds it.
function Save-Setting([string]$Name, [string]$Value) {
    $file = Join-Path $root '.env'
    $lines = @([IO.File]::ReadAllLines($file) | Where-Object { $_ -notmatch "^\s*$Name\s*=" }) + "$Name=$Value"
    [IO.File]::WriteAllText($file, ($lines -join "`n") + "`n")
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
    $all = Get-Process -Name 'Pwnlabs.Api' -ErrorAction SilentlyContinue
    $running = $all | Where-Object { $_.Path -eq $program }
    # Windows hides the path of a program that an administrator started.
    if (-not $running -and ($all | Where-Object { -not $_.Path })) {
        throw 'pwnlabs was started from a PowerShell of the administrator. Stop it from such a window: pwnlabs stop. Then use a normal one.'
    }
    $running | Select-Object -First 1
}

function Get-Link { if (Test-Path $linkFile) { [IO.File]::ReadAllText($linkFile) } else { throw 'Its address is not known. Start it again: pwnlabs start' } }

function Stop-Pwnlabs {
    $running = Get-Running
    if (-not $running) { return $false }
    Stop-Process -Id $running.Id -Force
    $running.WaitForExit(10000) | Out-Null
    $true
}

function Test-Health([int]$Port) { (curl.exe --silent --insecure --max-time 3 "https://localhost:$Port/health") -eq 'Healthy' }

# Where pwnlabs opens: an address and the name for the link, or nothing when only this PC may open it.
function Get-Place([string]$Choice) {
    if ($Choice -like 'tailscale*') { return Get-TailscalePlace }
    if ($Choice -eq 'localhost') { return }

    if ($Choice -ne 'auto') {
        if (-not (Test-PrivateAddress $Choice)) { throw "$Choice is not an address of a private network. The rooms are vulnerable on purpose, so they must not be on the internet. Use a VPN." }
        if (-not (Get-NetIPAddress -IPAddress $Choice -ErrorAction SilentlyContinue)) {
            throw "This PC does not have the address $Choice. If it is the one of a VPN, start the VPN first. To go back to the local network: -Address auto"
        }
        $public = Get-PublicNetwork $Choice
        if ($public -and -not (Get-VirtualCard $Choice)) { throw "'$public' is a public network. Use a network you trust and set it to Private in the Windows network settings." }
        return [pscustomobject]@{ Address = $Choice; Name = $Choice }
    }

    $found = Get-LanAddress
    if (-not $found) { Write-Warning 'This PC is not connected to a network, so pwnlabs opens only here.'; return }
    if (-not (Test-PrivateAddress $found)) {
        Write-Warning "$found is a public address, and the rooms are vulnerable on purpose, so pwnlabs opens only on this PC. To let your students in, use a VPN: pwnlabs start -Address 10.8.0.1"
        return
    }
    $public = Get-PublicNetwork $found
    if ($public) {
        Write-Warning "'$public' is a public network, so pwnlabs opens only on this PC. If you trust it, set it to Private in the Windows network settings and start again."
        return
    }
    [pscustomobject]@{ Address = $found; Name = $found }
}

function Start-Pwnlabs {
    if (-not (Test-Path $program)) { throw 'pwnlabs is not installed yet. Run: .\pwnlabs.ps1 install' }
    $settings = Get-Settings
    $port = if ($settings.PWNLABS_PORT) { [int]$settings.PWNLABS_PORT } else { 8443 }
    $databasePort = if ($settings.DB_PORT) { $settings.DB_PORT } else { 5433 }
    New-Item -ItemType Directory -Force $data | Out-Null

    $asked = if ($TrustedCertificate) { 'tailscale-trusted' } elseif ($Tailscale) { 'tailscale' } elseif ($OnlyThisPC) { 'localhost' } else { $Address }
    $choice = if ($asked) { $asked } elseif ($settings.PWNLABS_ADDRESS) { $settings.PWNLABS_ADDRESS } else { 'auto' }
    $place = Get-Place $choice
    if ($asked) { Save-Setting 'PWNLABS_ADDRESS' $asked }
    $trusted = $choice -eq 'tailscale-trusted'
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
    if ($trusted) {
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

    [IO.File]::WriteAllText($linkFile, $url)
    Write-Host "`npwnlabs runs at  $url" -ForegroundColor Green
    if (-not $trusted) { Write-Host 'The browser warns about the certificate the first time. Accept it.' }
    $link = Select-String -Path $log -Pattern 'https://\S+/invite/\S+' | Select-Object -First 1
    if ($link) { Write-Host "`nOpen this link to create the first account, the owner of the server:`n`n    $($link.Matches[0].Value)`n" -ForegroundColor Green }
    if ($place -and $choice -notlike 'tailscale*') { Show-FirewallHint 'pwnlabs' "$port", $labPorts (Get-VirtualCard $place.Address) }
}

# The images of a downloaded version, under the names that pwnlabs and the Dockerfiles of the rooms use.
function Get-Image($Version, [string[]]$Images) {
    foreach ($image in $Images) {
        # room-base:1a2b3c is a name and the mark of its content, which stays the same while nobody changes the image.
        $name = $image -replace ':.*'
        $remote = "$($Version.IMAGES):$($image -replace ':', '-')"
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
    if ($version.VERSION) { Register-App $root $version.VERSION }

    if ($WithoutKali) { return }
    Write-Host 'You can use pwnlabs now. The last part is the Kali desktop, the largest one: a few GB.'
    try {
        if ($version.VERSION) { Get-Image $version $version.KALI_IMAGE } else { & "$root/rooms/build-all.ps1" -Only kali-desktop }
        Write-Host 'Everything is installed.' -ForegroundColor Green
    }
    catch {
        Write-Warning "pwnlabs is installed and runs, but without the Kali desktop: $_ To try again: $(Join-Path $root 'pwnlabs.cmd') install"
    }
}

function Assert-Docker {
    if (-not (Get-Command docker -ErrorAction SilentlyContinue)) { throw 'Docker is not installed. Get Docker Desktop from https://docs.docker.com/desktop/ and start it.' }
    $dockerVersion = docker version --format '{{.Server.Version}}'
    if ($LASTEXITCODE -ne 0) { throw 'Docker does not answer. Start Docker Desktop and try again.' }
    # Older ones cannot close the network of a lab completely.
    if ([int]($dockerVersion -split '\.')[0] -lt 28) { throw "Docker $dockerVersion is too old. pwnlabs needs 28 or newer: update Docker Desktop." }
}

function Open-Pwnlabs {
    # From the Start menu: the window closes at the end, so an error waits to be read.
    try {
        if (-not (Get-Running)) { Assert-Docker; Start-Pwnlabs }
        $settings = Get-Settings
        Start-Process "https://localhost:$(if ($settings.PWNLABS_PORT) { $settings.PWNLABS_PORT } else { 8443 })"
    }
    catch {
        Write-Host $_ -ForegroundColor Red
        Read-Host 'Press Enter to close' | Out-Null
        exit 1
    }
}

# Saves the accounts and the results. The dump is made inside the container and copied out.
function Backup-Database {
    $folder = Join-Path $data 'backups'
    $file = Join-Path $folder "$(Get-Date -Format 'yyyy-MM-dd-HHmmss').dump"
    New-Item -ItemType Directory -Force $folder | Out-Null
    docker compose --project-directory $root up --detach --wait
    if ($LASTEXITCODE -ne 0) { throw 'The database did not start.' }
    docker compose --project-directory $root exec -T db sh -c 'pg_dump --format custom --username $POSTGRES_USER --file /tmp/backup.dump $POSTGRES_DB'
    if ($LASTEXITCODE -ne 0) { throw 'The database could not be saved.' }
    docker compose --project-directory $root cp db:/tmp/backup.dump $file
    if ($LASTEXITCODE -ne 0) { throw 'The saved database could not be copied out.' }
    docker compose --project-directory $root exec -T db rm /tmp/backup.dump
    Write-Host "The database is saved in $file"
}

function Update-Pwnlabs {
    $version = (Get-Settings 'version.txt').VERSION
    if (-not $version) { throw 'This is a clone of the repository. Update it with git pull, then .\pwnlabs.cmd install' }
    if (-not $env:PWNLABS_SOURCE) {
        # The address of the last release ends with its tag.
        $last = curl.exe --fail --silent --location --head --output NUL --write-out '%{url_effective}' https://github.com/papura-octavian/pwnlabs/releases/latest
        if ($LASTEXITCODE -ne 0) { throw 'GitHub does not answer. Try again later.' }
        $last = $last -replace '.*/v'
        if ($last -eq $version) { Write-Host "You have the last version, $version."; return }
        Write-Host "Updating from $version to $last."
    }
    Backup-Database
    $options = @(if (-not (docker images --quiet pwnlabs/kali-desktop)) { '-WithoutKali' })
    $env:PWNLABS_HOME = $root
    powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$root\install.ps1" @options
    if ($LASTEXITCODE -ne 0) { exit 1 }
}

# Removes only what pwnlabs put there.
function Uninstall-Pwnlabs {
    if (-not (Get-Settings 'version.txt').VERSION) { throw 'This is a clone of the repository, so nothing was removed. Stop pwnlabs and delete the folder yourself.' }
    if (-not $Yes -and (Read-Host 'Remove pwnlabs and the labs that run now? [y/N]') -notmatch '^y') { Write-Host 'Nothing was removed.'; return }
    $alsoData = $DeleteData -or (-not $Yes -and (Read-Host 'Delete the accounts, the results and the rooms too? This cannot be undone. [y/N]') -match '^y')

    Stop-Pwnlabs | Out-Null
    $containers = @(docker ps --all --quiet --filter label=pwnlabs.managed=true)
    if ($containers) { docker rm --force --volumes $containers | Out-Null }
    $networks = @(docker network ls --quiet --filter label=pwnlabs.managed=true)
    if ($networks) { docker network rm $networks | Out-Null }
    docker compose --project-directory $root down $(if ($alsoData) { '--volumes' })
    foreach ($group in @('pwnlabs/*') + $(if ($alsoData) { 'pwnlabs-store/*', 'pwnlabs-teacher/*' })) {
        $images = @(docker images --filter "reference=$group" --format '{{.Repository}}:{{.Tag}}')
        if ($images) { docker rmi $images | Out-Null }
    }

    Unregister-App $root
    Set-Location $HOME
    $files = 'app', 'app.new', 'bin', 'scripts', 'docker-compose.yml', 'install.ps1', 'pwnlabs.cmd', 'pwnlabs.ps1', 'version.txt'
    if ($alsoData) { $files += 'data', '.env' }
    foreach ($file in $files) { Remove-Item (Join-Path $root $file) -Recurse -Force -ErrorAction SilentlyContinue }
    if (-not (Get-ChildItem $root -Force)) { Remove-Item $root -ErrorAction SilentlyContinue }

    Write-Host 'pwnlabs is removed. Docker Desktop and the postgres image stay.' -ForegroundColor Green
    if (-not $alsoData) { Write-Host "The accounts, the results and the rooms are kept in Docker, and the password of the database in $root\.env. Installing again brings them back." }
}

if ($Command -eq 'stop') {
    Write-Host $(if (Stop-Pwnlabs) { 'pwnlabs is stopped. The database keeps running in Docker.' } else { 'pwnlabs was not running.' })
    return
}
if ($Command -eq 'status') {
    Write-Host $(if (Get-Running) { "pwnlabs runs at  $(Get-Link)`nIts log: $log" } else { 'pwnlabs does not run.' })
    return
}
if ($Command -eq 'link') {
    if (-not (Get-Running)) { throw 'pwnlabs does not run. Start it: pwnlabs start' }
    # Only the address, so it can also be copied: pwnlabs link | clip
    Get-Link
    return
}

if ($Command -ne 'open') { Assert-Docker }
# A wrong address is said now, not after everything is downloaded.
if ($Address -and $Address -ne 'auto') { Get-Place $Address | Out-Null }

switch ($Command) {
    'install' { Install-Pwnlabs }
    'start' { Start-Pwnlabs }
    'open' { Open-Pwnlabs }
    'backup' { Backup-Database }
    'update' { Update-Pwnlabs }
    'uninstall' { Uninstall-Pwnlabs }
}
