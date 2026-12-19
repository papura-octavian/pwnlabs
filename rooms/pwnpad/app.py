import os
import re
import secrets

from flask import Flask, render_template_string, request, send_file

# The flag is injected by the platform as PWNLABS_FLAG_MAIN (the room declares one flag,
# key "main", in room.json), one value per lab. pop() removes it from os.environ, so any
# process the app starts does not inherit it. Outside the platform it falls back to a
# placeholder so the room runs locally.
FLAG = os.environ.pop("PWNLABS_FLAG_MAIN", "pwnlabs{local_test_flag}")

# The user name the player must build a key for. It is new every time the container
# starts, so a key that works in one lab does not work in another.
NAME = "operator-" + secrets.token_hex(2)

# The program players download (built from pwnpad.c in the Dockerfile).
BINARY_PATH = "/app/pwnpad"

KEY_PATTERN = re.compile(r"PWN-([0-9A-Fa-f]{4})-([0-9A-Fa-f]{4})-([0-9A-Fa-f]{4})")

app = Flask(__name__)


def rotl16(x: int, n: int) -> int:
    """Rotate a 16-bit number left, like rotl16 in pwnpad.c."""
    return ((x << n) | (x >> (16 - n))) & 0xFFFF


def is_valid_key(name: str, key: str) -> bool:
    """The same three rules as check_license in pwnpad.c (keep them in sync).

    Every value is masked with 0xFFFF because the C code works on 16-bit numbers,
    which wrap around, while Python integers never overflow.
    """
    match = KEY_PATTERN.fullmatch(key)
    if not match:
        return False
    a, b, c = (int(group, 16) for group in match.groups())
    data = name.encode()

    if (a ^ 0x1337) != sum(data) & 0xFFFF:
        return False
    if rotl16(b, 3) != (len(data) * 0x101 + data[0]) & 0xFFFF:
        return False
    return (a + b + c) & 0xFFFF == 0xBEEF


PAGE = """<!doctype html>
<html lang="en">
<head>
  <meta charset="utf-8">
  <meta name="viewport" content="width=device-width, initial-scale=1">
  <title>PwnPad Pro - Activation</title>
  <style>
    body { font-family: system-ui, sans-serif; background: #f2f4f8; color: #1f2430;
           display: flex; justify-content: center; padding: 48px 16px; }
    .card { background: #fff; max-width: 460px; width: 100%; padding: 28px 32px;
            border-radius: 12px; box-shadow: 0 6px 24px rgba(0,0,0,.08); }
    h1 { margin: 0 0 4px; font-size: 24px; }
    .tag { color: #2f5bd3; font-weight: 600; letter-spacing: .5px;
           text-transform: uppercase; font-size: 12px; }
    .name { font-family: monospace; font-size: 18px; padding: 8px 12px; background: #eef2fb;
            border-radius: 8px; display: inline-block; }
    label { display: block; margin: 16px 0 4px; font-size: 14px; }
    input { width: 100%; padding: 10px; border: 1px solid #ccc; border-radius: 8px;
            box-sizing: border-box; font-family: monospace; }
    button { margin-top: 20px; width: 100%; padding: 11px; border: 0; border-radius: 8px;
             background: #2f5bd3; color: #fff; font-size: 15px; cursor: pointer; }
    .error { margin-top: 16px; color: #b00; font-size: 14px; }
    .flag { margin-top: 16px; padding: 12px; background: #f3fff3; border: 1px solid #bde5bd;
            border-radius: 8px; font-family: monospace; word-break: break-all; }
    a { color: #2f5bd3; }
  </style>
</head>
<body>
  <div class="card">
    <p class="tag">PwnPad Pro</p>
    <h1>Activate your copy</h1>
    <p>Your copy of PwnPad Pro is registered to:</p>
    <p class="name">{{ name }}</p>
    <p>Download the program: <a href="/download">pwnpad</a> (Linux x86-64).
       It checks a license key for a user name, offline.</p>
    {% if flag %}
      <p>License activated. Here is your unlock code:</p>
      <div class="flag">{{ flag }}</div>
    {% else %}
      <form method="post" action="/activate">
        <label for="key">License key</label>
        <input id="key" name="key" placeholder="PWN-XXXX-XXXX-XXXX" autocomplete="off" autofocus>
        <button type="submit">Activate</button>
      </form>
      {% if error %}<p class="error">{{ error }}</p>{% endif %}
    {% endif %}
  </div>
</body>
</html>"""


@app.get("/")
def home():
    return render_template_string(PAGE, name=NAME, flag=None, error=None)


@app.get("/download")
def download():
    return send_file(BINARY_PATH, as_attachment=True, download_name="pwnpad")


@app.post("/activate")
def activate():
    key = request.form.get("key", "").strip()
    if is_valid_key(NAME, key):
        return render_template_string(PAGE, name=NAME, flag=FLAG, error=None)
    page = render_template_string(PAGE, name=NAME, flag=None, error="This license key is not valid.")
    return page, 403


if __name__ == "__main__":
    app.run(host="0.0.0.0", port=8351)
