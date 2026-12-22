# Pattern Match

A **forensics** room (Easy): the player compares sample files and writes a
[YARA](https://yara.readthedocs.io/) rule for each of two families. The room page includes a
short introduction to YARA.

**There is no malware in this room.** `samples.py` builds files in an invented format out of
random bytes and words; an "infected" file only carries a harmless mark.

## How the room works

- The marks are random and new in every lab, so a copied rule finds nothing.
- The player downloads 16 samples. The rule is also tested on 48 files that are never shown:
  12 of each family and 24 clean ones, many of them made to look suspicious.
- A flag needs every infected file caught and no false alarm. The other family counts as a
  false alarm too.
- `include` is switched off in YARA (it could read files from the container) and a match is
  stopped after 5 seconds.

## Flags and solution (spoilers)

| Key | What identifies the family | Traps |
|---|---|---|
| `magpie` | a mutex name **and** a `/gate.php` path, `ascii wide` | clean files with only one of them; some copies use UTF-16; `campaign=` differs in every file |
| `cuckoo` | `{ 4 fixed bytes [3-6] 3 fixed bytes }` in the last 64 bytes | clean files with only one half, or with the halves too far apart |

`solve.py` finds both rules from the downloaded samples and shows that weaker rules fail:

```powershell
python rooms/pattern-match/solve.py http://127.0.0.1:<lab port>
```

## Build

```powershell
docker build -t pwnlabs/pattern-match:latest rooms/pattern-match
```
