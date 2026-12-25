# Builds the images that pwnlabs and its rooms stand on, as pwnlabs/<folder>:latest.
# Run it after cloning the repo or changing one of them:  .\rooms\build-all.ps1
# Only some of them:  .\rooms\build-all.ps1 -Only room-base    or    -Except kali-desktop
# The rooms themselves are at https://github.com/papura-octavian/pwnlabs-rooms; teachers install them from the Store page.
param([string[]]$Only, [string[]]$Except)

$images = Get-ChildItem $PSScriptRoot -Directory | Sort-Object Name
foreach ($image in $images) {
    if (-not (Test-Path (Join-Path $image.FullName 'Dockerfile'))) { continue }
    if (($Only -and $image.Name -notin $Only) -or $image.Name -in $Except) { continue }

    Write-Host "Building pwnlabs/$($image.Name):latest"
    docker build --quiet --tag "pwnlabs/$($image.Name):latest" $image.FullName
    if ($LASTEXITCODE -ne 0) { throw "Building $($image.Name) failed." }
}
