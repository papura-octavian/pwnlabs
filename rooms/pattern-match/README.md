# Pattern Match

A **forensics** room (Easy): the player compares sample files and writes a
[YARA](https://yara.readthedocs.io/) rule for each of two families. The room page includes a
short introduction to YARA.

**There is no malware in this room.** `samples.py` builds files in an invented format out of
random bytes and words; an "infected" file only carries a harmless mark.

## How the room works

- The marks are random and new in every lab, so a copied rule finds nothing.
- The player downloads 16 samples and a `README.txt` (folder `kit`) that explains the files and
  names some useful Linux commands. The rule is also tested on 48 files that are never shown:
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
Unzip `samples.zip` and open a Linux terminal (Kali or WSL) in the folder `samples`.

**1. Magpie: text that all four files share.** One copy stores it wide, and there it is the only text:

```bash
strings -e l magpie/magpie-4.prn
```

Check that the other copies have it too, and see which clean files do:

```bash
grep -al "gate.php" */*
```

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

```bash
tail -c 64 cuckoo/cuckoo-1.prn | xxd -p -c 64
```

Do the same for the other three and put the lines under each other. All of them have the same four
bytes, then 3 to 6 that change, then the same three. With your own bytes:

```
rule Cuckoo {
    strings:
        $a = { 62 DC F9 0B [3-6] A8 87 E3 }
    condition:
        $a
}
```

## Build

```powershell
docker build -t pwnlabs/room-base:latest rooms/room-base
docker build -t pwnlabs/pattern-match:latest rooms/pattern-match
```
