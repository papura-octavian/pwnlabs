# pwnlabs on a real server

What to prepare before a class uses pwnlabs every week, and how to let in only the people you choose.

> [!WARNING]
> The rooms are vulnerable on purpose. pwnlabs refuses to open on a public address: students reach it from the network of the school, or through a VPN.

## The server

| | |
|---|---|
| System | Linux on a 64-bit Intel or AMD processor (ARM has no ready version yet). Tested on Ubuntu 24.04. A PC with Windows works too, while somebody is signed in and Docker Desktop runs |
| Programs | Docker 28 or newer with Compose, `curl`, `openssl`. The install line offers to install Docker |
| Disk | 20 GB free, more when you install many rooms |
| Memory | 2 GB for the system, usually under 100 MB for each student in a room, and about 1.6 GB more for each student who opens Kali |

The memory decides how large a class can be, and Kali decides the memory. As an example, 30 students need about 5 GB without Kali and over 50 GB when all of them open it. The Server page and the check before each session show what fits on your server.

On a rented server, check that the rules of the provider allow vulnerable machines. Close every port in the firewall of the provider except the one of the VPN and your own SSH.

## Who can open it

| Your situation | What to use |
|---|---|
| Everybody is in the same room or school network | nothing more: `pwnlabs start --address auto` |
| Students work from home, and you want the least work | [Tailscale](https://tailscale.com): an account for each person, nothing to open in the router |
| Students work from home, and you do not want accounts at another company | WireGuard, below: a key for each person, on your own server |
| The school already has OpenVPN or another VPN | that one, see [Another VPN](#another-vpn) |

A VPN has one more advantage: every student has an address of their own. A lab opens only for the address its student works from, and students who share one address, for example behind the router of a home, are not told apart.

## WireGuard: a key for each person

WireGuard is a small VPN that is part of Linux, with [apps for Windows, macOS, Android and iOS](https://www.wireguard.com/install/). Each person gets a file with a key. Without a key from you, nobody reaches pwnlabs.

These commands are for Ubuntu or Debian, as root (`sudo -i`).

### 1. Prepare the server

```bash
apt install wireguard iptables
```

```bash
umask 077; cd /etc/wireguard; wg genkey | tee server.key | wg pubkey > server.pub
```

```bash
cat > wg0.conf <<END
[Interface]
Address = 10.8.0.1/24
ListenPort = 51820
PrivateKey = $(cat server.key)
# People reach only this server through the VPN, not each other and not the network behind it.
PostUp = iptables -I FORWARD -i wg0 -j DROP
PostDown = iptables -D FORWARD -i wg0 -j DROP
END
systemctl enable --now wg-quick@wg0
```

### 2. Add a person

Change the first line for each one: a name, and the next free number, starting with 2. `SERVER` is the public address or the name of your server.

```bash
name=ana number=2 SERVER=vpn.example.com
```

```bash
cd /etc/wireguard; umask 077; wg genkey | tee $name.key | wg pubkey > $name.pub
cat >> wg0.conf <<END

# $name
[Peer]
PublicKey = $(cat $name.pub)
AllowedIPs = 10.8.0.$number/32
END
cat > $name.conf <<END
[Interface]
PrivateKey = $(cat $name.key)
Address = 10.8.0.$number/32

[Peer]
PublicKey = $(cat server.pub)
Endpoint = $SERVER:51820
AllowedIPs = 10.8.0.1/32
PersistentKeepalive = 25
END
systemctl restart wg-quick@wg0
```

Give `ana.conf` to that person, in a way only they can read, and let them open it with the WireGuard app. The file is their key: one file for each device, never the same one for two people. Only the traffic to pwnlabs goes through the VPN, the rest of their internet stays as it is.

### 3. Take somebody out

Delete their `[Peer]` part from `wg0.conf`, then `systemctl restart wg-quick@wg0`. Their file no longer works.

### 4. Open pwnlabs only in the VPN

```bash
pwnlabs start --address 10.8.0.1
```

pwnlabs remembers the address for the next start. When you install it now, add the same option to the install line: `| bash -s -- --address 10.8.0.1`.

### 5. The firewall

At home or in a school, forward the port 51820 (UDP) from the router to the server. On the server, with `ufw`:

```bash
ufw allow OpenSSH; ufw allow 51820/udp; ufw allow in on wg0 to any port 8443,20000:20999 proto tcp; ufw enable
```

The first rule keeps your own SSH connection. Leave it out only when you sit in front of the server.

## Another VPN

pwnlabs should work with any VPN that gives the server a private address: `pwnlabs start --address <that address>`. Only WireGuard and Tailscale were tried. Two things matter with OpenVPN and the others:

- **Each person has a certificate or key of their own,** and so an address of their own. In OpenVPN, do not turn on `duplicate-cn`.
- **The VPN does not hide the students behind one address.** When it ends on a router that translates addresses (NAT, masquerade), all students look the same to pwnlabs, and one could open the lab of another.

## Every week

| | |
|---|---|
| After a restart of the server | `pwnlabs start`. It does not start by itself |
| Before an exam | `pwnlabs status`, and the check on the page of the session |
| New version | `pwnlabs update`, between lessons: it saves the database first and restarts pwnlabs |
| Save the accounts and results | `pwnlabs backup` writes a file in `data/backups`. Copy it to another computer, together with `.env` |

To bring a saved database back, choose it from the list:

```bash
pwnlabs restore
```

It replaces the accounts and the results of now, after it saves them too, and restarts pwnlabs. On a new server, copy the old `.env` in the folder of pwnlabs before you install, and then restore the file by its name: `pwnlabs restore FILE.dump`.

A teacher who forgot the password, or the owner, gets a new one on the server:

```bash
pwnlabs password maria@school.example
```

Without an email, it is for the owner. pwnlabs asks for another password after the login.

## What can go wrong

| What you see | Why, and what to do |
|---|---|
| "This server does not have the address 10.8.0.1" | The VPN is off: `systemctl start wg-quick@wg0`, then `pwnlabs start` |
| The page opens, but a lab does not | The ports 20000-20999 are closed. Open them for the VPN or the local network, like 8443 |
| A lab answers "403" to its own student | The student opened pwnlabs from one address and the lab from another, for example with the VPN off. Turn the VPN on and load the page of pwnlabs again |
| The browser warns about the certificate | pwnlabs makes its own certificate. Accept it once on each device. With Tailscale on Windows, `-TrustedCertificate` removes the warning |
| Rooms are missing after cleaning Docker | `docker system prune --all` deletes the rooms too. Install them again from the store, and do not use it on this server |
| Something else | `pwnlabs log` shows the end of the log |

## Limits you should know

- Anybody who may use Docker on the server controls the whole server. Give pwnlabs a server or a virtual machine of its own, without other important data.
- One server runs one pwnlabs. There is no second one that takes over when it stops.
- The backup stays on the same disk until you copy it somewhere else.
