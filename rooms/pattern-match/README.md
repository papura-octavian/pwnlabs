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

## Walkthrough (spoilers)

A `.prn` file is a print job: binary data, so a text editor shows gibberish. That is normal.
Unzip `samples.zip` and open a Linux terminal in the folder with `magpie`, `cuckoo` and `clean`.

**1. Magpie: text that all four files share.** `strings` prints the readable text of a file;
`-e l` finds text stored with a zero byte after every letter.

```bash
for f in magpie/*.prn; do { strings -n 6 "$f"; strings -n 6 -e l "$f"; } | sort -u; done |
  sort | uniq -c | grep '^ *4 '
```

`PRNTJOB` is the header of every file, and an ordinary word such as `duplex` can be there by chance.
The clues are the `Global\...` name and the `/.../gate.php` address. Each of them is also in one clean file:

```bash
strings clean/*.prn | grep -E 'Global|gate\.php'
```

So the rule needs both, in both kinds of text. Use your own values and write `\` as `\\`:

```
rule Magpie {
    strings:
        $a = "/abcde/gate.php" ascii wide
        $b = "Global\\abcdefghij" ascii wide
    condition:
        $a and $b
}
```

**2. Cuckoo: bytes that all four files share.** There is no text, only a block in the last 64 bytes:

```bash
for f in cuckoo/*.prn; do tail -c 64 "$f" | xxd -p -c 64; done
```

Four bytes are the same in every file, then 3 to 6 change, then three are the same again. This
script finds them and prints the rule:

```bash
python3 - <<'EOF'
from pathlib import Path

ends = [f.read_bytes()[-64:] for f in sorted(Path("cuckoo").glob("*.prn"))]

def shared(size):
    parts = [ends[0][i:i + size] for i in range(65 - size)]
    return [p for p in parts if all(p in e for e in ends)]

head = shared(4)[0]
tail = next(p for p in shared(3) if p not in head)
gaps = [e.index(tail) - e.index(head) - 4 for e in ends]
print("rule Cuckoo {\n    strings:\n        $a = { %s [%d-%d] %s }\n    condition:\n        $a\n}"
      % (head.hex(" "), min(gaps), max(gaps), tail.hex(" ")))
EOF
```

## Build

```powershell
docker build -t pwnlabs/pattern-match:latest rooms/pattern-match
```
