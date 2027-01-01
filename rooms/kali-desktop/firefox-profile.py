"""Makes the Firefox profile every student starts with. It runs once, while the image is built, as the user kali.

It starts Firefox, waits until policies.json has installed FoxyProxy, and saves a proxy for Burp in its settings. Firefox
keeps those in a database of its own, so they cannot be written as a file. Setting them with a policy does not work
either: FoxyProxy would then turn itself off each time Firefox stops its background page.
"""
import json
import socket
import subprocess
import sys
import time
from pathlib import Path

PROFILE = Path.home() / ".mozilla/firefox/student"
FOXYPROXY = "foxyproxy@eric.h.jung"
BURP = {
    "active": True, "title": "Burp", "type": "http", "hostname": "127.0.0.1", "port": "8080", "username": "", "password": "",
    "cc": "", "city": "", "color": "#ff6633", "pac": "", "pacString": "", "proxyDNS": True,
    "include": [], "exclude": [], "tabProxy": [],
}
# Off at first: without Burp open, no page would load.
SETTINGS = {"mode": "disable", "data": [BURP]}

SAVE = """
const [id, settings, done] = arguments;
(async () => {
  const { ExtensionStorageIDB } = ChromeUtils.importESModule("resource://gre/modules/ExtensionStorageIDB.sys.mjs");
  const policy = WebExtensionPolicy.getByID(id);
  // FoxyProxy has to run first, so what it does with its settings when it starts comes before ours.
  if (policy?.extension?.backgroundState !== "running") return null;
  const db = await ExtensionStorageIDB.open(ExtensionStorageIDB.getStoragePrincipal(policy.extension));
  await db.set(settings);
  return await db.get(Object.keys(settings));
})().then(done, (error) => done(String(error)));
"""


class Marionette:
    """The remote control of Firefox: messages as JSON, each with its length in front."""

    def __init__(self) -> None:
        self.socket = socket.create_connection(("127.0.0.1", 2828), timeout=30)
        self.reader = self.socket.makefile("rb")
        self.read()

    def read(self):
        length = b""
        while (char := self.reader.read(1)) != b":":
            if not char:
                raise ConnectionError("Firefox closed the connection.")
            length += char
        return json.loads(self.reader.read(int(length)))

    def send(self, command: str, **parameters):
        message = json.dumps([0, 1, command, parameters]).encode()
        self.socket.sendall(str(len(message)).encode() + b":" + message)
        _, _, error, result = self.read()
        if error:
            raise RuntimeError(f"{command}: {error['message']}")
        return result


def connect() -> Marionette:
    for _ in range(40):
        try:
            return Marionette()
        except OSError:
            time.sleep(0.5)
    sys.exit("Firefox did not start.")


# Without its folder, Firefox only says that the profile is missing.
PROFILE.mkdir(parents=True, exist_ok=True)
# The remote control would also save its own preferences for automatic tests, which a student must not get.
(PROFILE / "user.js").write_text('user_pref("remote.prefs.recommended", false);\n')
firefox = subprocess.Popen(["firefox-esr", "--headless", "--marionette", "--remote-allow-system-access", "about:blank"])
browser = connect()
browser.send("WebDriver:NewSession")
browser.send("Marionette:SetContext", value="chrome")
saved = None
for _ in range(60):
    saved = browser.send("WebDriver:ExecuteAsyncScript", script=SAVE, args=[FOXYPROXY, SETTINGS])["value"]
    if saved is not None:
        break
    time.sleep(0.5)
browser.send("Marionette:Quit", flags=["eForceQuit"])
firefox.wait(timeout=60)

if saved != SETTINGS:
    sys.exit(f"FoxyProxy did not keep its settings: {saved}")
# Firefox names the profile after the place it is installed in (installs.ini). If that changes, it makes another one.
if not (PROFILE / "extensions.json").exists():
    sys.exit(f"Firefox did not use {PROFILE}. See installs.ini.")
(PROFILE / "user.js").unlink()
preferences = PROFILE / "prefs.js"
preferences.write_text("".join(line for line in preferences.read_text().splitlines(keepends=True) if '"remote.' not in line))
print("FoxyProxy is ready.")
