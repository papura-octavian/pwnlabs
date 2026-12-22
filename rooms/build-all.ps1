# Builds the image of every folder in rooms/ that has a Dockerfile, as pwnlabs/<folder>:latest.
# Run it after cloning the repo or changing a room:  .\rooms\build-all.ps1
# room-base comes first, because other rooms are built on top of it.
$rooms = Get-ChildItem $PSScriptRoot -Directory | Sort-Object { $_.Name -ne 'room-base' }, Name
foreach ($room in $rooms) {
    if (-not (Test-Path (Join-Path $room.FullName 'Dockerfile'))) { continue }

    Write-Host "Building pwnlabs/$($room.Name):latest"
    docker build --quiet --tag "pwnlabs/$($room.Name):latest" $room.FullName
    if ($LASTEXITCODE -ne 0) { throw "Building $($room.Name) failed." }
}
