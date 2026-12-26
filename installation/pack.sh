#!/usr/bin/env bash
# Packs pwnlabs as people download it: the built program and the scripts that run it, without the source code.
#
#   ./installation/pack.sh 0.1.0 ghcr.io/papura-octavian/pwnlabs out
#
# The second value is where the images of this version are. Needs only Docker. The release workflow runs it.
set -euo pipefail

version="${1:?which version}" images="${2:?where the images are}" out="${3:?which folder to write in}"
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
mkdir -p "$out"
out="$(cd "$out" && pwd)"

# Each image with the mark git gives to its folder, so a version that does not change it does not download it again.
# The Kali desktop is asked for separately, because of its size.
mark() { git -C "$root" rev-parse --short=12 "HEAD:rooms/$1"; }
base=()
for folder in "$root"/rooms/*/Dockerfile; do
    folder="$(basename "$(dirname "$folder")")"
    mark="$(mark "$folder")"
    if [[ "$folder" == kali-desktop ]]; then kali="$folder:$mark"; else base+=("$folder:$mark"); fi
done

pack() { # name, runtime of .NET, the files of that system
    local name="$1" runtime="$2" folder="$out/$1/pwnlabs"
    shift 2
    rm -rf "${out:?}/$name"
    mkdir -p "$folder/scripts"
    # pwnlabs.ps1 and pwnlabs.sh put it in place of app/, once the images are there and the old program is stopped.
    docker build --quiet --file "$root/installation/Dockerfile" --build-arg "RUNTIME=$runtime" --output "type=local,dest=$folder/app.new" "$root"
    (cd "$root" && cp --parents docker-compose.yml "$@" "$folder/")
    rmdir "$folder/scripts" 2> /dev/null || true
    printf 'VERSION=%s\nIMAGES=%s\nBASE_IMAGES=%s\nKALI_IMAGE=%s\n' "$version" "$images" "${base[*]}" "$kali" > "$folder/version.txt"
    tar -czf "$out/pwnlabs-$name.tar.gz" -C "$out/$name" pwnlabs
    rm -rf "${out:?}/$name"
    echo "$out/pwnlabs-$name.tar.gz"
}

pack windows-x64 win-x64 install.ps1 pwnlabs.cmd pwnlabs.ps1 scripts/network.ps1 scripts/windows-app.ps1
pack linux-x64 linux-x64 install.sh pwnlabs.sh
