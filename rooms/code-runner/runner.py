"""Runs the player's code for the rooms where a player repairs an application.

The room's main container sends the code to POST /deploy and this program (re)starts it as
`python app.py`, listening on port 8000. The container knows nothing worth stealing: no
flags, no published port, no internet access.
"""
import json
import os
import shutil
import signal
import subprocess
import sys
import threading
from collections import deque
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

CONTROL_PORT = 9000
APP_DIR = "/tmp/app"
MAX_CODE_BYTES = 200_000

lock = threading.Lock()
process: subprocess.Popen | None = None
output: deque[str] = deque(maxlen=60)


def read_output(proc: subprocess.Popen, lines: deque[str]) -> None:
    """Keep the last lines the app printed (this is where tracebacks end up)."""
    for line in proc.stdout:
        lines.append(line.rstrip()[:300])


def stop() -> None:
    global process
    if process is None:
        return
    try:
        # The app has its own process group, so its children are stopped too.
        os.killpg(process.pid, signal.SIGKILL)
    except ProcessLookupError:
        pass
    process.wait()
    process = None


def deploy(code: str) -> None:
    global process, output
    with lock:
        stop()
        # A deploy starts from an empty folder: no database left from the previous version.
        shutil.rmtree(APP_DIR, ignore_errors=True)
        os.makedirs(APP_DIR)
        with open(os.path.join(APP_DIR, "app.py"), "w", encoding="utf-8") as file:
            file.write(code)
        output = deque(maxlen=60)
        process = subprocess.Popen(
            [sys.executable, "app.py"],
            cwd=APP_DIR,
            stdout=subprocess.PIPE,
            stderr=subprocess.STDOUT,
            text=True,
            errors="replace",
            start_new_session=True,
        )
        threading.Thread(target=read_output, args=(process, output), daemon=True).start()


class Handler(BaseHTTPRequestHandler):
    def reply(self, status: int, body: dict) -> None:
        data = json.dumps(body).encode()
        self.send_response(status)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(data)))
        self.end_headers()
        self.wfile.write(data)

    def do_GET(self) -> None:
        running = process is not None and process.poll() is None
        self.reply(200, {"running": running, "output": list(output)})

    def do_POST(self) -> None:
        length = int(self.headers.get("Content-Length", 0))
        if self.path != "/deploy" or not 0 < length <= MAX_CODE_BYTES:
            self.reply(400, {"error": "bad request"})
            return
        deploy(self.rfile.read(length).decode("utf-8", "replace"))
        self.reply(200, {"ok": True})

    def log_message(self, *args) -> None:
        pass


if __name__ == "__main__":
    ThreadingHTTPServer(("0.0.0.0", CONTROL_PORT), Handler).serve_forever()
