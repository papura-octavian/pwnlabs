<#
  Installs pwnlabs on this PC, or updates the one that is there. In PowerShell:

      irm https://raw.githubusercontent.com/papura-octavian/pwnlabs/main/install.ps1 | iex

  With the options of pwnlabs.ps1:

      & ([scriptblock]::Create((irm https://raw.githubusercontent.com/papura-octavian/pwnlabs/main/install.ps1))) -WithoutKali

  $env:PWNLABS_HOME is the folder it goes in (pwnlabs, in the folder of the user), $env:PWNLABS_SOURCE the archive it comes from.
#>

# In a block of its own, because iex runs this in the window of the user and would leave its variables there.
& {
    param([string[]]$Options)

    $ErrorActionPreference = 'Stop'
    $folder = if ($env:PWNLABS_HOME) { $env:PWNLABS_HOME } else { Join-Path $HOME 'pwnlabs' }
    $folder = $folder.TrimEnd('\', '/')
    $source = if ($env:PWNLABS_SOURCE) { $env:PWNLABS_SOURCE } else { 'https://github.com/papura-octavian/pwnlabs/releases/latest/download/pwnlabs-windows-x64.tar.gz' }

    # What the containers of Docker run on, linux or windows. Nothing when Docker does not answer.
    function Get-DockerKind {
        $ErrorActionPreference = 'SilentlyContinue'
        docker version --format '{{.Server.Os}}' 2>$null
    }

    if ($env:PROCESSOR_ARCHITECTURE -eq 'ARM64') { throw 'There is no ready version for ARM computers yet. Build it from a clone: https://github.com/papura-octavian/pwnlabs/blob/main/server/README.md' }
    if (Test-Path (Join-Path $folder '.git')) { throw "$folder is a clone of the repository. Update it with git pull, then .\pwnlabs.cmd install" }
    # .env and data are what uninstalling keeps, when the accounts and the results stay.
    if ((Test-Path $folder) -and -not (Test-Path (Join-Path $folder 'pwnlabs.ps1')) -and (Get-ChildItem $folder -Force | Where-Object Name -notin '.env', 'data')) {
        throw "$folder has other files in it. Choose another folder with `$env:PWNLABS_HOME."
    }

    if (-not (Get-Command docker -ErrorAction SilentlyContinue)) {
        # A window opened before Docker was installed does not know where it is.
        $env:Path += ';' + (Join-Path $env:ProgramFiles 'Docker\Docker\resources\bin')
    }
    if (-not (Get-Command docker -ErrorAction SilentlyContinue)) {
        Write-Host 'pwnlabs needs Docker Desktop, which is not installed.'
        $canInstall = Get-Command winget -ErrorAction SilentlyContinue
        if (-not $canInstall -or (Read-Host 'Install it now? [y/N]') -notmatch '^y') {
            throw 'Install Docker Desktop from https://docs.docker.com/desktop/ , start it, and run the same line again.'
        }
        winget install --exact --id Docker.DockerDesktop
        if ($LASTEXITCODE -ne 0) { throw 'Docker Desktop was not installed. The lines above say why.' }
        Write-Host "`nDocker Desktop is installed. Restart the PC if it asks, open Docker Desktop once, and run the same line again." -ForegroundColor Green
        return
    }

    $kind = Get-DockerKind
    $desktop = Join-Path $env:ProgramFiles 'Docker\Docker\Docker Desktop.exe'
    if (-not $kind -and (Test-Path $desktop)) {
        Write-Host 'Starting Docker Desktop. If it opens a window with questions, answer them.'
        Start-Process $desktop
        $end = (Get-Date).AddMinutes(3)
        while (-not $kind -and (Get-Date) -lt $end) { Start-Sleep -Seconds 3; $kind = Get-DockerKind }
    }
    if (-not $kind) { throw 'Docker does not answer. Open Docker Desktop, wait until it runs, and run the same line again.' }
    if ($kind -ne 'linux') { throw 'Docker Desktop runs Windows containers. Choose "Switch to Linux containers" in its menu and run the same line again.' }

    Write-Host "Downloading pwnlabs to $folder"
    $new = "$folder.new"
    $archive = "$folder.tar.gz"
    if (Test-Path $new) { Remove-Item $new -Recurse -Force }
    New-Item -ItemType Directory -Force $new, $folder | Out-Null
    try {
        curl.exe --fail --silent --show-error --location --output $archive $source
        if ($LASTEXITCODE -ne 0) { throw "pwnlabs could not be downloaded from $source" }
        # The one of Windows; the tar of Git takes C: for the name of another computer.
        & "$env:SystemRoot\System32\tar.exe" -xzf $archive --strip-components=1 -C $new
        if ($LASTEXITCODE -ne 0) { throw 'The downloaded archive could not be opened.' }

        # Only what comes in the archive is replaced: .env and data stay, and pwnlabs.ps1 changes the program itself.
        foreach ($item in Get-ChildItem $new -Force) {
            $old = Join-Path $folder $item.Name
            if (Test-Path $old) { Remove-Item $old -Recurse -Force }
            Move-Item $item.FullName $old
        }
    }
    finally {
        Remove-Item $archive, $new -Recurse -Force -ErrorAction SilentlyContinue
    }

    # Started as a program of its own, because Windows does not run script files in a window like this one.
    powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $folder 'pwnlabs.ps1') install @Options
    if ($LASTEXITCODE -ne 0) { throw 'pwnlabs was not installed. The lines above say why.' }

    # New windows find the command by themselves; this one was opened before it existed.
    $bin = Join-Path $folder 'bin'
    if ($env:Path -split ';' -notcontains $bin) { $env:Path += ";$bin" }
    Write-Host 'To start it after the PC was restarted, open pwnlabs from the Start menu, or write: pwnlabs start'
} $args
