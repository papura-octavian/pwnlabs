# room-base

The base image of the rooms that have a pwnlabs page. It holds what those pages share, so that a
room contains only its own code and text. It is not a room itself: there is no `room.json`.

| File | What it gives |
|---|---|
| `static/room.css` | colours, fonts and controls, the same as in the client (`client/src/styles.scss`), dark and light |
| `static/room.js` | `ask()` (requests with a time limit and readable errors), `askInTurn()` (the same for answers with a pause between two tries: one that comes too early waits and is sent by itself), `showFlags()` (the bar at the bottom of the window), `copyButton()` |
| `static/editor.js` | `codeEditor()`: Python and YARA colours, search, suggestions, several cursors, Ctrl+S. With `onPasteRefused` the clipboard works only inside the editor |
| `/static/vendor` (made by the build) | [CodeMirror 5](https://codemirror.net/5/) and the IBM Plex fonts, from npm |

Everything is served by the room itself, so a page works on a network without internet.

A lab is often opened by IP address over plain http. Browsers switch off `navigator.clipboard`
there, and can refuse it elsewhere, so `copyButton()` has a second way of copying.

## Use it in a room

```dockerfile
FROM pwnlabs/room-base:latest
COPY app.py ./
COPY templates ./templates
```

```html
<link rel="stylesheet" href="/static/room.css">
<!-- the last element before the scripts: it stays at the bottom of the window -->
<dl id="flags" class="flags" aria-label="Flags" aria-live="polite">
  <div data-flag="main"><dt>Title</dt><dd>What the player has to do.</dd></div>
</dl>
<script src="/static/room.js"></script>
<script>showFlags({ main: "pwnlabs{...}" });</script>
```

## Build

```powershell
docker build -t pwnlabs/room-base:latest rooms/room-base
```

`rooms/build-all.ps1` does this too. The rooms that use it are in [pwnlabs-rooms](https://github.com/papura-octavian/pwnlabs-rooms).
