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

/** Turns a <textarea> into a code editor. Options: file, mode, run (Ctrl+S), check (async, returns problems). */
function codeEditor(area, { file, mode, run, runLabel, check }) {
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
