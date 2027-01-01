# The Kali desktop a student opens in the browser. It is not a room (no room.json).
# It has no internet: everything a room may need is installed here.
FROM kalilinux/kali-rolling:latest

ENV DEBIAN_FRONTEND=noninteractive LANG=C.UTF-8

# Kali's own CDN. The usual address sends every file to another mirror, and one that stops answering breaks the build.
RUN sed -i 's#http://http.kali.org/#http://kali.download/#' /etc/apt/sources.list.d/kali.sources && grep -q kali.download /etc/apt/sources.list.d/kali.sources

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

# VS Code from Microsoft's own package source, with Python: run and debug with F5, and completion.
# Its extensions stand outside the home folder, because that one is memory of the student.
# The variable: on Docker Desktop the kernel looks like WSL, and there VS Code asks before it starts.
ENV DONT_PROMPT_WSL_INSTALL=1
RUN curl -fsSL https://packages.microsoft.com/keys/microsoft.asc -o /usr/share/keyrings/microsoft.asc \
    && echo 'deb [arch=amd64 signed-by=/usr/share/keyrings/microsoft.asc] https://packages.microsoft.com/repos/code stable main' > /etc/apt/sources.list.d/vscode.list \
    && echo 'code code/add-microsoft-repo boolean false' | debconf-set-selections \
    && apt-get update && apt-get install -y --no-install-recommends code \
    && rm -rf /var/lib/apt/lists/* \
    && for step in '--install-extension ms-python.python' '--uninstall-extension ms-python.vscode-pylance'; do \
        /usr/bin/code --no-sandbox --user-data-dir /tmp/code --extensions-dir /usr/share/code-extensions $step || exit 1; done \
    && rm -rf /tmp/code /usr/share/code-extensions/ms-python.vscode-pylance-* /usr/share/code-extensions/.obsolete
# Its own sandbox needs rights that this container does not have; the container is the sandbox.
RUN printf '#!/bin/sh\nexec /usr/bin/code --no-sandbox --password-store=basic --extensions-dir /usr/share/code-extensions "$@"\n' > /usr/local/bin/code && chmod 755 /usr/local/bin/code

# Programs of the student's own: C++ (32-bit too, with -m32), and Python also under the name "python".
RUN apt-get update && apt-get install -y --no-install-recommends g++ g++-multilib python-is-python3 \
    && rm -rf /var/lib/apt/lists/*

# Kali's own package has this library only as "Cryptodome", and most examples write "from Crypto.Cipher import AES".
RUN pip install --no-cache-dir --break-system-packages pycryptodome

# Metasploit, without its database: the modules and their search work without one.
RUN apt-get update && apt-get install -y --no-install-recommends metasploit-framework \
    && rm -rf /var/lib/apt/lists/*

# What people expect from a Kali: more of web, passwords, network, the way up on a machine, forensics, maths.
# Left out, because they cannot work without the right to change the network: ligolo-ng, sshuttle.
RUN apt-get update && apt-get install -y --no-install-recommends \
        feroxbuster wfuzz dirsearch commix arjun wpscan sslscan \
        hashcat cewl crunch hash-identifier name-that-hash medusa fcrackzip pdfcrack \
        enum4linux-ng smbmap netexec impacket-scripts evil-winrm snmp onesixtyone ldap-utils nbtscan \
        ncat telnet rlwrap sshpass proxychains4 chisel redis-tools default-mysql-client \
        exploitdb peass pspy linux-exploit-suggester webshells \
        sleuthkit testdisk stegseek sonic-visualiser sox hexedit pdf-parser qpdf unrar ngrep tcpflow tree \
        python3-gmpy2 python3-sympy python3-scapy python3-jwt python3-flask \
    && gem install --no-document zsteg \
    && rm -rf /var/lib/apt/lists/*

# SecLists without its files over 10 MB: they are most of its 1.9 GB, and no lab needs ten million names.
RUN apt-get update && apt-get install -y --no-install-recommends seclists \
    && find /usr/share/seclists -type f -size +10M -delete \
    && rm -rf /usr/share/seclists/Fuzzing/User-Agents /usr/share/seclists/Payloads/Zip-Bombs \
    && ln -sfn /usr/share/seclists /usr/share/wordlists/seclists \
    && rm -rf /var/lib/apt/lists/*

# FoxyProxy, to send Firefox through Burp with two clicks. policies.json installs it, and firefox-profile.py writes its settings.
RUN curl -fsSL https://addons.mozilla.org/firefox/downloads/file/5384785/foxyproxy_standard-9.10.xpi -o /usr/share/firefox-esr/foxyproxy.xpi \
    && echo 'be3822abe7f201dfe7243b4265a2fea13205f5b6b9d56e9b1cb2b2d4e463cb5c  /usr/share/firefox-esr/foxyproxy.xpi' | sha256sum -c - \
    && chmod 644 /usr/share/firefox-esr/foxyproxy.xpi

COPY policies.json /usr/share/firefox-esr/distribution/policies.json
COPY start.sh /usr/local/bin/start-desktop
COPY home /opt/home
# Ghidra and CyberChef come without a menu entry; the one of VS Code starts it without our settings.
COPY applications /usr/share/applications

# Kali's own nmap command insists on the scans that need root. Without sudo, ask for the others.
RUN printf '#!/bin/sh\n[ "$(id -u)" = 0 ] && exec /usr/lib/nmap/nmap "$@"\nexec /usr/lib/nmap/nmap --unprivileged "$@"\n' > /usr/local/bin/nmap && chmod 755 /usr/local/bin/nmap

# Root without a password. What root may do is limited from outside, by the platform.
RUN echo 'kali ALL=(ALL:ALL) NOPASSWD: ALL' > /etc/sudoers.d/kali && chmod 440 /etc/sudoers.d/kali

RUN useradd --create-home --shell /bin/bash kali && chmod 755 /usr/local/bin/start-desktop

# The Firefox profile, made where it will be used: Firefox remembers the full path.
COPY firefox-profile.py /tmp/firefox-profile.py
RUN su kali -c 'cp -r /opt/home/.mozilla ~ && HOME=/home/kali python3 /tmp/firefox-profile.py' \
    && rm -rf /opt/home/.mozilla /home/kali/.cache /tmp/* \
    && mv /home/kali/.mozilla /opt/home/.mozilla \
    && find /opt/home/.mozilla \( -name lock -o -name .parentlock -o -name 'Crash Reports' -o -name 'Pending Pings' -o -name datareporting \) -prune -exec rm -rf {} +

# Burp unpacks a browser of its own, 685 MB, in the home folder when it starts. There it would take a third of the memory
# of the desktop, so it is unpacked here, on the disk, and Burp finds it through a link. With nobody to answer if the
# licence is accepted, Burp closes after that; the student is still asked.
RUN mkdir -p /opt/burpbrowser /tmp/burp/.BurpSuite && ln -s /opt/burpbrowser /tmp/burp/.BurpSuite/burpbrowser \
    && { timeout 120 java -Djava.awt.headless=true -Duser.home=/tmp/burp -jar /usr/share/burpsuite/burpsuite.jar --suppress-jre-check < /dev/null > /dev/null 2>&1 || true; } \
    && test -x /opt/burpbrowser/*[0-9]/chrome && rm -rf /tmp/* \
    && mkdir /opt/home/.BurpSuite && ln -s /opt/burpbrowser /opt/home/.BurpSuite/burpbrowser

# /home/kali is empty memory when the desktop starts: start.sh fills it from /opt/home.
USER kali
WORKDIR /home/kali
EXPOSE 5901 5902
CMD ["start-desktop"]
