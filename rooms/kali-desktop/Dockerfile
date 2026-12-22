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

COPY policies.json /usr/share/firefox-esr/distribution/policies.json
COPY start.sh /usr/local/bin/start-desktop
COPY home /opt/home

# There are no root rights, and Kali's own nmap command insists on the scans that need them.
RUN printf '#!/bin/sh\nexec /usr/lib/nmap/nmap --unprivileged "$@"\n' > /usr/local/bin/nmap && chmod 755 /usr/local/bin/nmap

RUN useradd --create-home --shell /bin/bash kali && chmod 755 /usr/local/bin/start-desktop

# /home/kali is empty memory when the desktop starts: start.sh fills it from /opt/home.
USER kali
WORKDIR /home/kali
EXPOSE 5901 5902
CMD ["start-desktop"]
