# kali-desktop

The Kali desktop a student opens in the browser (sessions with "Kali in the browser"). It is not a room: there is no `room.json`. The first build downloads about 2.5 GB of packages.

| File | What it is |
|---|---|
| `Dockerfile` | Kali with XFCE, Firefox, Burp Suite, Ghidra, Wireshark, CyberChef and command line tools |
| `applications/` | menu entries for the tools that come without one |
| `start.sh` | starts one screen with two servers: 5901 to work, 5902 only to watch |
| `home/` | the settings every student starts with, copied to `/home/kali` |
| `policies.json` | Firefox without telemetry and first-run pages |

- It runs without root, without special rights and without internet. A lab of the student is at `http://<slug of the room>`.
- The file system is read-only. `/home/kali` and `/tmp` are in memory and are gone when the desktop stops.
- The view for teachers is enforced here, not in the page: the server on port 5902 ignores keys, mouse and clipboard.
- There is no VNC password. The ports are published on 127.0.0.1 only, and the API connects a screen after it checked who asks.
- To add a tool, add its package to the Dockerfile and build again: `docker build -t pwnlabs/kali-desktop rooms/kali-desktop`.

About 130 MB of memory when idle and 450 MB with Firefox open. `Desktops:MemoryMb` is the limit for each one and `Desktops:Max` how many can run at once.
