"""What every new room starts from: its flags, its page and the check of written answers.

    from kit import Room
    room = Room("Visitor Badge", main=("Staff only", "Get through a door that is not for visitors."))
    app = room.app
"""
import os
import secrets
import socket
import sys
import threading
import time

from flask import Flask, jsonify, request

PREFIX = "PWNLABS_FLAG_"


def _take_flags() -> dict[str, str]:
    """The flags come in environment variables, which every program started by the room could read in /proc.
    So the first thing a room does is to start itself again without them and to hand them over in a pipe."""
    handle = os.environ.pop("ROOM_KIT_PIPE", None)
    if handle is not None:
        with os.fdopen(int(handle)) as pipe:
            return dict(line.rstrip("\n").split("=", 1) for line in pipe)

    flags = {name[len(PREFIX):].lower(): value for name, value in os.environ.items() if name.startswith(PREFIX)}
    if flags and hasattr(os, "fork"):
        reader, writer = os.pipe()
        os.set_inheritable(reader, True)
        os.write(writer, "".join(f"{key}={value}\n" for key, value in flags.items()).encode())
        os.close(writer)
        clean = {name: value for name, value in os.environ.items() if not name.startswith(PREFIX)}
        os.execve(sys.executable, [sys.executable, *sys.orig_argv[1:]], {**clean, "ROOM_KIT_PIPE": str(reader)})
    return flags


_FLAGS = _take_flags()


def too_soon(seconds_left: float):
    """The answer to a try that came too early. It was not looked at, so it must not read like a wrong one."""
    wait = int(seconds_left) + 1
    return jsonify(error=f"Too soon after your last try, so this one was not checked. Send it again in {wait} s.", wait=wait), 429


def flag(key: str) -> str:
    """The value of a flag. The second one is used when the room runs outside the platform."""
    return _FLAGS.get(key, f"pwnlabs{{local_{key}}}")


def _sort_out(connection: socket.socket, web_port: int, raw) -> None:
    with connection:
        # A browser speaks first. Somebody with netcat may wait for the room to say something.
        connection.settimeout(1)
        try:
            first = connection.recv(4, socket.MSG_PEEK)
        except (TimeoutError, OSError):
            first = b"wait"
        connection.settimeout(None)
        if first in (b"GET ", b"POST", b"HEAD", b"OPTI", b"PUT ", b"DELE", b"PATC"):
            relay(connection, "127.0.0.1", web_port)
        elif first:
            raw(connection)


def relay(connection: socket.socket, host: str, port: int) -> None:
    """Passes bytes both ways until one side stops."""
    try:
        other = socket.create_connection((host, port), 5)
    except OSError:
        return
    other.settimeout(None)

    def pump(source: socket.socket, target: socket.socket) -> None:
        try:
            while data := source.recv(65536):
                target.sendall(data)
            target.shutdown(socket.SHUT_WR)
        except OSError:
            pass

    with other:
        back = threading.Thread(target=pump, args=(other, connection), daemon=True)
        back.start()
        pump(connection, other)
        back.join()


class Room:
    def __init__(self, title: str, **flags: tuple[str, str]):
        """Each flag is key=(title, goal); both are shown in the bar at the bottom of the page."""
        self.title, self.flags = title, flags
        self.found: dict[str, str] = {}
        self.app = Flask("app", root_path=os.getcwd())
        self.app.secret_key = secrets.token_hex(32)
        self.app.config["MAX_CONTENT_LENGTH"] = 2_000_000
        self.app.context_processor(lambda: {"room": self})
        self.app.get("/api/flags")(lambda: jsonify(self.found))
        self._lock = threading.Lock()

    def give(self, key: str) -> str:
        """The player earned this flag: it stays in the bar from now on."""
        self.found[key] = flag(key)
        return self.found[key]

    def answers(self, expected: dict[str, list[str | tuple[str, ...]]], wait: int = 5, clean=lambda text: text.strip().lower()) -> None:
        """Adds POST /api/answer for <form data-answer="key">: every field right gives that flag.
        A field with more than one right answer has a tuple of them. After a wrong try the same question
        waits `wait` seconds, which keeps anyone from trying them all."""
        right = {key: [{clean(a) for a in ([field] if isinstance(field, str) else field)} for field in fields] for key, fields in expected.items()}
        next_try = dict.fromkeys(expected, 0.0)

        @self.app.post("/api/answer")
        def answer():
            body = request.get_json(silent=True)
            key = body.get("key") if isinstance(body, dict) else None
            given = body.get("answers") if isinstance(body, dict) else None
            if key not in expected or not isinstance(given, list) or not all(isinstance(a, str) for a in given):
                return jsonify(error="Send a key and a list of answers."), 400
            with self._lock:
                left = next_try[key] - time.monotonic()
                if left > 0:
                    return too_soon(left)
                correct = len(given) == len(right[key]) and all(clean(a) in good for a, good in zip(given, right[key]))
                if not correct:
                    next_try[key] = time.monotonic() + wait
            if not correct:
                return jsonify(correct=False, message="Not right." if len(given) == 1 else "At least one of these answers is wrong.")
            return jsonify(correct=True, flags={key: self.give(key)})

    def run(self, port: int = 8080, raw=None) -> None:
        """`raw(connection)` gets every connection that does not speak HTTP. A lab publishes one port, so a
        room that is also used with netcat or ssh has both on the same one."""
        if raw is None:
            self.app.run(host="0.0.0.0", port=port, threaded=True)
            return
        threading.Thread(target=self.app.run, kwargs={"host": "127.0.0.1", "port": port + 1, "threaded": True}, daemon=True).start()
        with socket.create_server(("0.0.0.0", port), backlog=64) as server:
            while True:
                connection, _ = server.accept()
                threading.Thread(target=_sort_out, args=(connection, port + 1, raw), daemon=True).start()
