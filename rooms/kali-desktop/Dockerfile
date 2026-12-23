# The Kali desktop a student opens in the browser. It is not a room (no room.json).
# It has no internet: everything a room may need is installed here.
FROM kalilinux/kali-rolling:latest

ENV DEBIAN_FRONTEND=noninteractive LANG=C.UTF-8

RUN apt-get update && apt-get install -y --no-install-recommends \
        tigervnc-standalone-server tigervnc-scraping-server tigervnc-tools dbus-x11 xauth x11-xserver-utils \
        xfce4-session xfwm4 xfce4-panel xfdesktop4 xfce4-settings xfce4-terminal thunar mousepad \
        adwaita-icon-theme papirus-icon-theme fonts-dejavu-core fonts-firacode \
        firefox-esr \
    && rm -rf /var/lib/apt/lists/*

# Web, passwords, network, files, binaries. Burp Suite brings Java along.
RUN apt-get update && apt-get install -y --no-install-recommends \
        burpsuite curl wget nmap sqlmap ffuf gobuster dirb wordlists hydra john \
        netcat-openbsd socat iputils-ping dnsutils jq yara binwalk libimage-exiftool-perl \
        python3 python3-requests python3-bs4 python3-pycryptodome gdb binutils ltrace strace \
        file xxd less nano vim-tiny unzip zip man-db bash-completion \
    && gunzip -kf /usr/share/wordlists/rockyou.txt.gz \
    && rm -rf /var/lib/apt/lists/*

# Reverse engineering. Ghidra brings its own Java.
RUN apt-get update && apt-get install -y --no-install-recommends \
        ghidra radare2 gef python3-pwntools ropper checksec patchelf \
        gcc gcc-multilib libc6-dev make \
    && rm -rf /var/lib/apt/lists/*

# Rights, forensics, hidden data, network captures, small helpers.
RUN apt-get update && apt-get install -y --no-install-recommends \
        sudo git tmux 7zip openssh-client smbclient ftp \
        sqlite3 sqlitebrowser steghide foremost pngcheck zbar-tools ristretto python3-pil python3-z3 \
        tcpdump tshark wireshark whatweb nikto hashid cyberchef python3-pip \
        kali-themes xclip \
    && pip install --no-cache-dir --break-system-packages git-dumper \
    && rm -rf /var/lib/apt/lists/*

COPY policies.json /usr/share/firefox-esr/distribution/policies.json
COPY start.sh /usr/local/bin/start-desktop
COPY home /opt/home
# Ghidra and CyberChef come without a menu entry.
COPY applications /usr/share/applications

# Kali's own nmap command insists on the scans that need root. Without sudo, ask for the others.
RUN printf '#!/bin/sh\n[ "$(id -u)" = 0 ] && exec /usr/lib/nmap/nmap "$@"\nexec /usr/lib/nmap/nmap --unprivileged "$@"\n' > /usr/local/bin/nmap && chmod 755 /usr/local/bin/nmap

# Root without a password. What root may do is limited from outside, by the platform.
RUN echo 'kali ALL=(ALL:ALL) NOPASSWD: ALL' > /etc/sudoers.d/kali && chmod 440 /etc/sudoers.d/kali

RUN useradd --create-home --shell /bin/bash kali && chmod 755 /usr/local/bin/start-desktop

# /home/kali is empty memory when the desktop starts: start.sh fills it from /opt/home.
USER kali
WORKDIR /home/kali
EXPOSE 5901 5902
CMD ["start-desktop"]
