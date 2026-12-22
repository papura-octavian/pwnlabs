"""Shows what the files of a folder have in common.

    python compare.py text magpie    readable text that is in every file
    python compare.py end cuckoo     the last 64 bytes, shared parts in [brackets]
"""
import re
import sys
from pathlib import Path


def read(folder):
    files = {path.stem: path.read_bytes() for path in sorted((Path(__file__).parent / folder).glob("*.prn"))}
    if not files:
        sys.exit(f"There are no .prn files in the folder {folder!r}.")
    return files


def texts(data):
    """Returns the plain texts and the wide ones (a zero byte after every letter)."""
    plain = {t.decode("ascii") for t in re.findall(rb"[ -~]{6,}", data)}
    wide = {t.decode("utf-16-le") for t in re.findall(rb"(?:[ -~]\x00){6,}", data)}
    return plain, wide


def show_text(folder):
    files = {name: texts(data) for name, data in read(folder).items()}
    clean = [plain | wide for plain, wide in map(texts, read("clean").values())]
    shared = set.intersection(*(plain | wide for plain, wide in files.values()))
    print(f"Text in all {len(files)} files of {folder}:\n")
    for text in sorted(shared):
        count = sum(any(text in other for other in found) for found in clean)
        print(f"  {text:<28} in {count} of {len(clean)} clean files")
        stored_wide = [name for name, (plain, _) in files.items() if text not in plain]
        if stored_wide:
            print(f"  {'':<28} stored wide in {', '.join(stored_wide)}")


def show_end(folder):
    ends = {name: data[-64:] for name, data in read(folder).items()}
    first = next(iter(ends.values()))
    shared = [first[i:i + 3] for i in range(62) if all(first[i:i + 3] in end for end in ends.values())]
    print(f"The last 64 bytes of the files in {folder}:")
    for name, end in ends.items():
        marked = set()
        for part in shared:
            at = end.index(part)
            marked.update(range(at, at + 3))
        line = ""
        for i, byte in enumerate(end):
            opens = i in marked and i - 1 not in marked
            closes = i in marked and i + 1 not in marked
            line += f"{'[' if opens else ''}{byte:02X}{']' if closes else ''} "
        print(f"\n{name}\n{line}")


if __name__ == "__main__":
    if len(sys.argv) != 3 or sys.argv[1] not in ("text", "end"):
        sys.exit(__doc__)
    {"text": show_text, "end": show_end}[sys.argv[1]](sys.argv[2])
