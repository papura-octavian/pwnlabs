import os
from flask import Flask

app = Flask(__name__)
PORT = 8350

@app.route("/")
def home():
    return "<h1>Sally's Shop</h1><p>Premium coming soon.</p>"

# Aici vei adauga, la pasii urmatori:
#   init_db()  -> tabela users cu bcrypt (player + admin)
#   /login, /logout, /account, /admin, /admin/diagnostics, /premium
#   servirea statica a /.git (partea de recon)

if __name__ == "__main__":
    app.run(host="0.0.0.0", port=PORT)
