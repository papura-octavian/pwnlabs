# Pattern Match

A **forensics** room (Easy): the player compares sample files and writes a
[YARA](https://yara.readthedocs.io/) rule for each of two families. The room page includes a
short introduction to YARA.

**There is no malware in this room.** `samples.py` builds files in an invented format out of
random bytes and words; an "infected" file only carries a harmless mark.

## How the room works

- The marks are random and new in every lab, so a copied rule finds nothing.
- The player downloads 16 samples, with `compare.py` and a `README.txt` (folder `kit`). The rule is also tested on 48 files that are never shown:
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
Unzip `samples.zip` and open a terminal in the folder `samples`. `README.txt` in there explains the
files to somebody who has never done this.

**1. Magpie: text that all four files share.**

```
python compare.py text magpie
```

`PRNTJOB` is the header of every file, and an ordinary word such as `duplex` can be there by chance.
The clues are the `Global\...` name and the `/.../gate.php` address. Each of them is also in one
clean file, so the rule needs both, and one copy stores them wide. Use your own values and write
`\` as `\\`:

```
rule Magpie {
    strings:
        $a = "/abcde/gate.php" ascii wide
        $b = "Global\\abcdefghij" ascii wide
    condition:
        $a and $b
}
```

**2. Cuckoo: bytes that all four files share.**

```
python compare.py end cuckoo
```

Every file has the same two groups in brackets: four bytes, then 3 to 6 that change, then three.
With your own bytes:

```
rule Cuckoo {
    strings:
        $a = { 62 DC F9 0B [3-6] A8 87 E3 }
    condition:
        $a
}
```

On Linux, `strings`, `strings -e l` (wide text) and `tail -c 64 file | xxd` show the same things.

## Build

```powershell
docker build -t pwnlabs/room-base:latest rooms/room-base
docker build -t pwnlabs/pattern-match:latest rooms/pattern-match
```
