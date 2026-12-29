# pwnlabs

**Practical cybersecurity classes, on your own server.** Every student gets a small computer system of their own to break into or defend. The teacher watches the whole class live.

[Install](#install) · [Options](#options) · [Commands](#commands) · [See the rooms](https://papura-octavian.github.io/pwnlabs-rooms/) · [What it can do](#what-it-can-do) · [How it works](#how-it-works) · [On a real server](docs/real-server.md) · [For developers](server/README.md)

## Install

You need a computer with about 20 GB of free disk space and [Docker](https://www.docker.com/), the program that runs the labs. If Docker is missing, the installer offers to install it.

**Windows 10 or 11.** Open PowerShell from the Start menu and paste:

```powershell
irm https://raw.githubusercontent.com/papura-octavian/pwnlabs/main/install.ps1 | iex
```

**Linux.** In a terminal:

```bash
curl -fsSL https://raw.githubusercontent.com/papura-octavian/pwnlabs/main/install.sh | bash
```

> [!WARNING]
> The rooms are vulnerable on purpose. Use pwnlabs only in a network you trust. It refuses to open on a public address.

### Options

You need none of them: without options, pwnlabs opens to the devices of your local network.

| Windows | Linux | What it does |
|---|---|---|
| `-OnlyThisPC` | `--only-this-computer` | no other device can open it |
| `-Address 10.8.0.1` | `--address 10.8.0.1` | opens it only in that network, for example a VPN |
| `-Address auto` | `--address auto` | back to the local network |
| `-Tailscale` | | opens it to your [Tailscale](https://tailscale.com) network, from anywhere |
| `-Tailscale -TrustedCertificate` | | the same, without the certificate warning of the browser |
| `-WithoutKali` | `--without-kali` | only for installing: skips the Kali desktop, the largest part (about 15 GB) |

After installing, add them to `pwnlabs start`, which remembers who can open it:

```powershell
pwnlabs start -OnlyThisPC
```

With the install line they are written like this, first on Windows, then on Linux:

```powershell
& ([scriptblock]::Create((irm https://raw.githubusercontent.com/papura-octavian/pwnlabs/main/install.ps1))) -WithoutKali
```

```bash
curl -fsSL https://raw.githubusercontent.com/papura-octavian/pwnlabs/main/install.sh | bash -s -- --without-kali
```

**Another folder.** pwnlabs goes in the folder `pwnlabs` of your user. To put it somewhere else, replace `<type your folder here>` with the full path of a new or empty folder, and keep the quotes. First on Windows, then on Linux:

```powershell
$env:PWNLABS_HOME="<type your folder here>"; irm https://raw.githubusercontent.com/papura-octavian/pwnlabs/main/install.ps1 | iex
```

```bash
curl -fsSL https://raw.githubusercontent.com/papura-octavian/pwnlabs/main/install.sh | PWNLABS_HOME="<type your folder here>" bash
```

You need it only when you install: the `pwnlabs` command remembers the folder. The labs and the database stay where Docker keeps its data.

**Another port.** pwnlabs uses 8443. For another one, write `PWNLABS_PORT=9443` in the file `.env` of its folder and run `pwnlabs start` again.

### Commands

They work in any folder of a new terminal, on both systems:

| Command | What it does |
|---|---|
| `pwnlabs start` | starts it, for example after the computer was restarted |
| `pwnlabs stop` | stops it |
| `pwnlabs link` | shows the address to open in the browser, the one you give to your students |
| `pwnlabs status` | says if it runs, and at which address |
| `pwnlabs log` | shows the last lines of the log, when something does not work |
| `pwnlabs update` | saves the database and installs the last [version](https://github.com/papura-octavian/pwnlabs/releases) |
| `pwnlabs backup` | saves the accounts and the results in a file |
| `pwnlabs restore` | puts a saved file back: choose it from the list. What is there now is saved first |
| `pwnlabs password` | makes a new password for the owner of the server. For another teacher: `pwnlabs password maria@school.example` |
| `pwnlabs uninstall` | removes it, and asks if the accounts and results go too |
| `pwnlabs help` | shows all commands and their options; `-h` does the same |

On Windows, pwnlabs is also in the Start menu and in the list of apps. Pasting the install line again also updates it. The accounts and the results stay.

### The first time

The installer downloads the finished program, so nothing is built on your computer. The Kali desktop comes last and is a few GB; pwnlabs already works while it downloads. You see two things:

- **the address** of your pwnlabs, which every device in your network can open. The browser warns about the certificate the first time; that is expected, accept it.
- **a link that creates the first account**, the owner of the server. The owner invites the other teachers.

**For a school server, or for students who work from home,** read [pwnlabs on a real server](docs/real-server.md): what it needs, a VPN with a key for each person, backups, and what can go wrong.

## What it is

![The board of a lesson: each student has a row, each exercise a column, and green shows what is solved](docs/images/board.webp)

Cybersecurity is learned by doing: finding the hole in a website, reading the traces of a break-in, closing the door behind the attacker. Doing that in a class is hard, because every student needs something safe to attack, and the teacher cannot see twenty screens at once.

pwnlabs takes care of both. A school, a university or a trainer installs it on one computer. The students need only a browser.

**How a lesson goes**

1. **Pick the exercises.** They are called *rooms*, and you install them from a store, with one click.
2. **Make a group.** Paste the names of the students, and pwnlabs makes their accounts.
3. **Start the session.** Each student opens a room and gets a private copy of it, called a *lab*.
4. **Follow the class.** Solving a room gives a secret text, the *flag*. The student sends it, and the board turns green. You see who is ahead, who is stuck, and who has not started.

Every student has different flags, so passing the answer to a friend does not work, and you see who tried.

## What it can do

![The store, with a picture, the level and the memory of each room](docs/images/store.webp)

**Exercises**

- A [store of rooms](https://papura-octavian.github.io/pwnlabs-rooms/) in eight categories: web, AI, pivoting, defense, forensics, cryptography, reverse engineering and pwn, from first steps to hard
- Duels, where two students repair their own site and attack the other's
- Rooms made by you: start from a [template](room-template/README.md), upload it, and the server builds and tests it

**In class**

- A live board with the progress of each student, a list of who needs help, and a log of every step
- Messages to the class, pause, and more time for everybody or for one student
- Exam mode: no hints, no leaderboard, one device for each student
- Results to download as a table

**For students**

- Nothing to install: rooms open in the browser, and so does a Kali Linux desktop with the tools
- The teacher can watch that desktop, and the student is told so before opening it

**On your server**

- Your data stays with you: no cloud account and no subscription
- The Server page shows how many students fit in the memory of the computer
- Rooms with an AI in them use a model on your own computer, through [Ollama](https://ollama.com), or an API key of the teacher (optional)

## How it works

For those who want the technical side.

```mermaid
flowchart LR
    S[Student's browser] -->|HTTPS| P[pwnlabs<br>ASP.NET Core API + Angular]
    T[Teacher's browser] -->|HTTPS, live over SignalR| P
    P --> D[(PostgreSQL)]
    P -->|Docker API| G
    S -->|own lab only| G[Gateway]
    subgraph L[Closed network of one lab]
        G --> R[Room containers<br>with unique flags]
    end
```

- **One closed network for each lab.** Its containers reach neither the internet, nor the server, nor another lab. The only way in is a gateway that lets in the owner of the lab.
- **Built on demand.** A lab starts when a student asks for it, with flags generated for that lab, limits for memory, processor and processes, and an end time after which it is removed.
- **Sign-in.** Short access tokens kept only in memory, refresh tokens in an HttpOnly cookie, replaced at each use, with reuse detected.
- **Teachers are separated.** Each one sees only their own groups, sessions and results.
- **pwnlabs itself runs next to Docker, not in it,** because it has to see the real address of each student to open a lab only for them.

| Part | Built with |
|---|---|
| Server | ASP.NET Core 10, Clean Architecture, Entity Framework Core |
| Pages | Angular 22 |
| Database | PostgreSQL 18 |
| Labs | Docker 28 or newer |
| Live board and screens | SignalR, noVNC |

To run it from the source code, see [server/README.md](server/README.md). The full documentation, in English and Romanian, is in [docs](docs/README.md): download the repository and open `docs/index.html`. The rooms have [a repository of their own](https://github.com/papura-octavian/pwnlabs-rooms).

---

pwnlabs is a bachelor's thesis project, still in development.
