#!/bin/bash
# Two servers for the same screen: 5901 for the student, 5902 only to watch.
set -e
cp -rn /opt/home/. "$HOME/"
sudo cp /opt/home/.bashrc /opt/home/.inputrc /root/
export DISPLAY=:1 USER=kali XDG_RUNTIME_DIR=/tmp/runtime GTK_THEME=Adwaita:dark
mkdir -p -m 700 "$XDG_RUNTIME_DIR"

# SendPrimary=0: only what is copied reaches the student's clipboard, not every selected text.
# No password: the only way in is the platform, which checks who asks.
Xvnc :1 -rfbport 5901 -SecurityTypes None -geometry 1440x900 -depth 24 -AlwaysShared -localhost=0 -SendPrimary=0 &
screen=$!
for _ in $(seq 50); do xset q >/dev/null 2>&1 && break; sleep 0.1; done

xset s off
vncconfig -nowin &
X0tigervnc -display :1 -rfbport 5902 -SecurityTypes None -localhost=0 -AlwaysShared \
    -AcceptKeyEvents=0 -AcceptPointerEvents=0 -AcceptCutText=0 -SendCutText=0 -AcceptSetDesktopSize=0 &
dbus-launch --exit-with-session xfce4-session &
wait "$screen"
