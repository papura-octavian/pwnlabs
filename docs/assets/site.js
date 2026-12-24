// pwnlabs docs: the shared page shell.
// - builds the sidebar from assets/nav.js (pages) and from the <section id> blocks of the current page
// - language (EN/RO) and theme (auto/light/dark) switches
// - "previous / next" links at the bottom of every page
// - source links: <a data-src="server/src/...">  -> link to the file on GitHub
//                  <a data-src="pwnlabs-rooms/rooms/..."> -> the same, in the repository of the rooms
// - code blocks:  <pre data-file="server/src/...">  -> header with the file path and a copy button
{
  const cfg = window.PWNLABS_DOCS;
  const root = document.documentElement;
  const load = (k) => { try { return localStorage.getItem(k); } catch { return null; } };
  const save = (k, v) => { try { localStorage.setItem(k, v); } catch { /* ignore */ } };
  const both = (o) => `<span lang="en">${o.en}</span><span lang="ro">${o.ro}</span>`;
  const srcUrl = (path) => {
    const [file, line] = path.split('#');
    const other = 'pwnlabs-rooms/';
    const [repo, inside] = file.startsWith(other) ? [cfg.roomsRepo, file.slice(other.length)] : [cfg.repo, file];
    return `${repo}/blob/${cfg.branch}/${inside}${line ? '#' + line : ''}`;
  };

  // ---------- Current page ----------
  const here = location.pathname.split('/').pop() || 'index.html';
  const allPages = cfg.groups.flatMap(g => g.pages);
  const index = Math.max(0, allPages.findIndex(p => p.file === here));

  // ---------- Sidebar ----------
  const sections = [...document.querySelectorAll('main section[id]')];
  const sectionLabel = (s) => {
    const short = s.dataset.nav; // optional short label: data-nav="English|Romana"
    if (short) { const [en, ro] = short.split('|'); return both({ en, ro: ro || en }); }
    return s.querySelector('h2')?.innerHTML ?? s.id;
  };
  const side = document.getElementById('side');
  if (side) {
    side.innerHTML = `
      <div class="side-in">
        <div class="side-top">
          <a class="brand" href="index.html"><img src="assets/favicon.svg" alt="">pwnlabs <span class="soft">docs</span></a>
          <button type="button" class="menu-btn" aria-expanded="false" aria-controls="side-body">${both({ en: 'Menu', ro: 'Meniu' })}</button>
        </div>
        <div class="side-body" id="side-body">
          <div class="switches">
            <div class="seg langs" role="group" aria-label="Language / Limba">
              <button type="button" data-lang="en">EN</button>
              <button type="button" data-lang="ro">RO</button>
            </div>
            <div class="seg themes" role="group" aria-label="Theme / Tema">
              <button type="button" data-theme-choice="auto">Auto</button>
              <button type="button" data-theme-choice="light">${both({ en: 'Light', ro: 'Luminos' })}</button>
              <button type="button" data-theme-choice="dark">${both({ en: 'Dark', ro: 'Intunecat' })}</button>
            </div>
          </div>
          <nav class="nav" aria-label="Pages">
            ${cfg.groups.map(g => `
              <div class="nav-group">
                <div class="nav-title">${both(g)}</div>
                ${g.pages.map(p => p.file === allPages[index].file
                  ? `<a class="nav-page on" href="${p.file}" aria-current="page">${both(p)}</a>
                     <div class="toc" id="toc">${sections.map(s => `<a href="#${s.id}">${sectionLabel(s)}</a>`).join('')}</div>`
                  : `<a class="nav-page" href="${p.file}">${both(p)}</a>`).join('')}
              </div>`).join('')}
          </nav>
        </div>
      </div>`;

    const btn = side.querySelector('.menu-btn');
    btn.addEventListener('click', () => {
      const open = side.classList.toggle('open');
      btn.setAttribute('aria-expanded', String(open));
    });
    side.querySelectorAll('.toc a').forEach(a => a.addEventListener('click', () => {
      side.classList.remove('open');
      btn.setAttribute('aria-expanded', 'false');
    }));
  }

  // ---------- Language ----------
  const setLang = (lang) => {
    root.dataset.lang = lang;
    root.lang = lang;
    for (const b of document.querySelectorAll('.langs button')) b.setAttribute('aria-pressed', String(b.dataset.lang === lang));
    save('pwnlabs-docs-lang', lang);
  };
  setLang(root.dataset.lang || 'en');
  for (const b of document.querySelectorAll('.langs button')) b.addEventListener('click', () => setLang(b.dataset.lang));

  // ---------- Theme: auto follows the system, light/dark are fixed ----------
  const setTheme = (choice) => {
    if (choice === 'light' || choice === 'dark') root.dataset.theme = choice;
    else delete root.dataset.theme;
    for (const b of document.querySelectorAll('.themes button')) b.setAttribute('aria-pressed', String(b.dataset.themeChoice === choice));
    save('pwnlabs-docs-theme', choice);
  };
  setTheme(load('pwnlabs-docs-theme') || 'auto');
  for (const b of document.querySelectorAll('.themes button')) b.addEventListener('click', () => setTheme(b.dataset.themeChoice));

  // ---------- Highlight the section being read ----------
  const tocLinks = [...document.querySelectorAll('#toc a')];
  if (tocLinks.length) {
    const observer = new IntersectionObserver(entries => {
      for (const e of entries) {
        if (!e.isIntersecting) continue;
        for (const a of tocLinks) a.classList.toggle('on', a.getAttribute('href') === '#' + e.target.id);
      }
    }, { rootMargin: '-15% 0px -75% 0px' });
    sections.forEach(s => observer.observe(s));
  }

  // ---------- Previous / next ----------
  const pager = document.getElementById('pager');
  if (pager) {
    const prev = allPages[index - 1], next = allPages[index + 1];
    pager.innerHTML =
      (prev ? `<a class="prev" href="${prev.file}"><span class="soft">${both({ en: 'Previous', ro: 'Inapoi' })}</span>${both(prev)}</a>` : '<span></span>') +
      (next ? `<a class="next" href="${next.file}"><span class="soft">${both({ en: 'Next', ro: 'Inainte' })}</span>${both(next)}</a>` : '<span></span>');
  }

  // ---------- Footer: which commit the page describes ----------
  const stamp = document.getElementById('stamp');
  if (stamp) {
    const s = cfg.snapshot;
    stamp.innerHTML = `<span lang="en">Checked against commit <code>${s.commit}</code>, ${s.date.en}.</span>` +
                      `<span lang="ro">Verificat pe commit-ul <code>${s.commit}</code>, ${s.date.ro}.</span>`;
  }

  // ---------- Source links ----------
  for (const a of document.querySelectorAll('a[data-src]')) {
    a.href = srcUrl(a.dataset.src);
    a.target = '_blank';
    a.rel = 'noopener';
    a.classList.add('src');
    if (!a.textContent.trim()) a.textContent = a.dataset.src.split('#')[0].split('/').filter(Boolean).pop();
    a.title = a.dataset.src;
  }

  // ---------- Code blocks: file header + copy button ----------
  for (const pre of document.querySelectorAll('pre')) {
    const wrap = document.createElement('div');
    wrap.className = 'code';
    pre.replaceWith(wrap);
    const head = document.createElement('div');
    head.className = 'code-h';
    const file = pre.dataset.file;
    head.innerHTML = file
      ? `<a href="${srcUrl(file)}" target="_blank" rel="noopener" title="${file}">${file.split('#')[0]}</a>`
      : `<span>${pre.dataset.label || ''}</span>`;
    const copy = document.createElement('button');
    copy.type = 'button';
    copy.innerHTML = both({ en: 'Copy', ro: 'Copiaza' });
    copy.addEventListener('click', async () => {
      try {
        await navigator.clipboard.writeText(pre.innerText);
        copy.innerHTML = both({ en: 'Copied', ro: 'Copiat' });
        setTimeout(() => (copy.innerHTML = both({ en: 'Copy', ro: 'Copiaza' })), 1500);
      } catch { /* clipboard blocked */ }
    });
    head.appendChild(copy);
    wrap.append(head, pre);
  }
}
