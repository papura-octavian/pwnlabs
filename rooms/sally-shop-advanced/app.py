import os
import sqlite3
import subprocess

import bcrypt
from flask import (
    Flask,
    request,
    session,
    redirect,
    url_for,
    render_template_string,
    send_from_directory,
    abort,
)

import config

# The real flag is injected by the platform as an environment variable, one
# value per lab. We read it once into memory and remove it from the environment
# so that a reverse shell cannot simply run `env` to read it: the flag is only
# revealed by the premium page, after the account has been flipped to premium in
# the database. Outside the platform it falls back to a placeholder.
FLAG = os.environ.pop("PWNLABS_FLAG", "pwnlabs{local_test_flag}")

PORT = 8350
DB_PATH = config.DB_PATH

# The "leaked" git repository, copied into the image and served as static files.
GIT_DIR = "/app/webroot/.git"

app = Flask(__name__)
app.secret_key = config.SECRET_KEY


# --------------------------------------------------------------- database ---
SEED = [
    # username, password, role, is_premium
    ("evilTwin", "kali1234", "user", 0),   # your account; creds are in the brief
    # Matches db/seed.sql in the leaked .git history: the admin account is premium.
    ("admin", "sunshine", "admin", 1),     # password is a rockyou word (crackable)
]


def hash_pw(plain):
    return bcrypt.hashpw(plain.encode(), bcrypt.gensalt()).decode()


def db():
    conn = sqlite3.connect(DB_PATH)
    conn.row_factory = sqlite3.Row
    return conn


def init_db():
    """Create a fresh shop database every time the container starts."""
    conn = db()
    conn.execute("DROP TABLE IF EXISTS users")
    conn.execute(
        """CREATE TABLE users (
            id INTEGER PRIMARY KEY,
            username TEXT UNIQUE,
            password_hash TEXT,
            role TEXT,
            is_premium INTEGER
        )"""
    )
    for username, password, role, premium in SEED:
        conn.execute(
            "INSERT INTO users (username, password_hash, role, is_premium) "
            "VALUES (?, ?, ?, ?)",
            (username, hash_pw(password), role, premium),
        )
    conn.commit()
    conn.close()


def current_user():
    name = session.get("user")
    if not name:
        return None
    conn = db()
    row = conn.execute("SELECT * FROM users WHERE username = ?", (name,)).fetchone()
    conn.close()
    return row


# -------------------------------------------------------------- the shop ----
# Static catalogue shown on the home page (no user input, just presentation).
PRODUCTS = [
    ("candle", "Lavender Dreams", "Hand-poured soy candle, 40h burn.", "$18", False),
    ("soap", "Sea Salt Bar", "Cold-pressed with Atlantic sea salt.", "$9", False),
    ("candle", "Vanilla Bean", "Warm vanilla with a cotton wick.", "$16", False),
    ("soap", "Charcoal Detox", "Activated charcoal cleansing bar.", "$11", False),
    ("candle", "Citrus Grove", "Bergamot and sweet orange.", "$18", False),
    ("star", "Midnight Reserve", "Members-only seasonal drop.", "Premium", True),
]

THUMBS = {"candle": "&#128367;", "soap": "&#129532;", "star": "&#10024;"}


# -------------------------------------------------------------- templates ---
BASE = """<!doctype html>
<html lang="en">
<head>
  <meta charset="utf-8">
  <meta name="viewport" content="width=device-width, initial-scale=1">
  <title>Sally's Shop</title>
  <style>
    :root { --bg:#0f1218; --surface:#171c26; --line:#2b3240; --ink:#e7ecf3;
            --muted:#9aa6b6; --accent:#5b8def; }
    * { box-sizing: border-box; }
    body { margin: 0; font-family: system-ui, sans-serif; background: var(--bg);
           color: var(--ink); }
    header { display: flex; align-items: center; justify-content: space-between;
             padding: 16px 28px; border-bottom: 1px solid var(--line);
             background: var(--surface); }
    .brand { font-weight: 700; font-size: 18px; }
    .brand span { color: var(--accent); }
    nav a { color: var(--ink); text-decoration: none; margin-left: 18px;
            font-size: 14px; }
    nav a:hover { color: var(--accent); }
    main { max-width: 920px; margin: 0 auto; padding: 32px 24px 64px; }
    .tag { color: var(--accent); font-weight: 600; letter-spacing: .5px;
           text-transform: uppercase; font-size: 12px; margin: 0; }
    h1 { margin: 6px 0 8px; font-size: 28px; }
    .muted { color: var(--muted); }
    .hero { margin-bottom: 28px; }
    .products { display: grid; gap: 16px;
                grid-template-columns: repeat(auto-fill, minmax(180px, 1fr)); }
    .product { background: var(--surface); border: 1px solid var(--line);
               border-radius: 12px; padding: 18px; }
    .thumb { font-size: 34px; }
    .product h3 { margin: 10px 0 4px; font-size: 16px; }
    .product .blurb { color: var(--muted); font-size: 13px; margin: 0 0 10px; }
    .product .price { font-weight: 700; margin: 0; }
    .badge { display: inline-block; margin-left: 8px; font-size: 11px;
             color: var(--accent); border: 1px solid var(--accent);
             border-radius: 999px; padding: 1px 8px; vertical-align: middle; }
    .card { background: var(--surface); border: 1px solid var(--line);
            border-radius: 12px; padding: 24px 28px; max-width: 440px; }
    label { display: block; margin: 16px 0 4px; font-size: 14px; }
    input, textarea { width: 100%; padding: 10px; border: 1px solid var(--line);
            border-radius: 8px; background: var(--bg); color: var(--ink); }
    button { margin-top: 20px; padding: 11px 18px; border: 0; border-radius: 8px;
             background: var(--accent); color: #fff; font-size: 15px; cursor: pointer; }
    a { color: var(--accent); }
    .error { margin-top: 16px; color: #ff6b6b; font-size: 14px; }
    .flag { margin-top: 16px; padding: 12px; background: #11261a;
            border: 1px solid #1f5137; border-radius: 8px; font-family: monospace;
            word-break: break-all; }
    pre { background: var(--bg); border: 1px solid var(--line); border-radius: 8px;
          padding: 12px; overflow: auto; }
    footer { border-top: 1px solid var(--line); color: var(--muted); font-size: 13px;
             text-align: center; padding: 20px; }
  </style>
</head>
<body>
  <header>
    <div class="brand">Sally's <span>Shop</span></div>
    <nav>{{ nav|safe }}</nav>
  </header>
  <main>{{ body|safe }}</main>
  <footer>Sally's Shop &middot; handmade candles &amp; soaps since 2019</footer>
</body>
</html>"""


def nav_links():
    user = current_user()
    links = ['<a href="/">Home</a>', '<a href="/premium">Premium</a>']
    if user:
        if user["role"] == "admin":
            links.append('<a href="/admin">Admin</a>')
        links.append('<a href="/account">Account</a>')
        links.append('<a href="/logout">Log out</a>')
    else:
        links.append('<a href="/login">Sign in</a>')
    return " ".join(links)


def page(body):
    return render_template_string(BASE, nav=nav_links(), body=body)


# ----------------------------------------------------------------- routes ---
@app.route("/")
def home():
    cards = ""
    for kind, name, blurb, price, premium in PRODUCTS:
        badge = '<span class="badge">Members</span>' if premium else ""
        cards += (
            '<div class="product">'
            '<div class="thumb">%s</div>'
            "<h3>%s%s</h3>"
            '<p class="blurb">%s</p>'
            '<p class="price">%s</p>'
            "</div>" % (THUMBS[kind], name, badge, blurb, price)
        )
    return page(
        """
      <section class="hero">
        <p class="tag">New this month</p>
        <h1>Handmade candles &amp; soaps</h1>
        <p class="muted">Small-batch and hand-poured. Members unlock the monthly
           <b>Premium</b> drop.</p>
      </section>
      <div class="products">%s</div>
    """
        % cards
    )


@app.route("/login", methods=["GET", "POST"])
def login():
    error = ""
    if request.method == "POST":
        username = request.form.get("username", "")
        password = request.form.get("password", "")
        # Parameterised query: this login is NOT injectable (unlike Sally's Shop).
        conn = db()
        row = conn.execute(
            "SELECT * FROM users WHERE username = ?", (username,)
        ).fetchone()
        conn.close()
        if row and bcrypt.checkpw(password.encode(), row["password_hash"].encode()):
            session["user"] = row["username"]
            return redirect(url_for("account"))
        error = '<p class="error">Invalid username or password.</p>'
    return page(
        """
      <div class="card">
        <p class="tag">Staff &amp; members</p>
        <h1>Sign in</h1>
        <form method="post">
          <label>Username</label><input name="username" autofocus>
          <label>Password</label><input name="password" type="password">
          <button type="submit">Sign in</button>
        </form>%s
      </div>
    """
        % error
    )


@app.route("/logout")
def logout():
    session.clear()
    return redirect(url_for("home"))


@app.route("/account")
def account():
    user = current_user()
    if not user:
        return redirect(url_for("login"))
    plan = "Premium" if user["is_premium"] else "Free"
    return page(
        """
      <div class="card">
        <p class="tag">Account</p>
        <h1>Hello, %s</h1>
        <p class="muted">Role: %s &middot; Plan: <b>%s</b></p>
        <p><a href="/premium">Go to the premium area</a></p>
      </div>
    """
        % (user["username"], user["role"], plan)
    )


@app.route("/admin")
def admin():
    user = current_user()
    if not user or user["role"] != "admin":
        abort(403)
    # (Multi-flag later: the "reached the admin panel" flag goes here.)
    return page(
        """
      <div class="card">
        <p class="tag">Admin panel</p>
        <h1>Staff tools</h1>
        <p class="muted">Internal diagnostics are restricted to administrators.</p>
        <p><a href="/admin/diagnostics">Service diagnostics</a></p>
      </div>
    """
    )


@app.route("/admin/diagnostics", methods=["GET", "POST"])
def diagnostics():
    user = current_user()
    if not user or user["role"] != "admin":
        abort(403)
    output = ""
    if request.method == "POST":
        target = request.form.get("target", "")
        # ---- VULNERABLE ON PURPOSE ----
        # The admin-supplied host is pasted straight into a shell command, so an
        # input like `example.com; <command>` runs an extra command on the server.
        result = subprocess.run(
            "nslookup " + target,
            shell=True,
            capture_output=True,
            text=True,
        )
        output = "<pre>%s</pre>" % (result.stdout + result.stderr)
    return page(
        """
      <div class="card">
        <p class="tag">Admin &middot; diagnostics</p>
        <h1>Service connectivity check</h1>
        <form method="post">
          <label>Host to check</label>
          <input name="target" placeholder="example.com" autofocus>
          <button type="submit">Run check</button>
        </form>%s
      </div>
    """
        % output
    )


@app.route("/premium")
def premium():
    user = current_user()
    if not user:
        return redirect(url_for("login"))
    if not user["is_premium"]:
        return page(
            """
          <div class="card">
            <p class="tag">Premium</p>
            <h1>Members only</h1>
            <p class="muted">Your account is on the Free plan. Upgrade to see this
               month's drop.</p>
          </div>
        """
        )
    # The monthly drop is a member reward. Staff accounts are premium (so they can
    # preview the area) but never receive the token: cracking the admin password
    # alone must not skip the shell and database steps of the chain.
    if user["role"] != "user":
        return page(
            """
          <div class="card">
            <p class="tag">Premium</p>
            <h1>Staff preview</h1>
            <p class="muted">Staff accounts don't receive member drops. Drop tokens
               are issued to member accounts only.</p>
          </div>
        """
        )
    return page(
        """
      <div class="card">
        <p class="tag">Premium</p>
        <h1>Welcome to Premium</h1>
        <p>This month's exclusive token:</p>
        <div class="flag">%s</div>
      </div>
    """
        % FLAG
    )


@app.route("/.git/<path:filename>")
def git_leak(filename):
    # Misconfiguration on purpose: the .git directory is served as static files,
    # so the source history (including a committed password hash) can be dumped.
    return send_from_directory(GIT_DIR, filename)


if __name__ == "__main__":
    init_db()
    app.run(host="0.0.0.0", port=PORT, threaded=True)
