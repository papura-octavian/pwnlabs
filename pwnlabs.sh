#!/usr/bin/env bash
# Installs and runs pwnlabs on a Linux server. It needs only Docker (with Compose), curl and openssl.
#
#   ./pwnlabs.sh install     a downloaded version (it has a version.txt): downloads the images of that version
#                            a clone of the repository: builds everything, and updates it after a git pull
#   ./pwnlabs.sh start       after the server was restarted
#   ./pwnlabs.sh stop
#   ./pwnlabs.sh status
#
# Who can open it (for install and start):
#   (nothing)                the devices of the local network
#   --only-this-computer     nobody else
#   --address 192.168.1.50   when the server has several networks
#   --without-kali           skips the Kali desktop, the largest part (about 9 GB)
#
# The rooms are vulnerable on purpose: use it only in a network you trust, never on a public address.
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
app="$root/app" data="$root/data"
program="$app/Pwnlabs.Api" log="$data/pwnlabs.log"
lab_ports=20000-20999
command="${1:-}" address="" only_here=false kali=true

fail() { echo "$*" >&2; exit 1; }
usage() { sed -n '2,17s/^# \{0,1\}//p' "${BASH_SOURCE[0]}"; exit 1; }

[[ "$command" =~ ^(install|start|stop|status)$ ]] || usage
shift
while (($#)); do
    case "$1" in
        --address) address="${2:?--address needs an address}"; shift ;;
        --only-this-computer) only_here=true ;;
        --without-kali) kali=false ;;
        *) usage ;;
    esac
    shift
done

# One value of .env, or of another such file, without the quotes around it.
setting() {
    local file="$root/${2:-.env}"
    [[ -f "$file" ]] || return 0
    sed -n "s/^[[:space:]]*$1[[:space:]]*=[[:space:]]*//p" "$file" | tail -n 1 | tr -d '\r' | sed -E "s/[[:space:]]+$//; s/^(['\"])(.*)\1$/\2/"
}

# Writes what is missing in .env and leaves the rest as it is.
prepare_settings() {
    local project="${COMPOSE_PROJECT_NAME:-$(basename "$root" | tr '[:upper:]' '[:lower:]')}"
    if [[ -z "$(setting POSTGRES_PASSWORD)" && -n "$(docker volume ls --quiet --filter "name=^${project}_pgdata$")" ]]; then
        fail "The database of an earlier installation is still here (Docker volume ${project}_pgdata), but its password is not in .env. Put the old .env back."
    fi

    touch "$root/.env"
    chmod 600 "$root/.env"
    [[ -z "$(tail -c 1 "$root/.env")" ]] || echo >> "$root/.env"
    [[ -n "$(setting POSTGRES_DB)" ]] || echo "POSTGRES_DB=pwnlabs" >> "$root/.env"
    [[ -n "$(setting POSTGRES_USER)" ]] || echo "POSTGRES_USER=pwnlabs" >> "$root/.env"
    [[ -n "$(setting POSTGRES_PASSWORD)" ]] || echo "POSTGRES_PASSWORD=$(openssl rand -hex 24)" >> "$root/.env"
    [[ -n "$(setting PWNLABS_JWT_KEY)" ]] || echo "PWNLABS_JWT_KEY=$(openssl rand -hex 64)" >> "$root/.env"
}

# The number of the program this script started, if it still runs.
running() {
    local pid
    for pid in $(pgrep -x Pwnlabs.Api || true); do
        [[ "$(readlink "/proc/$pid/exe" || true)" == "$program" ]] && { echo "$pid"; return; }
    done
    return 0
}

stop_pwnlabs() {
    local pid; pid="$(running)"
    [[ -n "$pid" ]] || return 1
    kill "$pid"
    for _ in {1..40}; do kill -0 "$pid" 2>/dev/null || return 0; sleep 0.5; done
    kill -9 "$pid"
}

build_images() { # which folders of rooms/
    local name
    for name in "$@"; do
        echo "Building pwnlabs/$name:latest"
        docker build --quiet --tag "pwnlabs/$name:latest" "$root/rooms/$name" > /dev/null || return 1
    done
}

# The images of a downloaded version, under the names that pwnlabs and the Dockerfiles of the rooms use.
download_images() {
    local name remote
    for name in "$@"; do
        remote="$(setting IMAGES version.txt):$(setting VERSION version.txt)-$name"
        echo "Downloading $name"
        docker pull "$remote" && docker tag "$remote" "pwnlabs/$name:latest" || return 1
        docker rmi "$remote" > /dev/null
    done
}

start_pwnlabs() {
    [[ -x "$program" ]] || fail "pwnlabs is not installed yet. Run: ./pwnlabs.sh install"
    local port database_port urls url pid password
    port="$(setting PWNLABS_PORT)"; port="${port:-8443}"
    database_port="$(setting DB_PORT)"; database_port="${database_port:-5433}"
    mkdir -p "$data"; chmod 700 "$data"

    urls="https://localhost:$port" url="https://localhost:$port"
    if ! $only_here; then
        # The address of the network card that leads to the router.
        [[ -n "$address" ]] || address="$(ip -4 route get 1.1.1.1 2>/dev/null | sed -n 's/.* src \([0-9.]*\).*/\1/p' | head -n 1 || true)"
        if [[ -n "$address" ]]; then
            urls+=";https://$address:$port" url="https://$address:$port"
            export Labs__BindAddress="$address" Labs__PublicHost="$address" Labs__HostPortRange="$lab_ports"
        else
            echo "This server is not connected to a network, so pwnlabs opens only here."
        fi
    fi

    if stop_pwnlabs; then echo "Stopped the pwnlabs that was running."; fi
    docker compose --project-directory "$root" up --detach --wait || fail "The database did not start. The lines above say why."

    # The secrets go only to the program.
    password="$(setting POSTGRES_PASSWORD)"
    (
        cd "$app"
        # shellcheck disable=SC2089,SC2090 # the quotes are for the database driver, not for the shell
        ConnectionStrings__DefaultConnection="Host=127.0.0.1;Port=$database_port;Database=$(setting POSTGRES_DB);Username=$(setting POSTGRES_USER);Password=\"${password//\"/\"\"}\""
        Jwt__Key="$(setting PWNLABS_JWT_KEY)"
        # shellcheck disable=SC2090
        export ConnectionStrings__DefaultConnection Jwt__Key ASPNETCORE_ENVIRONMENT=Production ASPNETCORE_URLS="$urls" Server__PublicUrl="$url"
        umask 077
        nohup "$program" > "$log" 2>&1 < /dev/null &
        echo $! > "$data/started"
    )
    pid="$(cat "$data/started")"; rm "$data/started"

    for _ in {1..180}; do
        [[ "$(curl --silent --insecure --max-time 3 "https://localhost:$port/health" || true)" != Healthy ]] || break
        kill -0 "$pid" 2>/dev/null || { tail -n 25 "$log"; fail "pwnlabs did not start. The whole log is in $log"; }
        sleep 0.5
    done
    [[ "$(curl --silent --insecure --max-time 3 "https://localhost:$port/health" || true)" == Healthy ]] || { tail -n 25 "$log"; fail "pwnlabs does not answer. The whole log is in $log"; }

    echo; echo "pwnlabs runs at  $url"
    echo "The browser warns about the certificate the first time. Accept it."
    [[ "$url" == *localhost* ]] || echo "If the server has a firewall, let the local network in on the ports $port and $lab_ports."
    local link; link="$(grep -oE 'https://[^ ]+/invite/[^ ]+' "$log" | head -n 1 || true)"
    [[ -z "$link" ]] || printf '\nOpen this link to create the first account, the owner of the server:\n\n    %s\n\n' "$link"
}

build_program() {
    local kind=linux-x64
    case "$(uname -m)" in aarch64 | arm64) kind=linux-arm64 ;; esac
    echo "Building pwnlabs. The first time takes a few minutes."
    rm -rf "$app.new"
    docker build --quiet --file "$root/installation/Dockerfile" --build-arg "RUNTIME=$kind" --output "type=local,dest=$app.new" "$root"
}

install_pwnlabs() {
    local folder images=() get_images=download_images
    prepare_settings
    if [[ -n "$(setting VERSION version.txt)" ]]; then
        read -r -a images <<< "$(setting BASE_IMAGES version.txt)"
        download_images "${images[@]}" || fail "An image could not be downloaded. The lines above say why."
    else
        get_images=build_images
        build_program
        for folder in "$root"/rooms/*/Dockerfile; do
            folder="$(basename "$(dirname "$folder")")"
            [[ "$folder" == kali-desktop ]] || images+=("$folder")
        done
        build_images "${images[@]}" || fail "An image could not be built. The lines above say why."
    fi

    # The old program runs until the new one is ready. A second install of the same version has no new one.
    if [[ -d "$app.new" ]]; then
        stop_pwnlabs || true
        rm -rf "$app"
        mv "$app.new" "$app"
        chmod +x "$program"
    fi
    start_pwnlabs

    $kali || return 0
    echo "You can use pwnlabs now. The last part is the Kali desktop, the largest one: a few GB."
    if "$get_images" kali-desktop; then
        echo "Everything is installed."
    else
        echo "pwnlabs is installed and runs, but without the Kali desktop: the lines above say why. To try again: $root/pwnlabs.sh install" >&2
    fi
}

case "$command" in
    stop) if stop_pwnlabs; then echo "pwnlabs is stopped. The database keeps running in Docker."; else echo "pwnlabs was not running."; fi; exit ;;
    status) if [[ -n "$(running)" ]]; then echo "pwnlabs runs. Its log: $log"; else echo "pwnlabs does not run."; fi; exit ;;
esac

for tool in docker curl openssl; do command -v "$tool" > /dev/null || fail "$tool is not installed."; done
docker compose version > /dev/null 2>&1 || fail "Docker Compose is not installed: https://docs.docker.com/compose/install/"
docker info > /dev/null 2>&1 || fail "Docker does not answer. Start it, and make sure this user may use it: https://docs.docker.com/engine/install/linux-postinstall/"
# Older ones cannot close the network of a lab completely.
docker_version="$(docker version --format '{{.Server.Version}}')"
((${docker_version%%.*} >= 28)) || fail "Docker $docker_version is too old. pwnlabs needs 28 or newer: https://docs.docker.com/engine/install/"

if [[ "$command" == install ]]; then install_pwnlabs; else start_pwnlabs; fi
