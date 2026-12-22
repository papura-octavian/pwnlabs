// Shared by every room page. Text from a server, a player or a model is always added as text,
// never as HTML.
const $ = id => document.getElementById(id);

function el(tag, className, text) {
  const element = document.createElement(tag);
  if (className) element.className = className;
  if (text !== undefined) element.textContent = text;
  return element;
}

// ---- talking to the room ----

/** GET, or POST when there is a body. Throws an Error with a message that can be shown. */
async function ask(path, body, seconds = 15) {
  const options = body === undefined ? {} : { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(body) };
  let response;
  try {
    response = await fetch(path, { ...options, signal: AbortSignal.timeout(seconds * 1000) });
  } catch {
    throw new Error("The lab did not answer. Try again; if it keeps happening, check that the lab is still running.");
  }
  const answer = await response.json().catch(() => ({}));
  if (!response.ok) throw new Error(answer.error ?? `The lab answered with an error (${response.status}).`);
  return answer;
}

// ---- copying ----

async function copyText(text) {
  // navigator.clipboard exists only on https and localhost; a lab is often opened by its IP address.
  if (navigator.clipboard && window.isSecureContext) return navigator.clipboard.writeText(text);
  const area = el("textarea");
  area.value = text;
  area.style.cssText = "position:fixed;opacity:0";
  document.body.append(area);
  area.select();
  const copied = document.execCommand("copy");
  area.remove();
  if (!copied) throw new Error("copy refused");
}

function copyButton(text, name) {
  const button = el("button", "quiet copy", "Copy");
  button.type = "button";
  button.setAttribute("aria-label", `Copy ${name}`);
  button.onclick = async () => {
    try { await copyText(text); button.textContent = "Copied"; } catch { button.textContent = "Press Ctrl+C"; }
    setTimeout(() => { button.textContent = "Copy"; }, 1600);
  };
  return button;
}

// <div class="command"><code>...</code></div> gets a Copy button.
for (const box of document.querySelectorAll(".command")) box.append(copyButton(box.textContent.trim(), "the command"));

// ---- flags ----

/** Shows the flags in <dl id="flags">. A flag that is already there is not touched, so it stays selected. */
function showFlags(flags) {
  for (const [key, value] of Object.entries(flags)) {
    const place = document.querySelector(`#flags [data-flag="${key}"]`);
    if (!place || place.dataset.found) continue;
    place.dataset.found = "yes";
    const row = el("dd", "found");
    row.append(el("code", "", value), copyButton(value, "the flag"));
    place.append(row);
  }
}
