#!/usr/bin/env bash
# Installs pwnlabs on a Linux server, or updates the one that is there:
#
#   curl -fsSL https://raw.githubusercontent.com/papura-octavian/pwnlabs/main/install.sh | bash
#
# The options of pwnlabs.sh go after "bash -s --":
#
#   curl -fsSL https://raw.githubusercontent.com/papura-octavian/pwnlabs/main/install.sh | bash -s -- --without-kali
#
# PWNLABS_HOME is the folder it goes in (~/pwnlabs), PWNLABS_SOURCE the archive it comes from.
set -euo pipefail

fail() { echo "$*" >&2; exit 1; }

# The script itself comes through the standard input, so the answer is read from the terminal.
agrees() {
    local answer
    { : < /dev/tty; } 2> /dev/null || return 1
    read -r -p "$1 [y/N] " answer < /dev/tty
    [[ "$answer" =~ ^[Yy] ]]
}

as_root() { if ((EUID == 0)); then "$@"; else sudo "$@"; fi; }

# In a function, so nothing runs when the download of this script stops halfway.
main() {
    local folder="${PWNLABS_HOME:-$HOME/pwnlabs}" new item tool new_group=false
    local source="${PWNLABS_SOURCE:-https://github.com/papura-octavian/pwnlabs/releases/latest/download/pwnlabs-linux-x64.tar.gz}"

    folder="${folder%/}"

    [[ "$(uname -s)" == Linux ]] || fail "This line is for Linux. The one for Windows is on https://github.com/papura-octavian/pwnlabs"
    [[ "$(uname -m)" == x86_64 ]] || fail "There is no ready version for this processor yet. Build it from a clone: https://github.com/papura-octavian/pwnlabs/blob/main/server/README.md"
    for tool in curl tar openssl; do command -v "$tool" > /dev/null || fail "$tool is not installed. Install it and run the same line again."; done
    [[ ! -e "$folder/.git" ]] || fail "$folder is a clone of the repository. Update it with: git pull && ./pwnlabs.sh install"
    # .env and data are what uninstalling keeps, when the accounts and the results stay.
    [[ ! -d "$folder" || -f "$folder/pwnlabs.sh" || -z "$(ls -A --ignore=.env --ignore=data "$folder")" ]] || fail "$folder has other files in it. Choose another folder with PWNLABS_HOME."

    if ! command -v docker > /dev/null; then
        echo "pwnlabs needs Docker, which is not installed."
        agrees "Install it now, with the script of Docker (https://get.docker.com)?" || fail "Install Docker and run the same line again: https://docs.docker.com/engine/install/"
        curl -fsSL https://get.docker.com | as_root sh
        if ((EUID != 0)); then as_root usermod --append --groups docker "$(id -un)"; new_group=true; fi
    fi

    echo "Downloading pwnlabs to $folder"
    new="$folder.new"
    rm -rf "$new"
    mkdir -p "$new" "$folder"
    curl -fsSL "$source" | tar -xz --strip-components=1 -C "$new" || { rm -rf "$new"; fail "pwnlabs could not be downloaded from $source"; }

    # Only what comes in the archive is replaced: .env and data/ stay, and pwnlabs.sh changes the program itself.
    for item in $(ls -A "$new"); do
        rm -rf "${folder:?}/$item"
        mv "$new/$item" "$folder/$item"
    done
    rmdir "$new"
    chmod +x "$folder/pwnlabs.sh"

    # This login does not know yet that it may use Docker.
    if $new_group; then sg docker -c "$(printf '%q ' "$folder/pwnlabs.sh" install "$@")"; else "$folder/pwnlabs.sh" install "$@"; fi < /dev/null

    echo "To start it after the server was restarted: pwnlabs start"
}

main "$@"
