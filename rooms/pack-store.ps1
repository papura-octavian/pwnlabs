# Packs rooms for the room store: one zip and one picture for each room, and index.json, the list pwnlabs reads.
#   .\rooms\pack-store.ps1                      all rooms, into room-store/
#   .\rooms\pack-store.ps1 -Rooms cold-trail    only some
# Point RoomStore:Index at the index.json, or put the folder on a web server and use its https address.
# A teacher who installed a room is offered the new one when "version" in its room.json goes up (1 when it is left out).
param([string[]]$Rooms, [string]$Output = (Join-Path (Split-Path $PSScriptRoot -Parent) 'room-store'))

$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force $Output | Out-Null

# Large machines that several rooms can use. They come with pwnlabs, so no package brings them.
$withPwnlabs = 'code-runner', 'page-reader'

$work = Join-Path ([IO.Path]::GetTempPath()) "pwnlabs-pack-$([Guid]::NewGuid().ToString('N'))"
try {
    $index = foreach ($folder in Get-ChildItem $PSScriptRoot -Directory) {
        $manifestFile = Join-Path $folder.FullName 'room.json'
        if (-not (Test-Path $manifestFile) -or ($Rooms -and $folder.Name -notin $Rooms)) { continue }

        $manifest = Get-Content $manifestFile -Raw -Encoding UTF8 | ConvertFrom-Json
        $slug = $manifest.slug
        $companions = @($manifest.companions | Where-Object { $_ })

        $package = Join-Path $work $slug
        New-Item -ItemType Directory -Force $package | Out-Null
        Get-ChildItem $folder.FullName -Exclude 'cover.webp', '__pycache__' | Copy-Item -Destination $package -Recurse

        # The other machines of the room go along, each in a folder named after its image.
        foreach ($name in $companions | ForEach-Object { $_.image -replace '^pwnlabs/', '' -replace ':.*$', '' } | Select-Object -Unique) {
            if ($name -in $withPwnlabs) { continue }
            New-Item -ItemType Directory -Force (Join-Path $package 'companions') | Out-Null
            Copy-Item (Join-Path $PSScriptRoot $name) (Join-Path $package "companions/$name") -Recurse
        }

        $zip = Join-Path $Output "$slug.zip"
        Compress-Archive -Path (Join-Path $package '*') -DestinationPath $zip -Force

        $cover = Join-Path $folder.FullName 'cover.webp'
        $image = if (Test-Path $cover) { Copy-Item $cover (Join-Path $Output "$slug.webp"); "$slug.webp" }

        [ordered]@{
            slug = $slug; title = $manifest.title; description = $manifest.description
            author = $(if ($manifest.author) { $manifest.author } else { 'pwnlabs' })
            category = $manifest.category; difficulty = $manifest.difficulty; points = $manifest.points
            version = $(if ($manifest.version) { $manifest.version } else { 1 })
            topic = $manifest.topic; needsKali = [bool]$manifest.needsKali; usesAi = [bool]$manifest.usesAi
            players = $(if ($manifest.players) { $manifest.players } else { 1 }); memoryMb = $manifest.usualMemoryMb
            flags = @($manifest.flags | ForEach-Object { [ordered]@{ title = $_.title; hint = $_.hint } })
            machines = @($companions | ForEach-Object { [ordered]@{ name = $_.name; behind = $_.behind; memoryMb = $_.memoryMb } })
            file = "$slug.zip"; sha256 = (Get-FileHash $zip -Algorithm SHA256).Hash; image = $image
        }
        Write-Host "Packed $slug"
    }
}
finally {
    if (Test-Path $work) { Remove-Item $work -Recurse -Force }
}

# Without a byte order mark, which JSON does not allow.
[IO.File]::WriteAllText((Join-Path $Output 'index.json'), (ConvertTo-Json @($index) -Depth 5))
