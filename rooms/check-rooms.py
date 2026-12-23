"""Starts rooms with the limits of a real lab, runs their solve.py and looks for every flag.

    python rooms/check-rooms.py                     every room that has a solve.py
    python rooms/check-rooms.py ticket-1042 ...     only some
    python rooms/check-rooms.py --open ticket-1042  leaves one running and prints its address

Nothing here uses the platform: only Docker, the images of the rooms and pwnlabs/solver-base.
"""
import json
import pathlib
import secrets
import subprocess
import sys
import time
from concurrent.futures import ThreadPoolExecutor

ROOMS = pathlib.Path(__file__).parent
LIMITS = ("--read-only --tmpfs /tmp:size=16m --memory 128m --memory-swap 128m --cpus 0.5 --pids-limit 100 "
          "--cap-drop ALL --security-opt no-new-privileges --sysctl net.ipv4.ip_forward=0").split()
AI = ["-e", "PWNLABS_AI_URL=http://host.docker.internal:11434", "-e", "PWNLABS_AI_MODEL=qwen3.5:9b"]


def docker(*args: str, check: bool = True, **options) -> str:
    done = subprocess.run(["docker", *args], capture_output=True, text=True, encoding="utf-8", errors="replace", **options)
    if check and done.returncode:
        raise RuntimeError(done.stderr.strip()[-600:])
    return done.stdout + ("" if check else done.stderr)


class Copy:
    """One running copy of a room, with its companions and networks."""

    def __init__(self, slug: str, publish: bool = False):
        self.manifest = json.loads((ROOMS / slug / "room.json").read_text(encoding="utf-8"))
        self.name = f"roomcheck-{slug}-{secrets.token_hex(3)}"
        self.port, self.publish = self.manifest["containerPort"], publish
        self.flags = {f["key"]: f"pwnlabs{{{secrets.token_hex(16)}}}" for f in self.manifest["flags"]}
        if self.manifest.get("players", 1) == 2:
            self.flags = {f"p{n}_{key}": f"pwnlabs{{{secrets.token_hex(16)}}}" for n in (1, 2) for key in self.flags}
        self.containers: list[str] = []
        self.networks: list[str] = []

    def start(self) -> None:
        companions = self.manifest.get("companions", [])
        outside = self.publish or self.manifest.get("usesAi")
        self._network(self.name, internal=not outside)
        for companion in companions:
            self._network(f"{self.name}-{companion['name']}")

        def behind(name):
            return [c for c in companions if c.get("behind") == name]

        def create(container, image, network, alias, keys, front, extra=()):
            flags = [part for key in keys for part in ("-e", f"PWNLABS_FLAG_{key.upper()}={self.flags[key]}")]
            docker("create", "--name", container, "--network", network, "--network-alias", alias, *LIMITS, *flags, *extra, image)
            self.containers.append(container)
            for following in behind(front):
                docker("network", "connect", "--alias", alias, f"{self.name}-{following['name']}", container)

        given = {key for c in companions for key in c.get("flags", [])}
        for c in companions:
            create(f"{self.name}-{c['name']}", c["image"], f"{self.name}-{c['name']}", c["name"], c.get("flags", []), c["name"],
                   ("-e", f"PWNLABS_COMPANION={c['name']}",
                    *(["--memory", f"{c['memoryMb']}m", "--memory-swap", f"{c['memoryMb']}m"] if "memoryMb" in c else [])))
        extra = [*(AI if self.manifest.get("usesAi") else []), *(["-p", f"127.0.0.1::{self.port}"] if self.publish else [])]
        if self.manifest.get("players", 1) == 2:
            extra += ["-e", "PREPARE_SECONDS=3"]
        create(self.name, self.manifest["image"], self.name, "room", [k for k in self.flags if k not in given], None, extra)
        docker("start", *self.containers)

    def _network(self, name: str, internal: bool = True) -> None:
        docker("network", "create", *(["--internal"] if internal else []), name)
        self.networks.append(name)

    def wait_ready(self, seconds: int = 45) -> None:
        """Waits, on the room's own network, until the room answers on its port."""
        probe = ("import socket,sys,time\n"
                 "end=time.time()+float(sys.argv[2])\n"
                 "while time.time()<end:\n"
                 "    try:\n"
                 "        socket.create_connection(('room',int(sys.argv[1])),2).close(); sys.exit(0)\n"
                 "    except OSError: time.sleep(0.5)\n"
                 "sys.exit('the room never answered on port '+sys.argv[1])\n")
        done = subprocess.run(
            ["docker", "run", "--rm", "--network", self.name, "--entrypoint", "python", "pwnlabs/solver-base:latest",
             "-c", probe, str(self.port), str(seconds)], capture_output=True, text=True, timeout=seconds + 15)
        if done.returncode:
            raise RuntimeError(done.stderr.strip() or "the room did not start")

    def solve(self) -> str:
        self.wait_ready()
        script = (ROOMS / self.manifest["slug"] / "solve.py").read_bytes()
        done = subprocess.run(
            ["docker", "run", "--rm", "-i", "--network", self.name, "--entrypoint", "python", "pwnlabs/solver-base:latest",
             "-c", "import sys; sys.argv = ['solve.py', sys.argv[1]]; exec(compile(sys.stdin.buffer.read(), 'solve.py', 'exec'))",
             f"http://room:{self.port}"], input=script, capture_output=True, timeout=600)
        return (done.stdout + done.stderr).decode("utf-8", "replace")

    def logs(self) -> str:
        return "\n".join(f"[{c}]\n{docker('logs', '--tail', '15', c, check=False)}" for c in self.containers)

    def remove(self) -> None:
        if self.containers:
            docker("rm", "-f", *self.containers, check=False)
        for network in self.networks:
            docker("network", "rm", network, check=False)


def check(slug: str) -> bool:
    copy, started = Copy(slug), time.time()
    try:
        copy.start()
        output = copy.solve()
        missing = [key for key, value in copy.flags.items() if value not in output]
        if len(missing) == 1 and missing[0] in ("p1_win", "p2_win"):
            missing = []  # only one of two players can win a duel
        print(f"{'ok     ' if not missing else 'FAILED '} {slug} ({time.time() - started:.0f} s)", flush=True)
        if missing:
            print(f"  missing: {', '.join(missing)}\n{output[-1800:]}\n{copy.logs()[-1800:]}", flush=True)
        return not missing
    except Exception as error:
        print(f"FAILED  {slug}: {error}\n{copy.logs()[-1500:]}", flush=True)
        return False
    finally:
        copy.remove()


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    if sys.argv[1:2] == ["--open"]:
        for slug in sys.argv[2:]:
            copy = Copy(slug, publish=True)
            copy.start()
            print(slug, "http://" + docker("port", copy.name, str(copy.port)).split()[0], copy.name)
        sys.exit()
    slugs = sys.argv[1:] or [f.parent.name for f in sorted(ROOMS.glob("*/room.json")) if (f.parent / "solve.py").exists()]
    # Rooms with a model share one GPU, so run those a few at a time; the rest can go five at a time.
    def uses_ai(slug): return json.loads((ROOMS / slug / "room.json").read_text(encoding="utf-8")).get("usesAi")
    plain = [s for s in slugs if not uses_ai(s)]
    ai = [s for s in slugs if uses_ai(s)]
    results = []
    with ThreadPoolExecutor(5) as pool:
        results += list(pool.map(check, plain))
    with ThreadPoolExecutor(2) as pool:
        results += list(pool.map(check, ai))
    print(f"{sum(results)} of {len(results)} rooms solved")
    sys.exit(0 if all(results) else 1)
