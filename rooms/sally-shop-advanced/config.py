import os

# App configuration. In a real app this file would also hold the database
# credentials; here the database is a local SQLite file, so only its path and
# the Flask secret live here. An attacker who lands a shell reads this file to
# learn where the database is.
SECRET_KEY = os.environ.get("SECRET_KEY", "dev-secret-change-me")

# The platform runs the room with a read-only root filesystem; /tmp is the only
# writable path, so the database is created there at startup.
DB_PATH = "/tmp/shop.db"
