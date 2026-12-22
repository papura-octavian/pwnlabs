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

## Build

```powershell
docker build -t pwnlabs/cold-trail:latest rooms/cold-trail
```
