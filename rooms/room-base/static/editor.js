// The code editor of the rooms. Needs vendor/codemirror.js and room.js.

CodeMirror.defineSimpleMode("yara", {
  start: [
    { regex: /\/\/.*/, token: "comment" },
    { regex: /\/\*/, token: "comment", next: "comment" },
    { regex: /"(?:[^\\"]|\\.)*"?/, token: "string" },
    { regex: /\{(?=\s*[0-9A-Fa-f?]{2}[\s}])/, token: "number", next: "hex" },
    { regex: /(?:rule|meta|strings|condition|and|or|not|any|all|of|them|at|in|filesize|for|nocase|wide|ascii|fullword|private|global)\b/, token: "keyword" },
    { regex: /(?:true|false)\b/, token: "atom" },
    { regex: /[$#@!]\w*/, token: "def" },
    { regex: /\b\d+(?:KB|MB)?\b/, token: "number" },
    { regex: /\{/, indent: true }, { regex: /\}/, dedent: true }, { regex: /\w+/, token: "variable" },
  ],
  comment: [{ regex: /.*?\*\//, token: "comment", next: "start" }, { regex: /.*/, token: "comment" }],
  hex: [{ regex: /[^}]*\}/, token: "number", next: "start" }, { regex: /.*/, token: "number" }],
  meta: { lineComment: "//" },
});

function suggest(editor) {
  const words = CodeMirror.hint.anyword(editor, { word: /[A-Za-z_]\w*/, range: 1000 });
  const typed = editor.getRange(words.from, words.to);
  const known = editor.getOption("mode") === "python" ? CodeMirror.helpers.hintWords.python : [];
  const list = [...new Set([...words.list, ...known])].filter(w => w !== typed && w.startsWith(typed)).sort().slice(0, 12);
  // Nothing is offered for a finished word, so Enter still means a new line.
  return { ...words, list: words.list.length && known.includes(typed) ? [] : list };
}

/** Copy, cut and paste work inside the editor only: code neither leaves it nor comes in from outside.
 *  This runs in the player's browser, so it is an obstacle, not a guarantee. */
function keepClipboardInside(editor, onRefused) {
  const MARK = "This editor does not share its code.";
  let copied = "", wholeLine = false;
  const take = event => {
    event.preventDefault();
    wholeLine = !editor.somethingSelected();
    copied = wholeLine ? editor.getLine(editor.getCursor().line) + "\n" : editor.getSelection();
    event.clipboardData.setData("text/plain", MARK);
  };
  editor.on("copy", (_, event) => take(event));
  editor.on("cut", (_, event) => { take(event); if (wholeLine) editor.execCommand("deleteLine"); else editor.replaceSelection(""); });
  editor.on("paste", (_, event) => {
    event.preventDefault();
    if (!copied || event.clipboardData.getData("text/plain").trim() !== MARK) { onRefused(); return; }
    if (wholeLine) editor.replaceRange(copied, CodeMirror.Pos(editor.getCursor().line, 0));
    else editor.replaceSelection(copied);
  });
  editor.setOption("dragDrop", false);
  editor.getWrapperElement().addEventListener("drop", event => { event.preventDefault(); onRefused(); }, true);
}

/** Turns a <textarea> into a code editor. Options: file, mode, run (Ctrl+S), check (async, returns problems),
 *  onPasteRefused (when given, the clipboard works only inside the editor). */
function codeEditor(area, { file, mode, run, runLabel, check, onPasteRefused }) {
  const box = el("div", "editor"), top = el("div", "editor-top"), status = el("div", "editor-status");
  const name = el("span", "file", file), changed = el("span", "", ""), problem = el("span", "problem"), place = el("span", "place");
  problem.setAttribute("role", "status");
  top.append(name, changed);
  status.append(problem, place);
  area.before(box);
  box.append(top, area, status);

  const label = area.getAttribute("aria-label") ?? file;
  const editor = CodeMirror.fromTextArea(area, {
    mode, theme: "room", keyMap: "sublime", lineNumbers: true, indentUnit: 4, tabSize: 4, indentWithTabs: false,
    matchBrackets: true, autoCloseBrackets: true, styleActiveLine: true, foldGutter: true, screenReaderLabel: label,
    gutters: ["CodeMirror-lint-markers", "CodeMirror-linenumbers", "CodeMirror-foldgutter"],
    lint: check ? { async: true, delay: 500, getAnnotations: async (text, done) => {
      let problems = [];
      try { problems = await check(text); } catch { /* the check is a help, not a requirement */ }
      problem.textContent = problems.length ? `Line ${problems[0].line}: ${problems[0].message}` : "";
      done(problems.map(p => ({ message: p.message, severity: "error",
        from: CodeMirror.Pos(p.line - 1, Math.max(0, p.column - 1)), to: CodeMirror.Pos(p.line - 1, p.column) })));
    } } : false,
    extraKeys: {
      Tab: e => e.somethingSelected() ? e.indentSelection("add") : e.execCommand("insertSoftTab"),
      "Shift-Tab": "indentLess",
      "Ctrl-S": () => run(), "Cmd-S": () => run(),
      "Ctrl-Space": e => e.showHint({ hint: suggest, completeSingle: false }),
      "Alt-F": "findPersistent",
    },
  });

  if (onPasteRefused) keepClipboardInside(editor, onPasteRefused);

  let clean = editor.changeGeneration();
  const showState = () => { changed.textContent = editor.isClean(clean) ? "" : `Changed. Ctrl+S to ${runLabel}.`; };
  const showPlace = () => { const c = editor.getCursor(); place.textContent = `Line ${c.line + 1}, column ${c.ch + 1}`; };
  editor.on("change", showState);
  editor.on("cursorActivity", showPlace);
  editor.on("inputRead", (e, change) => {
    if (e.state.completionActive || !/^\w$/.test(change.text[0])) return;
    const token = e.getTokenAt(e.getCursor());
    if (/comment|string/.test(token.type ?? "") || token.string.trim().length < 2) return;
    e.showHint({ hint: suggest, completeSingle: false });
  });
  editor.markSaved = () => { clean = editor.changeGeneration(true); showState(); };
  editor.isSaved = () => editor.isClean(clean);
  showPlace();
  return editor;
}
