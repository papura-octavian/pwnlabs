"""Cold Trail: two log files of a break-in and the questions an investigator has to answer."""
import os
import secrets
import threading
import time

from flask import Flask, Response, jsonify, render_template, request

from incident import Incident

FLAGS = {
    "entry": os.environ.pop("PWNLABS_FLAG_ENTRY", "pwnlabs{local_entry}"),
    "loot": os.environ.pop("PWNLABS_FLAG_LOOT", "pwnlabs{local_loot}"),
    "backdoor": os.environ.pop("PWNLABS_FLAG_BACKDOOR", "pwnlabs{local_backdoor}"),
}
QUESTIONS = [
    {
        "key": "entry", "title": "The way in", "goal": "Who broke in, and with which file.",
        "help": [
            "The shop lets customers download proofs with /download?file=... A visitor who writes ../ in "
            "that name climbs out of the folder and can reach files that are not meant for them.",
            "Many visitors try things. Look at the status code to see who was given something.",
        ],
        "command": 'grep "/download" access.log',
        "fields": [
            ("Which address broke in?", "192.0.2.10"),
            ("Which file did they get? Write its path without the ../ parts.", "folder/file.ext"),
        ],
    },
    {
        "key": "loot", "title": "What they took", "goal": "Whose account they used, and which data they copied.",
        "help": [
            "Follow the address you found through the whole of access.log. Staff export data with /admin/export.",
            "The name of the account is only in app.log. Match the two logs by the time of the sign-in, but "
            "first compare their clocks.",
        ],
        "command": "",
        "fields": [
            ("Whose staff account did they use?", "user name"),
            ("Which table did they copy?", "table name"),
        ],
    },
    {
        "key": "backdoor", "title": "What they left behind", "goal": "The file they planted, and where it called.",
        "help": [
            "Staff upload pictures. Find the upload that is not one, then see what was asked of that file "
            "later in the day.",
            "Its orders are written in Base64, which is not encryption. This turns it back into text:",
        ],
        "command": 'echo "aGVsbG8gdGhlcmU=" | base64 -d',
        "fields": [
            ("What is the name of the file they planted?", "file.ext"),
            ("That file was told to download a program. From which host?", "www.host.example"),
        ],
    },
]
# Seconds between two answers, so nobody can try every IP address in the log.
COOLDOWN = 5

incident = Incident(secrets.token_hex(16))
LOGS = {"access.log": incident.access_log(), "app.log": incident.app_log()}
ANSWERS = incident.answers()

app = Flask(__name__)
app.config["MAX_CONTENT_LENGTH"] = 10_000
lock = threading.Lock()
last_try = 0.0
found: dict[str, str] = {}


def clean(text: str) -> str:
    return text.strip().strip("/").lower()


@app.get("/")
def home():
    return render_template("index.html", questions=QUESTIONS, found=found, lines={k: v.count("\n") for k, v in LOGS.items()})


@app.get("/logs/<name>")
def download(name: str):
    if name not in LOGS:
        return "No such log.", 404
    return Response(LOGS[name], mimetype="text/plain",
                    headers={"Content-Disposition": f'attachment; filename="{name}"'})


@app.post("/api/answer")
def answer():
    global last_try
    body = request.get_json(silent=True)
    key = body.get("key") if isinstance(body, dict) else None
    given = body.get("answers") if isinstance(body, dict) else None
    if key not in ANSWERS or not isinstance(given, list) or not all(isinstance(a, str) for a in given):
        return jsonify(error="Send a key and a list of answers."), 400
    with lock:
        wait = last_try + COOLDOWN - time.monotonic()
        if wait > 0:
            return jsonify(error=f"Think it over. You can answer again in {int(wait) + 1} s."), 429
        last_try = time.monotonic()
    if [clean(a) for a in given] != [clean(a) for a in ANSWERS[key]]:
        return jsonify(correct=False, message="At least one of these answers is wrong.")
    found[key] = FLAGS[key]
    return jsonify(correct=True, flag=FLAGS[key])


if __name__ == "__main__":
    app.run(host="0.0.0.0", port=8355, threaded=True)
