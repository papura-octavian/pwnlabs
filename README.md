# pwnlabs.space

A framework for teachers who evaluate cybersecurity students in practice. The teacher opens a class session; each student gets an isolated lab, started on demand from Docker containers, with unique flags; the teacher follows the class on a live board.

- **Classes:** student accounts generated from a list of names, sessions with a clock, a leaderboard, a log for each student, exam mode
- **Labs:** one closed network per lab, opened only to its owner, removed when the time is up
- **Rooms:** a catalogue of rooms across eight categories (Web, AI, Pivoting, Defense, Forensics, Cryptography, Reverse, Pwn), each on four levels (Intro, Easy, Medium, Hard), plus duels between two students; teachers add their own, built and tested by the server
- **Kali in the browser:** a desktop with tools for students who have none; the teacher can watch it, and the student is told so before starting it

> Bachelor's thesis project — work in progress.

## Tech stack

- **Backend:** ASP.NET Core 10 Web API (Clean Architecture)
- **Frontend:** Angular 22
- **Database:** PostgreSQL 18 with Entity Framework Core
- **Labs:** Docker (via Docker.DotNet)
- **Live updates and screens:** SignalR, noVNC over WebSockets

## Project structure

```
pwnlabs/
├── client/                      # Angular frontend
├── server/
│   └── src/
│       ├── Pwnlabs.Domain/          # Entities and domain rules
│       ├── Pwnlabs.Application/     # Use cases, interfaces, DTOs
│       ├── Pwnlabs.Infrastructure/  # Database, Docker, external services
│       └── Pwnlabs.Api/             # HTTP layer (controllers, Program.cs)
├── rooms/                       # Base images: lab gateway, room-base, Kali desktop...
├── room-template/               # What teachers start a new room from
├── docs/                        # Documentation (open docs/index.html)
├── installation/                # How the installed program is built
├── pwnlabs.ps1, pwnlabs.sh      # Installs and runs pwnlabs (Windows, Linux)
├── docker-compose.yml           # Local PostgreSQL
└── .env.example                 # Template for local environment variables
```

## Install

For a school or a teacher who wants to use pwnlabs. It needs only Docker: [Docker Desktop](https://docs.docker.com/desktop/) on Windows, [Docker Engine](https://docs.docker.com/engine/install/) with Compose on Linux. After cloning the repository, one command does the rest:

```powershell
powershell -ExecutionPolicy Bypass -File .\pwnlabs.ps1 install
```

```bash
./pwnlabs.sh install
```

It writes the passwords in `.env`, builds pwnlabs, starts the database, creates the tables and the HTTPS certificate, and shows the address and the link that creates the first account. Every device in the local network can open that address; `-OnlyThisPC` (Linux: `--only-this-computer`) keeps it to one computer. The Kali desktop comes last, because it is about 9 GB; `-WithoutKali` (`--without-kali`) skips it.

| Command | What it does |
|---|---|
| `install` | installs, or updates after a `git pull`; the accounts and the results stay |
| `start` | starts it again, for example after the computer was restarted |
| `stop`, `status` | stops it, says if it runs |

pwnlabs does not start by itself after a restart. The rooms are vulnerable on purpose: use it only in a network you trust.

## Getting started as a developer

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- Node.js and npm
- Angular CLI: `npm install -g @angular/cli`
- Docker Desktop, with Docker 28 or newer
- EF Core CLI: `dotnet tool install --global dotnet-ef`

### 1. Start the database

```powershell
Copy-Item .env.example .env
```

Edit `.env` and set your own values for `POSTGRES_DB`, `POSTGRES_USER` and `POSTGRES_PASSWORD`. Then:

```powershell
docker compose up -d
```

PostgreSQL is exposed on `localhost:5433` (only to your machine).

### 2. Configure the connection string

The API reads the connection string from [user secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets), so it never ends up in the repository. Use the same values you set in `.env`:

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=127.0.0.1;Port=5433;Database=<POSTGRES_DB>;Username=<POSTGRES_USER>;Password=<POSTGRES_PASSWORD>" --project server/src/Pwnlabs.Api
```

### 3. Configure the JWT signing key

Generate a random key and store it in user secrets (run all lines in the same terminal):

```powershell
$bytes = New-Object byte[] 64
[System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
$key = [Convert]::ToBase64String($bytes)
dotnet user-secrets set "Jwt:Key" $key --project server/src/Pwnlabs.Api
```

### 4. Apply database migrations

```powershell
dotnet ef database update --project server/src/Pwnlabs.Infrastructure --startup-project server/src/Pwnlabs.Api
```

### 5. Run the API

```powershell
dotnet run --project server/src/Pwnlabs.Api --launch-profile https
```
To run the Postman collection, start the API with a limit of 2 active labs per user (request 6.5 checks the "same room" rule, which a limit of 1 would hide) and with registration open to everybody. The database needs an owner first:

```powershell
$env:Labs__MaxActiveLabsPerUser = "2"; $env:Features__PublicRegistration = "true"; dotnet run --project server/src/Pwnlabs.Api --launch-profile https
```

Health check: `https://localhost:7173/health`

On an empty database, the API also prints a link that creates the first account, the owner of the server. Open it after you start the client (step 8). The owner invites the other teachers from the **Server** page, which also shows how many students fit in the memory of the computer.

### 6. Connect to DB

```powershell
docker exec -it pwnlabs-db psql -U pwnlabs -d pwnlabs
```

### 7. Build the base images

```powershell
powershell -ExecutionPolicy Bypass -File .\rooms\build-all.ps1
```

These are the images that pwnlabs and its rooms stand on. Run the script again after pulling changes. The first run downloads about 2.5 GB for the Kali desktop.

Teachers install rooms from the **Store** page, and the server builds and tests them. The rooms are in their own public repository, [pwnlabs-rooms](https://github.com/papura-octavian/pwnlabs-rooms), which publishes the list. To use a list of your own, make it there with `python tools/pack.py` and point `RoomStore:Index` to the `index.json` in its `site` folder.

The rooms with an AI in them (Rubber Stamp, Honey for the Machine) also need [Ollama](https://ollama.com) running on the host. The model comes with the room when you install it, and every teacher can choose another one under More, in Rooms. To install pwnlabs without AI, set `Labs:AiBaseUrl` to an empty string: those rooms then refuse to start with a clear message.

### 8. Run the client

```powershell
cd client
npm install
ng serve
```

Open `https://localhost:4200`, register as a teacher, make a group and a session. Students sign in with the class code of the group.

### 9. Use the platform and labs from a VM (optional)

To open the site and the labs from a VM on the VirtualBox host-only network (for example Kali with Firefox), run everything on the host-only address `192.168.56.1` instead of `localhost`. Check in the VM that it has a `192.168.56.x` address (`ip a`); if not, add a "Host-only Adapter" to the VM in VirtualBox.

Once, in PowerShell as Administrator, allow the dev server and the lab ports from the VM network only:

```powershell
New-NetFirewallRule -DisplayName "pwnlabs from VM" -Direction Inbound -Protocol TCP -LocalPort 4200,20000-20999 -RemoteAddress 192.168.56.0/24 -Action Allow
```

Each time, run the API with the `https-vm` profile:

```powershell
dotnet run --project server/src/Pwnlabs.Api --launch-profile https-vm
```

And the client, in a second terminal:

```powershell
cd client; npm run start:vm
```

In the VM, open `https://192.168.56.1:4200` and accept the certificate warning (the dev certificate is issued for `localhost`). A lab's "Open" button then points to `http://192.168.56.1:<port>`. The site is no longer served on `localhost:4200` on the host while `start:vm` runs: use `https://192.168.56.1:4200` there too.

The `https-vm` profile only sets three lab settings (`Properties/launchSettings.json`):

| Setting | `https` (default) | `https-vm` | What it does |
|---|---|---|---|
| `Labs:BindAddress` | `127.0.0.1` | `192.168.56.1` | host address Docker publishes each lab's port on |
| `Labs:PublicHost` | `127.0.0.1` | `192.168.56.1` | address shown in the lab's URL |
| `Labs:HostPortRange` | any free port | `20000-20999` | host ports a lab can get, so one firewall rule covers them all |

The host-only adapter must be up while you use `https-vm`, otherwise starting a lab fails. Without a VM, use the normal `https` profile.

To remove the firewall rule later:

```powershell
Remove-NetFirewallRule -DisplayName "pwnlabs from VM"
```

### 10. Test with other devices in your network (optional)

To use pwnlabs from a laptop and a VM while everything runs on this PC, allow the local network once, in PowerShell as Administrator:

```powershell
New-NetFirewallRule -DisplayName 'pwnlabs from LAN' -Direction Inbound -Protocol TCP -LocalPort 4200,20000-20999 -RemoteAddress LocalSubnet -Profile Private -Action Allow
```

Then start the database, the API and the client with one command:

```powershell
./scripts/start-lan.ps1
```

Open the address it prints on every device, this PC included, and accept the certificate warning. The laptop must be in the same network; a VM needs a NAT or Bridged network card. `Ctrl+C` stops everything except the database.

The rooms are vulnerable on purpose, so use this only in a network you trust. The script refuses networks that Windows marks as public.

### 11. Open it from another place, through Tailscale (optional)

Install [Tailscale](https://tailscale.com/download) on this PC and on the other device, and sign in with the same account on both. Then:

```powershell
./scripts/start-lan.ps1 -Tailscale
```

Open the address it prints (`https://<pc>.<network>.ts.net:4200`) on the other device, from any network. The labs and Kali work too. No firewall rule and no router setting is needed.

- `-TrustedCertificate` removes the certificate warning. The name of the PC then appears in the public list of certificates.
- The PC must stay on, awake and signed in to Windows, with Docker Desktop running.
- Tailscale signs devices out after a while. The script warns 60 days before; turn off [key expiry](https://tailscale.com/docs/features/access-control/key-expiry) for the PC to avoid it.

## Database migrations

Add a migration after changing entities or their configuration:

```powershell
dotnet ef migrations add <Name> --project server/src/Pwnlabs.Infrastructure --startup-project server/src/Pwnlabs.Api --output-dir Persistence/Migrations
```

Apply migrations:

```powershell
dotnet ef database update --project server/src/Pwnlabs.Infrastructure --startup-project server/src/Pwnlabs.Api
```

Remove the last migration (only if it has not been applied yet):

```powershell
dotnet ef migrations remove --project server/src/Pwnlabs.Infrastructure --startup-project server/src/Pwnlabs.Api
```
