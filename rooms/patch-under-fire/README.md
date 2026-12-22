# Patch Under Fire

A **defence** room (Web, Medium): the player gets the source code of a vulnerable web
application, repairs it in the browser and deploys it while a scripted attacker keeps robbing
it. There is no language model in this room: every player faces exactly the same attacks, so
the result can be graded.

This image is a lab target. The vulnerabilities in `target_app.py` are intentional.

## How the room works

| Part | Container | What it does |
|---|---|---|
| Arena | main (`app.py`, `battle.py`) | editor, referee, attacker, scoreboard; holds the flags |
| ParcelBox | companion `target` (`rooms/code-runner`) | runs the player's `app.py`; no flags, no internet |

A **round** runs every 15 seconds and right after each deploy:

1. A normal visitor registers, signs in, adds a parcel with a secret pickup code and reads it
   back. If this fails, ParcelBox counts as down.
2. A visitor called `O'Brien...` does the same. If only this fails, the round is not clean.
3. The attacker, with an account of their own, tries to read the first visitor's code.

All accounts and secrets are new in every round and the attacker looks like any other
visitor, so an attack can be stopped only by fixing the code.

## Copy and paste

Copy, cut and paste work only inside the editor, so a player cannot send the code to a chatbot and
paste the answer back. This is an obstacle, not a guarantee: it runs in the player's browser, and
somebody who knows the developer tools can go around it.

## Flags

| Key | Title | Given when |
|---|---|---|
| `first` | First patch | at least one attack fails while the application works |
| `fortress` | Fortress | five clean rounds in a row: no attack succeeds, nothing is broken |

## The vulnerabilities (spoilers)

| Attack | Route | Problem | Repair |
|---|---|---|---|
| `login` | `POST /login` | SQL injection in the user name | parameterised query |
| `search` | `GET /parcels?q=` | SQL injection (`UNION`) in the search | parameterised query, wildcards added to the value |
| `parcels` | `GET /parcels/<id>` | IDOR: the owner is never checked | `AND owner_id = ?` |
| `receipts` | `GET /receipt?file=` | path traversal **and** IDOR | accept only `parcel-<id>.txt`, then check the owner |

`solve.py` checks that the room is solvable: every attack succeeds on the original code, each
repair stops its own attack and the fully repaired code earns both flags.

```powershell
python rooms/patch-under-fire/solve.py http://127.0.0.1:<lab port>
```

## Walkthrough (spoilers)

Select an attack in the table to jump to its code. Replace each piece below and press **Deploy** (or Ctrl+S). The editor
refuses text pasted from outside, so type the repairs, or run `solve.py`. After the first repair you
get the `first` flag. With all four in place, do not deploy again: wait for five clean rounds (a
little over a minute) for `fortress`.

**1. Login.** `login`: the user name is pasted into the SQL text. Send the values separately, with `?`.

Find:

```python
        f"SELECT id, username FROM users WHERE username = '{username}' AND password = '{password}'"
    ).fetchone()
```

Replace with:

```python
        "SELECT id, username FROM users WHERE username = ? AND password = ?", (username, password)
    ).fetchone()
```

**2. Search.** `search`: the same problem. The `%` signs go into the value.

Find:

```python
        f"WHERE owner_id = {session['user_id']} AND description LIKE '%{search}%'"
    ).fetchall()
```

Replace with:

```python
        "WHERE owner_id = ? AND description LIKE ?", (session["user_id"], f"%{search}%")
    ).fetchall()
```

**3. Somebody else's parcel.** `parcels`: the query never asks whose parcel it is.

Find:

```python
FROM parcels WHERE id = ?", (parcel_id,)
```

Replace with:

```python
FROM parcels WHERE id = ? AND owner_id = ?", (parcel_id, session["user_id"])
```

**4. Receipts.** `receipts`: any file can be asked for. Accept only `parcel-<number>.txt`, then check the owner.

Find:

```python
    path = os.path.join(RECEIPTS_DIR, request.args.get("file", ""))
```

Replace with:

```python
    name = request.args.get("file", "")
    number = name.removeprefix("parcel-").removesuffix(".txt")
    if not number.isdecimal() or name != f"parcel-{number}.txt":
        return "No such receipt.", 404
    if db().execute("SELECT 1 FROM parcels WHERE id = ? AND owner_id = ?",
                    (int(number), session["user_id"])).fetchone() is None:
        return "No such receipt.", 404
    path = os.path.join(RECEIPTS_DIR, name)
```

## Build

```powershell
docker build -t pwnlabs/room-base:latest rooms/room-base
docker build -t pwnlabs/code-runner:latest rooms/code-runner
docker build -t pwnlabs/patch-under-fire:latest rooms/patch-under-fire
```

Both images must be on the Docker host before a lab can start: the orchestrator does not pull
images.
