import os
import sqlite3

from flask import Flask, request, render_template_string

# The flag is injected by the platform as PWNLABS_FLAG_MAIN (the room declares one flag,
# key "main", in room.json), one value per lab.
# Outside the platform it falls back to a placeholder so the room still runs locally.
FLAG = os.environ.get("PWNLABS_FLAG_MAIN", "pwnlabs{local_test_flag}")

# The container's root filesystem is read-only, so the database lives in /tmp,
# which the platform mounts as a small writable tmpfs.
DB_PATH = "/tmp/sally.db"

app = Flask(__name__)


def init_db():
    """Create a fresh shop database every time the container starts."""
    conn = sqlite3.connect(DB_PATH)
    conn.execute("DROP TABLE IF EXISTS users")
    conn.execute(
        "CREATE TABLE users (id INTEGER PRIMARY KEY, username TEXT, password TEXT)"
    )
    # A staff account. The password is strong on purpose: guessing it is not the way in.
    conn.execute(
        "INSERT INTO users (username, password) VALUES (?, ?)",
        ("admin", "S3cr3t-Sally-2026!"),
    )
    conn.commit()
    conn.close()


BASE = """<!doctype html>
<html lang="en">
<head>
  <meta charset="utf-8">
  <meta name="viewport" content="width=device-width, initial-scale=1">
  <title>Sally's Shop</title>
  <style>
    body { font-family: system-ui, sans-serif; background: #faf7f2; color: #2b2b2b;
           display: flex; justify-content: center; padding: 48px 16px; }
    .card { background: #fff; max-width: 420px; width: 100%; padding: 28px 32px;
            border-radius: 12px; box-shadow: 0 6px 24px rgba(0,0,0,.08); }
    h1 { margin: 0 0 4px; font-size: 24px; }
    .tag { color: #a0207a; font-weight: 600; letter-spacing: .5px;
           text-transform: uppercase; font-size: 12px; }
    label { display: block; margin: 16px 0 4px; font-size: 14px; }
    input { width: 100%; padding: 10px; border: 1px solid #ccc; border-radius: 8px;
            box-sizing: border-box; }
    button { margin-top: 20px; width: 100%; padding: 11px; border: 0; border-radius: 8px;
             background: #a0207a; color: #fff; font-size: 15px; cursor: pointer; }
    .error { margin-top: 16px; color: #b00; font-size: 14px; }
    .flag { margin-top: 16px; padding: 12px; background: #f3fff3; border: 1px solid #bde5bd;
            border-radius: 8px; font-family: monospace; word-break: break-all; }
    a { color: #a0207a; }
  </style>
</head>
<body>
  <div class="card">{{ body|safe }}</div>
</body>
</html>"""


@app.route("/")
def home():
    body = """
      <p class="tag">Sally's Shop</p>
      <h1>Handmade candles &amp; soaps</h1>
      <p>Our online store is getting a makeover. Staff can manage the catalogue
         from the <a href="/login">staff login</a>.</p>
    """
    return render_template_string(BASE, body=body)


@app.route("/login", methods=["GET", "POST"])
def login():
    message = ""
    if request.method == "POST":
        username = request.form.get("username", "")
        password = request.form.get("password", "")

        # ---- VULNERABLE ON PURPOSE ----
        # The user's input is pasted straight into the SQL text, so input like
        #     ' OR '1'='1' --
        # changes what the query means instead of being treated as data.
        query = (
            "SELECT username FROM users "
            "WHERE username = '%s' AND password = '%s'" % (username, password)
        )

        conn = sqlite3.connect(DB_PATH)
        try:
            row = conn.execute(query).fetchone()
        except sqlite3.Error:
            row = None
        finally:
            conn.close()

        if row:
            body = """
              <p class="tag">Staff area</p>
              <h1>Welcome back, %s</h1>
              <p>Here is this month's report token:</p>
              <div class="flag">%s</div>
            """ % (row[0], FLAG)
            return render_template_string(BASE, body=body)

        message = '<p class="error">Invalid username or password.</p>'

    body = """
      <p class="tag">Staff login</p>
      <h1>Sign in</h1>
      <form method="post">
        <label>Username</label>
        <input name="username" autofocus>
        <label>Password</label>
        <input name="password" type="password">
        <button type="submit">Sign in</button>
      </form>
      %s
    """ % message
    return render_template_string(BASE, body=body)


if __name__ == "__main__":
    init_db()
    app.run(host="0.0.0.0", port=8349)
