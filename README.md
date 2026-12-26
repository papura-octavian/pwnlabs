# pwnlabs

**Practical cybersecurity classes, on your own server.** Every student gets a small computer system of their own to break into or defend. The teacher watches the whole class live.

[See the rooms](https://papura-octavian.github.io/pwnlabs-rooms/) · [Install](#install) · [What it can do](#what-it-can-do) · [How it works](#how-it-works) · [For developers](server/README.md)

![The board of a lesson: each student has a row, each exercise a column, and green shows what is solved](docs/images/board.webp)

## What it is

Cybersecurity is learned by doing: finding the hole in a website, reading the traces of a break-in, closing the door behind the attacker. Doing that in a class is hard, because every student needs something safe to attack, and the teacher cannot see twenty screens at once.

pwnlabs takes care of both. A school, a university or a trainer installs it on one computer. The students need only a browser.

**How a lesson goes**

1. **Pick the exercises.** They are called *rooms*, and you install them from a store, with one click.
2. **Make a group.** Paste the names of the students, and pwnlabs makes their accounts.
3. **Start the session.** Each student opens a room and gets a private copy of it, called a *lab*.
4. **Follow the class.** Solving a room gives a secret text, the *flag*. The student sends it, and the board turns green. You see who is ahead, who is stuck, and who has not started.

Every student has different flags, so passing the answer to a friend does not work, and you see who tried.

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

It downloads the finished program, so nothing is built on your computer. The Kali desktop comes last and is a few GB; pwnlabs already works while it downloads. You see two things:

- **the address** of your pwnlabs, which every device in your network can open. The browser warns about the certificate the first time; that is expected, accept it.
- **a link that creates the first account**, the owner of the server. The owner invites the other teachers.

> [!WARNING]
> The rooms are vulnerable on purpose. Use pwnlabs only in a network you trust, and never open it to the internet.

### After that

pwnlabs is in the `pwnlabs` folder of your user. It does not start by itself when the computer restarts.

| | Windows | Linux |
|---|---|---|
| Start it | `~\pwnlabs\pwnlabs.cmd start` | `~/pwnlabs/pwnlabs.sh start` |
| Stop it | `~\pwnlabs\pwnlabs.cmd stop` | `~/pwnlabs/pwnlabs.sh stop` |
| See if it runs | `~\pwnlabs\pwnlabs.cmd status` | `~/pwnlabs/pwnlabs.sh status` |

**To update,** paste the install line again. The accounts and the results stay. What changed in each version is on the [releases page](https://github.com/papura-octavian/pwnlabs/releases).

<details>
<summary><b>Options:</b> without Kali, only on this computer, another folder or port</summary>

&nbsp;

The options work with the install line and with `start`.

| Windows | Linux | |
|---|---|---|
| `-WithoutKali` | `--without-kali` | only for installing: skips the Kali desktop, the largest part (about 9 GB) |
| `-OnlyThisPC` | `--only-this-computer` | no other device can open it |
| `-Address 192.168.1.50` | `--address 192.168.1.50` | when the computer is in several networks |
| `-Tailscale` | | opens it to your [Tailscale](https://tailscale.com) network, from anywhere |

With the install line they are written like this:

```powershell
& ([scriptblock]::Create((irm https://raw.githubusercontent.com/papura-octavian/pwnlabs/main/install.ps1))) -WithoutKali
```

```bash
curl -fsSL https://raw.githubusercontent.com/papura-octavian/pwnlabs/main/install.sh | bash -s -- --without-kali
```

For another folder, set `PWNLABS_HOME` before the install line. For another port than 8443, write `PWNLABS_PORT=9443` in the `.env` file of that folder and start pwnlabs again.

</details>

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
- Rooms with an AI in them use a model on your own computer, through [Ollama](https://ollama.com) (optional)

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
