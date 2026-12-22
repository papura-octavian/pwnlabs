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
  // navigator.clipboard exists only on https and localhost, and a lab is often opened by its IP address.
  // Where it exists, the browser can still refuse it. The older way below works in both cases.
  try { await navigator.clipboard.writeText(text); return; } catch { /* go on */ }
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

/** Fills the bar <dl id="flags">. A flag that is already there is not touched, so it stays selected. */
function showFlags(flags) {
  for (const [key, value] of Object.entries(flags)) {
    const cell = document.querySelector(`#flags [data-flag="${key}"]`);
    if (!cell || cell.classList.contains("found")) continue;
    const flag = el("dd"), copy = el("dd");
    flag.append(el("code", "", value));
    copy.append(copyButton(value, `the flag "${cell.querySelector("dt").textContent}"`));
    cell.querySelector("dd").replaceWith(flag, copy);
    cell.classList.add("found");
  }
}
