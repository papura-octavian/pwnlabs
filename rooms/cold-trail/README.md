# Cold Trail

A **forensics** room (Medium): the player gets the two log files of a break-in and works out
how it was done. No language model and no vulnerable application: the attack is already over.

## How the room works

`incident.py` writes both logs when the lab starts, from a random seed. The addresses, the
staff account, the stolen table, the planted file and its host are new in every lab, so an
answer copied from a colleague is wrong. The IP addresses come from the ranges reserved for
documentation and the host names end in `.example`: nothing in the logs is real.

| Log | Clock | Knows |
|---|---|---|
| `access.log` (about 1500 lines) | UTC | IP address, request, status, size |
| `app.log` (about 40 lines) | local time, UTC+2 | user name, exports, uploads |

An answer can be sent every 5 seconds and the room does not say which field is wrong, so the
addresses in the log cannot simply be tried one by one.

## Flags and solution (spoilers)

| Key | Questions | How |
|---|---|---|
| `entry` | attacker's IP, first stolen file | the `sqlmap` address is noise: it only got 403, 404 and 401. Look for `..%2F` answered with 200 |
| `loot` | staff account, table | take the sign-in of that IP, add two hours, find the same second in `app.log`. Without the two hours you land on an innocent colleague. The export is missing from `app.log`, so the table is only in `access.log` |
| `backdoor` | planted file, host | the only upload that is not a picture; it is called later from another IP with Base64 orders in `?c=` |

```powershell
python rooms/cold-trail/solve.py http://127.0.0.1:<lab port>
```

`solve.py` uses only the two log files, like a player.

## Walkthrough (spoilers)

Download `access.log` and `app.log` into one folder and open a Linux terminal there. The values
are different in every lab, so the commands read them from your files. Run them in the same
terminal: later steps use `$IP`.

**1. The way in.** `../` in an address (written `..%2F`) climbs out of the allowed folder. Status
200 means that the server really sent the file.

```bash
grep -F '..%2F' access.log | grep '" 200 '
IP=$(grep -F '..%2F' access.log | grep '" 200 ' | cut -d' ' -f1); echo "$IP"
```

The first word of the line is the attacker's IP. The stolen file is what follows the last `..%2F`,
for example `config/shop.ini`. The hundreds of `sqlmap` lines are noise: they never got a 200.

**2. What they took.** Everything that address did, in order:

```bash
grep "^$IP " access.log
```

The table is in the `/admin/export?table=...` line. `access.log` does not know user names, but
`app.log` does. Its clock is two hours ahead, so convert the time of the sign-in first:

```bash
T=$(grep "^$IP .*POST /admin/login" access.log | grep -oP '2026:\K[0-9:]{8}')
grep "$(TZ=Etc/GMT-2 date -d "2026-12-14 $T UTC" +%T)" app.log
```

The account is after `user=`.

**3. What they left behind.** The upload folder should hold only pictures:

```bash
grep 'upload: saved' app.log | grep -v '\.jpg'
```

The planted file is the `.php` one, without `uploads/`. Later it received orders in `?c=`, encoded
in Base64:

```bash
grep -oP '\.php\?c=\K\S+' access.log | sed 's/%3D/=/g; s/%2B/+/g; s/%2F/\//g' |
  while read -r c; do echo "$c" | base64 -d; echo; done
```

The host is in the `curl` line, between `http://` and the next `/`.

## Build

```powershell
docker build -t pwnlabs/cold-trail:latest rooms/cold-trail
```
