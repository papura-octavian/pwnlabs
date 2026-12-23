"""Builds a small FAT12 disk image (a 360 KB floppy) in memory, with deleted files that are still there."""
import struct
from datetime import datetime

SECTOR, SECTORS, CLUSTER = 512, 720, 1024
FAT_AT, FAT_SECTORS, ROOT_AT, ROOT_ENTRIES, DATA_AT = 1, 2, 5, 112, 12
CLUSTERS = (SECTORS - DATA_AT) // 2  # numbered from 2


class Disk:
    def __init__(self, label: str):
        self.image = bytearray(SECTORS * SECTOR)
        self.image[:62] = struct.pack("<3s8sHBHBHHBHHHIIBBBI11s8s", b"\xeb\x3c\x90", b"PWNLABS ", SECTOR, 2, 1, 2, ROOT_ENTRIES, SECTORS,
                                      0xFD, FAT_SECTORS, 9, 2, 0, 0, 0, 0, 0x29, 0x1990_0412, label.upper().encode().ljust(11)[:11], b"FAT12   ")
        self.image[510:512] = b"\x55\xaa"
        self.fat = [0xFFD, 0xFFF] + [0] * CLUSTERS
        self.next, self.entries = 2, 0
        self._entry(label.upper().encode().ljust(11)[:11], 0x08, datetime(2026, 1, 5, 9), 0, 0)

    def skip(self, clusters: int) -> None:
        """Leaves empty clusters before the next file."""
        self.next += clusters

    def add(self, name: str, data: bytes, when: datetime, deleted: bool = False, at: int | None = None) -> range:
        """Writes a file and returns its clusters. A deleted one loses the first letter of its name and its chain;
        `at` puts a file over clusters that were used before."""
        first = self.next if at is None else at
        used = range(first, first + max(1, -(-len(data) // CLUSTER)))
        if used.stop > CLUSTERS + 2:
            raise ValueError("The disk is full.")
        start = self.offset(first)
        self.image[start:start + len(data)] = data
        if not deleted:
            for cluster in used:
                self.fat[cluster] = cluster + 1 if cluster + 1 < used.stop else 0xFFF
        base, _, extension = name.upper().partition(".")
        raw = base.encode().ljust(8)[:8] + extension.encode().ljust(3)[:3]
        self._entry((b"\xe5" + raw[1:]) if deleted else raw, 0x20, when, first, len(data))
        self.next = max(self.next, used.stop)
        return used

    @staticmethod
    def offset(cluster: int) -> int:
        return DATA_AT * SECTOR + (cluster - 2) * CLUSTER

    def cluster(self, number: int) -> bytes:
        return bytes(self.image[self.offset(number):self.offset(number) + CLUSTER])

    def _entry(self, name: bytes, kind: int, when: datetime, first: int, size: int) -> None:
        time = when.hour << 11 | when.minute << 5 | when.second // 2
        date = (when.year - 1980) << 9 | when.month << 5 | when.day
        at = ROOT_AT * SECTOR + self.entries * 32
        self.image[at:at + 32] = struct.pack("<11sB10sHHHI", name, kind, bytes(10), time, date, first, size)
        self.entries += 1

    def bytes(self) -> bytes:
        table = bytearray(FAT_SECTORS * SECTOR)
        for i in range(0, len(self.fat), 2):
            pair = self.fat[i] | (self.fat[i + 1] if i + 1 < len(self.fat) else 0) << 12
            table[i // 2 * 3:i // 2 * 3 + 3] = pair.to_bytes(3, "little")
        for copy in (0, 1):
            at = (FAT_AT + copy * FAT_SECTORS) * SECTOR
            self.image[at:at + len(table)] = table
        return bytes(self.image)
