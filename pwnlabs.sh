#!/usr/bin/env bash
# Installs and runs pwnlabs on a Linux server. It needs only Docker (with Compose), curl and openssl.
#
#   ./pwnlabs.sh install     a downloaded version (it has a version.txt): downloads the images of that version
#                            a clone of the repository: builds everything, and updates it after a git pull
#   ./pwnlabs.sh help        all commands and options
#
# The rooms are vulnerable on purpose, so pwnlabs does not open on a public address.
set -euo pipefail

# The short command is a link to this file.
root="$(cd "$(dirname "$(readlink -f "${BASH_SOURCE[0]}")")" && pwd)"
app="$root/app" data="$root/data"
program="$app/Pwnlabs.Api" log="$data/pwnlabs.log"
link_file="$data/link" # where the program that runs now was opened
lab_ports=20000-20999
command="${1:-}" what="" address="" kali=true sure=false delete_data=false

fail() { echo "$*" >&2; exit 1; }

# One value of .env, or of another such file, without the quotes around it.
setting() {
    local file="$root/${2:-.env}"
    [[ -f "$file" ]] || return 0
    sed -n "s/^[[:space:]]*$1[[:space:]]*=[[:space:]]*//p" "$file" | tail -n 1 | tr -d '\r' | sed -E "s/[[:space:]]+$//; s/^(['\"])(.*)\1$/\2/"
}

# The same help is in pwnlabs.ps1, with the options of Windows.
show_help() {
    local version name=pwnlabs
    version="$(setting VERSION version.txt)"
    # In a clone there is no short command.
    [[ -n "$version" ]] || { version="(from the source code)"; name=./pwnlabs.sh; }
    cat << HELP
pwnlabs $version
Labs for cybersecurity classes, on your own computer.

Usage:  $name <command> [options]

Every day
  start       starts it, for example after the computer was restarted
  stop        stops it; the accounts and the results stay
  status      says if it runs, and at which address
  link        writes only the address, the one you give to your students
  log         shows the last lines of the log, when something does not work; log 500 shows more

Looking after it
  update      saves the database and installs the last version
  backup      saves the accounts and the results in a file
  restore     puts a saved file back; it shows the list, or takes the name of the file
  password    makes a new password for the owner; with an email, for that teacher
  install     installs it, or adds the Kali desktop later
  uninstall   removes it, and asks if the accounts and the results go too
  help        shows this text

Who can open it (start, install). It remembers the choice for the next start.
  --address auto         the devices of your local network; the first start does this
  --address 10.8.0.1     only one network of this computer, for example a VPN
  --only-this-computer   nobody else

Other options
  --without-kali         install: skips the Kali desktop, the largest part (about 15 GB)
  --yes                  uninstall: does not ask, and keeps the accounts and the results
                         restore: does not ask; it needs the name of the file
  --delete-data          uninstall: deletes the accounts, the results and the rooms too

Examples
  $name start --only-this-computer
  $name password maria@school.example

More: https://github.com/papura-octavian/pwnlabs
HELP
}

for word in "$@"; do
    case "$word" in -h | --help) show_help; exit ;; esac
done
case "$command" in
    "" | help) show_help; exit ;;
    install | start | stop | status | link | log | update | backup | restore | password | uninstall) ;;
    *) fail "There is no command '$command'. To see them all: pwnlabs help" ;;
esac
shift
while (($#)); do
    case "$1" in
        --address) [[ -n "${2:-}" ]] || fail "--address needs an address, for example --address 10.8.0.1"; address="$2"; shift ;;
        --only-this-computer) address=localhost ;;
        --without-kali) kali=false ;;
        --yes) sure=true ;;
        --delete-data) delete_data=true ;;
        -*) fail "There is no option '$1'. To see them all: pwnlabs help" ;;
        *)
            [[ -z "$what" && "$command" =~ ^(log|restore|password)$ ]] || fail "'$command' does not take '$1'. To see how it is used: pwnlabs help"
            what="$1"
            ;;
    esac
    shift
done

# Changes one value of .env, or adds it.
save_setting() {
    sed -i "/^[[:space:]]*$1[[:space:]]*=/d" "$root/.env"
    echo "$1=$2" >> "$root/.env"
}

agrees() {
    local answer
    ! $sure || return 0
    { : < /dev/tty; } 2> /dev/null || fail "There is nobody to ask. Add --yes if you are sure."
    read -r -p "$1 [y/N] " answer < /dev/tty
    [[ "$answer" =~ ^[Yy] ]]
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

show_link() { cat "$link_file" 2>/dev/null || fail "Its address is not known. Start it again: pwnlabs start"; }

stop_pwnlabs() {
    local pid; pid="$(running)"
    [[ -n "$pid" ]] || return 1
    kill "$pid"
    for _ in {1..40}; do kill -0 "$pid" 2>/dev/null || return 0; sleep 0.5; done
    kill -9 "$pid"
}

# The networks of homes, schools and VPNs. 100.64.0.0/10 is the one of Tailscale.
is_private() { [[ "$1" =~ ^(10\.|192\.168\.|172\.(1[6-9]|2[0-9]|3[01])\.|100\.(6[4-9]|[7-9][0-9]|1[01][0-9]|12[0-7])\.) ]]; }

check_address() {
    is_private "$1" || fail "$1 is not an address of a private network. The rooms are vulnerable on purpose, so they must not be on the internet. Use a VPN."
    [[ -n "$(ip -4 -o address show to "$1")" ]] || fail "This server does not have the address $1. If it is the one of a VPN, start the VPN first. To go back to the local network: --address auto"
}

# Sets address to where pwnlabs opens, or to nothing when it opens only on this computer.
choose_address() {
    local choice="$address"
    address="${address:-$(setting PWNLABS_ADDRESS)}"
    case "$address" in
        localhost) address="" ;;
        "" | auto)
            # The address of the network card that leads to the router.
            address="$(ip -4 route get 1.1.1.1 2>/dev/null | sed -n 's/.* src \([0-9.]*\).*/\1/p' | head -n 1 || true)"
            if [[ -z "$address" ]]; then
                echo "This server is not connected to a network, so pwnlabs opens only here."
            elif ! is_private "$address"; then
                echo "WARNING: $address is a public address, and the rooms are vulnerable on purpose, so pwnlabs opens only on this computer."
                echo "To let your students in, use a VPN and start again with the address of the server in it: pwnlabs start --address 10.8.0.1"
                address=""
            fi
            ;;
        *) check_address "$address" ;;
    esac
    [[ -z "$choice" ]] || save_setting PWNLABS_ADDRESS "$choice"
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
    local image name remote
    for image in "$@"; do
        # room-base:1a2b3c is a name and the mark of its content, which stays the same while nobody changes the image.
        name="${image%%:*}"
        remote="$(setting IMAGES version.txt):${image/:/-}"
        echo "Downloading $name"
        docker pull "$remote" && docker tag "$remote" "pwnlabs/$name:latest" || return 1
        docker rmi "$remote" > /dev/null
    done
}

check_installed() { [[ -x "$program" ]] || fail "pwnlabs is not installed yet. Run: ./pwnlabs.sh install"; }

# With quiet, when the answer of the command is what matters, and not the progress of Docker.
start_database() { docker compose --progress "${1:-auto}" --project-directory "$root" up --detach --wait || fail "The database did not start. The lines above say why."; }

# What the program needs to read the database. Call it in ( ), so the secrets go only to the program.
export_secrets() {
    local database_port password
    database_port="$(setting DB_PORT)"
    password="$(setting POSTGRES_PASSWORD)"
    # shellcheck disable=SC2089,SC2090 # the quotes are for the database driver, not for the shell
    ConnectionStrings__DefaultConnection="Host=127.0.0.1;Port=${database_port:-5433};Database=$(setting POSTGRES_DB);Username=$(setting POSTGRES_USER);Password=\"${password//\"/\"\"}\""
    Jwt__Key="$(setting PWNLABS_JWT_KEY)"
    # shellcheck disable=SC2090
    export ConnectionStrings__DefaultConnection Jwt__Key ASPNETCORE_ENVIRONMENT=Production
}

start_pwnlabs() {
    check_installed
    local port urls url pid
    port="$(setting PWNLABS_PORT)"; port="${port:-8443}"
    mkdir -p "$data"; chmod 700 "$data"

    urls="https://localhost:$port" url="https://localhost:$port"
    choose_address
    if [[ -n "$address" ]]; then
        urls+=";https://$address:$port" url="https://$address:$port"
        export Labs__BindAddress="$address" Labs__PublicHost="$address" Labs__HostPortRange="$lab_ports"
    fi

    if stop_pwnlabs; then echo "Stopped the pwnlabs that was running."; fi
    start_database

    (
        cd "$app"
        export_secrets
        export ASPNETCORE_URLS="$urls" Server__PublicUrl="$url"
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

    echo "$url" > "$link_file"
    echo; echo "pwnlabs runs at  $url"
    echo "The browser warns about the certificate the first time. Accept it."
    [[ "$url" == *localhost* ]] || echo "If the server has a firewall, let that network in on the ports $port and $lab_ports (TCP)."
    local link; link="$(grep -oE 'https://[^ ]+/invite/[^ ]+' "$log" | head -n 1 || true)"
    [[ -z "$link" ]] || printf '\nOpen this link to create the first account, the owner of the server:\n\n    %s\n\n' "$link"
}

# Makes "pwnlabs" a command that works in any folder.
command_folder() { if ((EUID == 0)); then echo /usr/local/bin; else echo "$HOME/.local/bin"; fi; }
add_command() {
    local folder; folder="$(command_folder)"
    if [[ -e "$folder/pwnlabs" && ! -L "$folder/pwnlabs" ]]; then echo "$folder/pwnlabs is another program, so the short command was not added."; return; fi
    mkdir -p "$folder"
    ln -sfn "$root/pwnlabs.sh" "$folder/pwnlabs"
    [[ ":$PATH:" == *":$folder:"* ]] || echo "The short command pwnlabs works after you sign out and in again. Until then: $root/pwnlabs.sh"
}

# Saves the accounts and the results. The dump is made inside the container and copied out.
backup_database() {
    local file; file="$data/backups/$(date +%Y-%m-%d-%H%M%S).dump"
    mkdir -p "$data/backups"; chmod 700 "$data" "$data/backups"
    docker compose --project-directory "$root" up --detach --wait > /dev/null 2>&1 || fail "The database did not start."
    # shellcheck disable=SC2016 # the variables are those of the container
    docker compose --project-directory "$root" exec -T db sh -c 'pg_dump --format custom --username "$POSTGRES_USER" --file /tmp/backup.dump "$POSTGRES_DB"' || fail "The database could not be saved."
    docker compose --project-directory "$root" cp db:/tmp/backup.dump "$file" > /dev/null 2>&1 || fail "The saved database could not be copied out."
    docker compose --project-directory "$root" exec -T db rm /tmp/backup.dump
    chmod 600 "$file"
    echo "The database is saved in $file"
}

# Commands inside the container of the database, from the text this gets.
in_database() { docker compose --project-directory "$root" exec -T db sh; }

# Sets file to the saved file somebody means: the one they name, or the one they choose from the list.
choose_backup() {
    local files=() answer number=0
    if [[ -n "$what" ]]; then
        for file in "$what" "$data/backups/$what"; do [[ ! -f "$file" ]] || return 0; done
        fail "There is no file $what, here or in $data/backups."
    fi
    # The names begin with the date.
    mapfile -t files < <(find "$data/backups" -maxdepth 1 -name '*.dump' 2> /dev/null | sort -r | head -n 10)
    ((${#files[@]})) || fail "Nothing is saved in $data/backups yet. To save the database: pwnlabs backup"
    ! $sure || fail "With --yes nobody chooses, so name the file: pwnlabs restore FILE.dump --yes"
    { : < /dev/tty; } 2> /dev/null || fail "There is nobody to ask. Name the file: pwnlabs restore FILE.dump --yes"
    echo "Saved in $data/backups, the newest first:"
    for file in "${files[@]}"; do printf '%4d  %s\n' "$((++number))" "$(basename "$file")"; done
    read -r -p "Which one? Its number, or Enter for none: " answer < /dev/tty
    file=""
    [[ -n "$answer" ]] || return 0
    [[ "$answer" =~ ^[1-9][0-9]?$ ]] && ((answer <= ${#files[@]})) || fail "There is no number $answer in the list. Nothing was changed."
    file="${files[answer - 1]}"
}

forget_restore() {
    in_database > /dev/null 2>&1 << 'DB' || true
rm -f /tmp/restore.dump
dropdb --if-exists --force --username "$POSTGRES_USER" pwnlabs_restore
dropdb --if-exists --force --username "$POSTGRES_USER" pwnlabs_before
DB
}

# The names of the migrations begin with their date, so the last one in the alphabet is the newest.
last_migration() {
    in_database 2> /dev/null << DB
psql --tuples-only --no-align --username "\$POSTGRES_USER" --command 'select max("MigrationId") from "__EFMigrationsHistory"' --dbname $1
DB
}

# Puts a saved database back. It is read into a new one first, so a bad file changes nothing.
restore_database() {
    local file="" name saved now
    check_installed
    choose_backup
    [[ -n "$file" ]] || { echo "Nothing was changed."; return; }
    name="$(basename "$file")"
    agrees "Put back $name? The accounts and results of now are saved first, then replaced, and pwnlabs restarts." || { echo "Nothing was changed."; return; }

    start_database quiet
    trap forget_restore EXIT
    docker compose --project-directory "$root" cp "$file" db:/tmp/restore.dump > /dev/null 2>&1 || fail "The file could not be given to the database. Nothing was changed."
    in_database << 'DB' || fail "$name is not a database saved by pwnlabs, or it is damaged. Nothing was changed."
export PGOPTIONS=--client-min-messages=warning
dropdb --if-exists --force --username "$POSTGRES_USER" pwnlabs_restore &&
dropdb --if-exists --force --username "$POSTGRES_USER" pwnlabs_before &&
createdb --username "$POSTGRES_USER" pwnlabs_restore &&
pg_restore --exit-on-error --no-owner --username "$POSTGRES_USER" --dbname pwnlabs_restore /tmp/restore.dump
DB
    saved="$(last_migration pwnlabs_restore || true)"
    [[ -n "$saved" ]] || fail "$name is not a database of pwnlabs. Nothing was changed."
    now="$(last_migration '"$POSTGRES_DB"')" || fail "The database of now could not be read. Nothing was changed."
    [[ "$(printf '%s\n' "$saved" "$now" | LC_ALL=C sort | tail -n 1)" == "$now" ]] || fail "This file was saved by a newer pwnlabs. Run pwnlabs update first, then restore it. Nothing was changed."

    backup_database
    stop_pwnlabs || true
    # Both names change together or not at all, so there is always a database.
    in_database << 'DB' || fail "The database could not be replaced, so the one of before is still there. Start pwnlabs again: pwnlabs start"
psql --quiet --username "$POSTGRES_USER" --dbname template1 --command "select pg_terminate_backend(pid) from pg_stat_activity where datname in ('$POSTGRES_DB', 'pwnlabs_restore')" > /dev/null &&
psql --quiet --username "$POSTGRES_USER" --dbname template1 --single-transaction --set ON_ERROR_STOP=1 --command "alter database \"$POSTGRES_DB\" rename to pwnlabs_before" --command "alter database pwnlabs_restore rename to \"$POSTGRES_DB\""
DB
    start_pwnlabs
    echo "The accounts and results are those of $name. To go back, restore the file saved just now."
}

new_password() {
    check_installed
    start_database quiet
    (cd "$app"; export_secrets; exec "$program" password ${what:+"$what"})
}

update_pwnlabs() {
    local version latest options=()
    version="$(setting VERSION version.txt)"
    [[ -n "$version" ]] || fail "This is a clone of the repository. Update it with: git pull && ./pwnlabs.sh install"
    if [[ -z "${PWNLABS_SOURCE:-}" ]]; then
        # The address of the last release ends with its tag.
        latest="$(curl -fsSLI -o /dev/null -w '%{url_effective}' https://github.com/papura-octavian/pwnlabs/releases/latest)" || fail "GitHub does not answer. Try again later."
        latest="${latest##*/v}"
        if [[ "$latest" == "$version" ]]; then echo "You have the last version, $version."; return; fi
        echo "Updating from $version to $latest."
    fi
    backup_database
    docker image inspect pwnlabs/kali-desktop > /dev/null 2>&1 || options+=(--without-kali)
    # It replaces this file too, so nothing here may run after it.
    PWNLABS_HOME="$root" exec bash "$root/install.sh" "${options[@]}"
}

# Removes only what pwnlabs put there.
uninstall_pwnlabs() {
    local ids images=('pwnlabs/*') link
    [[ -n "$(setting VERSION version.txt)" ]] || fail "This is a clone of the repository, so nothing was removed. Stop pwnlabs and delete the folder yourself."
    agrees "Remove pwnlabs and the labs that run now?" || { echo "Nothing was removed."; return; }
    if ! $delete_data && ! $sure && agrees "Delete the accounts, the results and the rooms too? This cannot be undone."; then delete_data=true; fi

    stop_pwnlabs || true
    ids="$(docker ps --all --quiet --filter label=pwnlabs.managed=true)"
    # shellcheck disable=SC2086 # one word for each id
    [[ -z "$ids" ]] || docker rm --force --volumes $ids > /dev/null
    ids="$(docker network ls --quiet --filter label=pwnlabs.managed=true)"
    # shellcheck disable=SC2086
    [[ -z "$ids" ]] || docker network rm $ids > /dev/null
    if $delete_data; then
        images+=('pwnlabs-store/*' 'pwnlabs-teacher/*')
        docker compose --project-directory "$root" down --volumes
    else
        docker compose --project-directory "$root" down
    fi
    for link in "${images[@]}"; do
        ids="$(docker images --filter "reference=$link" --format '{{.Repository}}:{{.Tag}}')"
        # shellcheck disable=SC2086
        [[ -z "$ids" ]] || docker rmi $ids > /dev/null || true
    done

    link="$(command_folder)/pwnlabs"
    [[ "$(readlink -f "$link" 2> /dev/null || true)" != "$root/pwnlabs.sh" ]] || rm "$link"
    cd /
    rm -rf "$app" "$app.new"
    if $delete_data; then rm -rf "$data" "$root/.env"; fi
    rm -f "$root"/{version.txt,docker-compose.yml,install.sh,pwnlabs.sh}
    rmdir "$root" 2> /dev/null || true
    echo "pwnlabs is removed. Docker and the postgres image stay."
    $delete_data || echo "The accounts, the results and the rooms are kept in Docker, and the password of the database in $root/.env. Installing again brings them back."
}

build_program() {
    local kind=linux-x64
    case "$(uname -m)" in aarch64 | arm64) kind=linux-arm64 ;; esac
    echo "Building pwnlabs. The first time takes a few minutes."
    rm -rf "$app.new"
    docker build --quiet --file "$root/installation/Dockerfile" --build-arg "RUNTIME=$kind" --output "type=local,dest=$app.new" "$root"
}

install_pwnlabs() {
    local folder images=() get_images=download_images kali_image=kali-desktop
    prepare_settings
    if [[ -n "$(setting VERSION version.txt)" ]]; then
        read -r -a images <<< "$(setting BASE_IMAGES version.txt)"
        kali_image="$(setting KALI_IMAGE version.txt)"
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
    [[ -z "$(setting VERSION version.txt)" ]] || add_command

    $kali || return 0
    echo "You can use pwnlabs now. The last part is the Kali desktop, the largest one: a few GB."
    if "$get_images" "$kali_image"; then
        echo "Everything is installed."
    else
        echo "pwnlabs is installed and runs, but without the Kali desktop: the lines above say why. To try again: $root/pwnlabs.sh install" >&2
    fi
}

case "$command" in
    stop) if stop_pwnlabs; then echo "pwnlabs is stopped. The database keeps running in Docker."; else echo "pwnlabs was not running."; fi; exit ;;
    status) if [[ -n "$(running)" ]]; then echo "pwnlabs runs at  $(show_link)"; echo "Its log: $log"; else echo "pwnlabs does not run."; fi; exit ;;
    link) [[ -n "$(running)" ]] || fail "pwnlabs does not run. Start it: pwnlabs start"; show_link; exit ;;
    log)
        [[ -f "$log" ]] || fail "There is no log yet: pwnlabs was never started."
        [[ "$what" =~ ^([1-9][0-9]{0,5})?$ ]] || fail "'$what' is not a number of lines. For example: pwnlabs log 500"
        tail -n "${what:-50}" "$log"
        exit
        ;;
esac

for tool in docker curl openssl; do command -v "$tool" > /dev/null || fail "$tool is not installed."; done
docker compose version > /dev/null 2>&1 || fail "Docker Compose is not installed: https://docs.docker.com/compose/install/"
docker info > /dev/null 2>&1 || fail "Docker does not answer. Start it, and make sure this user may use it: https://docs.docker.com/engine/install/linux-postinstall/"
# Older ones cannot close the network of a lab completely.
docker_version="$(docker version --format '{{.Server.Version}}')"
((${docker_version%%.*} >= 28)) || fail "Docker $docker_version is too old. pwnlabs needs 28 or newer: https://docs.docker.com/engine/install/"

# A wrong address is said now, not after everything is downloaded.
[[ "$address" =~ ^(auto|localhost|)$ ]] || check_address "$address"

# On one line with the exit: update and uninstall replace or delete this file while it runs.
case "$command" in
    install) install_pwnlabs ;;
    start) start_pwnlabs ;;
    backup) backup_database ;;
    restore) restore_database ;;
    password) new_password ;;
    update) update_pwnlabs; exit ;;
    uninstall) uninstall_pwnlabs; exit ;;
esac
