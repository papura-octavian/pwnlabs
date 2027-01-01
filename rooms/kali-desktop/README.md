# kali-desktop

The Kali desktop a student opens in the browser (sessions with "Kali in the browser"). It is not a room: there is no `room.json`. The first build downloads about 4 GB of packages.

| File | What it is |
|---|---|
| `Dockerfile` | Kali with XFCE, Firefox, Burp Suite, Ghidra, VS Code with Python, Wireshark, Metasploit, CyberChef, compilers for C and C++, and command line tools |
| `applications/` | menu entries for the tools that come without one |
| `start.sh` | starts one screen with two servers: 5901 to work, 5902 only to watch |
| `home/` | the settings every student starts with, copied to `/home/kali` |
| `policies.json` | Firefox without telemetry and first-run pages, with FoxyProxy |
| `firefox-profile.py` | runs while the image is built: makes the Firefox profile, with Burp already in FoxyProxy |

- `sudo` gives root without a password, so `sudo nmap -sS` and `sudo tcpdump` work. What root may do is limited by the platform (`DockerDesktopOrchestrator`): no mounts, no change of routes, no devices, no access to other containers.
- There is no internet. A lab of the student is at `http://<slug of the room>`; the address shown outside Kali does not work here.
- The file system is read-only, for root too, so nothing can be installed. `/home/kali`, `/root` and `/tmp` are in memory and are gone when the desktop stops.
- The page puts its three buttons, flag, full screen and stop, on the right end of the panel. The separators at the end of `xfce4-panel.xml` keep that place free, so keep them last.
- Copy and paste go straight to the student's own clipboard. The page sends every paste as Ctrl+V, so `accels.scm` makes the terminal paste with Ctrl+V, and `keybindings.json` does the same for the terminal of VS Code. In both terminals, selecting text copies it (`misc-copy-on-select`, `copyOnSelection`): Ctrl+C stops a program there, and new output takes a selection away before somebody can copy it.
- Firefox goes through Burp with two clicks: FoxyProxy in its bar, then **Burp** (127.0.0.1:8080, where Burp listens when it is open). It starts on **Disable**, because without Burp open no page would load. A new version of FoxyProxy is a new address and checksum in the Dockerfile. If Firefox is ever installed in another folder, the build stops and points to `home/.mozilla/firefox/installs.ini`.
- The browser that Burp brings along stands in `/opt/burpbrowser`, with a link to it in `~/.BurpSuite`. Otherwise Burp unpacks it, 685 MB, in `/home/kali`, which is memory: almost the whole folder and a third of `Desktops:MemoryMb`.
- The view for teachers is enforced here, not in the page: the server on port 5902 ignores keys, mouse and clipboard.
- VS Code runs without its own sandbox, which needs rights that this container does not have; the container is the sandbox. Its extensions (Python, with run and debug) stand in `/usr/share/code-extensions`, and a student cannot add others, because there is no internet.
- Students can write their own programs: `python exploit.py`, or `g++ exploit.cpp -o exploit && ./exploit` (`gcc` for C, `-m32` for 32-bit). In VS Code, F5 runs Python; C++ is compiled in its terminal.
- Everything starts dark. Ghidra takes its theme from `home/.config/ghidra/ghidra_<version>/preferences`, so rename that folder when a new version of Ghidra comes into the image. A student can choose another one in Ghidra under Edit, Theme.
- There is no VNC password. The ports are published on 127.0.0.1 only, and the API connects a screen after it checked who asks.
- Word lists: `/usr/share/wordlists`, with `rockyou.txt` and `seclists`. SecLists comes without its files over 10 MB. `searchsploit` works offline, and linpeas and pspy are in `/usr/share/peass` and `/usr/share/pspy`, to copy to a machine from `python -m http.server`.
- To add a tool, add its package to the Dockerfile and build again: `docker build -t pwnlabs/kali-desktop rooms/kali-desktop`.

About 130 MB of memory when idle, 450 MB with Firefox open and 750 MB with VS Code open. `Desktops:MemoryMb` is the limit for each one. How many can run at once is on the **Server** page of pwnlabs.
