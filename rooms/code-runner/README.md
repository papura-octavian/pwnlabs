# code-runner

Not a room: a **companion container** that runs the code a player writes. A room asks for it
in its `room.json`:

```json
"companions": [{ "name": "target", "image": "pwnlabs/code-runner:latest" }]
```

## Why a separate container

The player's code is ordinary Python, so it can do anything its container can. In the room's
main container it could simply read the flag from the memory or the environment of the room's
own process. Here there is nothing to read: the platform gives a companion **no flags, no
published port and no internet access**, only a private network shared with the main container.

## How it is used

| Port | What | Used by |
|---|---|---|
| 9000 | `POST /deploy` (body: the code) restarts the app; `GET /` returns `{running, output}` | the main container |
| 8000 | the player's `app.py` | the main container |

Every deploy starts from an empty `/tmp/app` folder. The last 60 lines the app printed are
kept, so the room can show a traceback to the player.

## Build

```powershell
docker build -t pwnlabs/code-runner:latest rooms/code-runner
```
