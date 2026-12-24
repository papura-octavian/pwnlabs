# Packs rooms for the room store: one zip for each room and index.json, the list pwnlabs reads.
#   .\rooms\pack-store.ps1                      all rooms, into room-store/
#   .\rooms\pack-store.ps1 -Rooms cold-trail    only some
# Point RoomStore:Index at the index.json, or put the folder on a web server and use its https address.
param([string[]]$Rooms, [string]$Output = (Join-Path (Split-Path $PSScriptRoot -Parent) 'room-store'))

$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force $Output | Out-Null

$index = foreach ($folder in Get-ChildItem $PSScriptRoot -Directory) {
    $manifestFile = Join-Path $folder.FullName 'room.json'
    if (-not (Test-Path $manifestFile) -or ($Rooms -and $folder.Name -notin $Rooms)) { continue }

    $manifest = Get-Content $manifestFile -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($manifest.players -gt 1) { continue }  # duels come with the server
    $zip = Join-Path $Output "$($manifest.slug).zip"
    Compress-Archive -Path (Join-Path $folder.FullName '*') -DestinationPath $zip -Force

    [ordered]@{
        slug = $manifest.slug; title = $manifest.title; description = $manifest.description
        category = $manifest.category; difficulty = $manifest.difficulty; points = $manifest.points
        topic = $manifest.topic; needsKali = [bool]$manifest.needsKali; usesAi = [bool]$manifest.usesAi
        file = "$($manifest.slug).zip"; sha256 = (Get-FileHash $zip -Algorithm SHA256).Hash
    }
    Write-Host "Packed $($manifest.slug)"
}

# Without a byte order mark, which JSON does not allow.
[IO.File]::WriteAllText((Join-Path $Output 'index.json'), (ConvertTo-Json @($index) -Depth 4))
