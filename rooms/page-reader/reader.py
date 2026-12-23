"""POST /visit {"url": ...}: opens the page in Chromium, waits a few seconds and closes it. One visit at a time."""
import json
import subprocess
import threading
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

# The container is the sandbox: it has no rights, no internet and only the room next to it.
# /dev/shm has 64 MB; /tmp has 16, too little for a browser profile.
BROWSER = ["chromium-headless-shell", "--no-sandbox", "--disable-gpu", "--no-first-run", "--disable-extensions",
           "--disable-background-networking", "--user-data-dir=/dev/shm/profile", "--disk-cache-size=1",
           "--timeout=6000", "--dump-dom"]
one_at_a_time = threading.Lock()


class Reader(BaseHTTPRequestHandler):
    def do_POST(self):
        url = json.loads(self.rfile.read(int(self.headers["Content-Length"])))["url"]
        problem = None
        with one_at_a_time:
            try:
                done = subprocess.run([*BROWSER, url], capture_output=True, text=True, timeout=40)
                if done.returncode:
                    problem = done.stderr[-500:]
            except subprocess.TimeoutExpired:
                problem = "The page took too long."
        if problem:
            print(problem, flush=True)
        body = json.dumps({"ok": problem is None}).encode()
        self.send_response(200)
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def log_message(self, *args):
        pass


ThreadingHTTPServer(("0.0.0.0", 9000), Reader).serve_forever()
