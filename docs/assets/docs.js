// pwnlabs docs: language and theme switches, navigation built from the sections, database diagram.
// To add a section: copy a <section id="..."> block in index.html. The menu picks it up.
// To change the database diagram: edit SCHEMA and RELATIONS below.
{
  // ---------- Saved choices (may be blocked, e.g. in private windows) ----------
  const load = (k) => { try { return localStorage.getItem(k); } catch { return null; } };
  const save = (k, v) => { try { localStorage.setItem(k, v); } catch { /* ignore */ } };
  const root = document.documentElement;

  // ---------- Language ----------
  const LANG_KEY = 'pwnlabs-docs-lang';
  const browser = (navigator.language || 'en').toLowerCase().startsWith('ro') ? 'ro' : 'en';
  const setLang = (lang) => {
    root.dataset.lang = lang;
    root.lang = lang;
    for (const b of document.querySelectorAll('.langs button')) {
      b.setAttribute('aria-pressed', String(b.dataset.lang === lang));
    }
    save(LANG_KEY, lang);
  };
  setLang(load(LANG_KEY) || browser);
  for (const b of document.querySelectorAll('.langs button')) {
    b.addEventListener('click', () => setLang(b.dataset.lang));
  }

  // ---------- Theme: auto follows the system, light/dark are fixed ----------
  const THEME_KEY = 'pwnlabs-docs-theme';
  const setTheme = (choice) => {
    if (choice === 'light' || choice === 'dark') root.dataset.theme = choice;
    else delete root.dataset.theme;
    for (const b of document.querySelectorAll('.themes button')) {
      b.setAttribute('aria-pressed', String(b.dataset.themeChoice === choice));
    }
    save(THEME_KEY, choice);
  };
  setTheme(load(THEME_KEY) || 'auto');
  for (const b of document.querySelectorAll('.themes button')) {
    b.addEventListener('click', () => setTheme(b.dataset.themeChoice));
  }

  // ---------- Navigation: one link per <section id> with an <h2> ----------
  const toc = document.getElementById('toc');
  const sections = [...document.querySelectorAll('main section[id]')];
  toc.innerHTML = sections.map(s => {
    const h2 = s.querySelector('h2');
    const short = s.dataset.nav;            // optional short label: data-nav="EN|RO"
    const label = short
      ? `<span lang="en">${short.split('|')[0]}</span><span lang="ro">${short.split('|')[1]}</span>`
      : h2.innerHTML;
    return `<a href="#${s.id}">${label}</a>`;
  }).join('');
  const links = [...toc.querySelectorAll('a')];
  const navObserver = new IntersectionObserver(entries => {
    for (const e of entries) {
      if (!e.isIntersecting) continue;
      for (const a of links) a.classList.toggle('on', a.getAttribute('href') === '#' + e.target.id);
    }
  }, { rootMargin: '-20% 0px -70% 0px' });
  sections.forEach(s => navObserver.observe(s));

  // ---------- Database diagram ----------
  // pk = primary key, fk = foreign key, u = unique, n = nullable
  const SCHEMA = {
    Users: { x: 30, y: 20, cols: [
      ['Id', 'uuid', 'pk'], ['Username', 'varchar(16)'], ['NormalizedUsername', 'varchar(16)', 'u'],
      ['Email', 'varchar(254)', 'u'], ['PasswordHash', 'text'], ['Role', 'varchar(16)'],
      ['EmailConfirmed', 'boolean'], ['CreatedAt', 'timestamptz'], ['LastLoginAt', 'timestamptz', 'n']] },
    RefreshTokens: { x: 30, y: 280, cols: [
      ['Id', 'uuid', 'pk'], ['UserId', 'uuid', 'fk'], ['TokenHash', 'varchar(64)', 'u'],
      ['ExpiresAt', 'timestamptz'], ['CreatedAt', 'timestamptz'], ['RevokedAt', 'timestamptz', 'n']] },
    LabInstances: { x: 360, y: 20, cols: [
      ['Id', 'uuid', 'pk'], ['UserId', 'uuid', 'fk'], ['RoomId', 'uuid', 'fk'], ['ContainerId', 'varchar(64)', 'u'],
      ['Image', 'varchar(256)'], ['HostPort', 'integer'], ['Status', 'varchar(16)'],
      ['CreatedAt', 'timestamptz'], ['ExpiresAt', 'timestamptz'], ['StoppedAt', 'timestamptz', 'n']] },
    Rooms: { x: 690, y: 20, cols: [
      ['Id', 'uuid', 'pk'], ['Slug', 'varchar(64)', 'u'], ['Title', 'varchar(128)'], ['Description', 'varchar(4000)'],
      ['Category', 'varchar(16)'], ['Difficulty', 'varchar(16)'], ['Points', 'integer'], ['Image', 'varchar(256)'],
      ['ContainerPort', 'integer'], ['IsPublished', 'boolean'], ['CreatedAt', 'timestamptz']] }
  };
  const W = 280, HEAD = 32, ROW = 20;
  const rowY = (t, c) => SCHEMA[t].y + HEAD + ROW * SCHEMA[t].cols.findIndex(x => x[0] === c) + ROW / 2 + 3;
  const t = (x, y, s, cls = '', anchor = 'start', size = 12.5) =>
    `<text x="${x}" y="${y}" class="${cls}" text-anchor="${anchor}" font-size="${size}">${s}</text>`;

  const erd = document.getElementById('erd');
  if (erd) {
    let out = '<defs><marker id="er-ar" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="7" markerHeight="7" orient="auto-start-reverse"><path d="M0 0L10 5L0 10z" fill="var(--accent)"/></marker></defs>';
    for (const [name, tb] of Object.entries(SCHEMA)) {
      const h = HEAD + ROW * tb.cols.length + 8;
      out += `<rect x="${tb.x}" y="${tb.y}" width="${W}" height="${h}" rx="8" class="box"/>`;
      out += `<line x1="${tb.x}" x2="${tb.x + W}" y1="${tb.y + HEAD}" y2="${tb.y + HEAD}" stroke="var(--line)"/>`;
      out += t(tb.x + 12, tb.y + 21, name, '', 'start', 14).replace('<text', '<text font-weight="600"');
      tb.cols.forEach((c, i) => {
        const y = tb.y + HEAD + ROW * i + 15;
        const key = c[2] === 'pk' ? 'PK' : c[2] === 'fk' ? 'FK' : '';
        const nameCls = c[2] === 'fk' ? 'a' : '';
        out += t(tb.x + 12, y, c[0], nameCls).replace('<text', c[2] === 'pk' || c[2] === 'fk' ? '<text font-weight="600"' : '<text');
        const extra = c[2] === 'u' ? ' unique' : c[2] === 'n' ? ' null' : '';
        out += t(tb.x + W - 12, y, (key ? key + ' ' : '') + c[1] + extra, 's mono', 'end', 11);
      });
    }
    const uId = rowY('Users', 'Id'), lU = rowY('LabInstances', 'UserId'), lR = rowY('LabInstances', 'RoomId');
    const rId = rowY('Rooms', 'Id'), tU = rowY('RefreshTokens', 'UserId');
    // RELATIONS: each one = a path from the foreign key to the primary key it points at
    out += `<path class="ln-a" d="M360 ${lU}H335V${uId}H312" marker-end="url(#er-ar)"/>`;
    out += `<path class="ln-a" d="M640 ${lR}H665V${rId}H688" marker-end="url(#er-ar)"/>`;
    out += `<path class="ln-a" d="M30 ${tU}H14V${uId}H28" marker-end="url(#er-ar)"/>`;
    out += t(316, uId - 7, '1') + t(355, lU - 7, 'N', '', 'end') + t(335, lR + 30, 'cascade', 's', 'middle', 11);
    out += t(684, rId - 7, '1', '', 'end') + t(645, lR - 7, 'N') + t(665, lR + 30, 'restrict', 's', 'middle', 11);
    out += t(4, uId - 8, '1') + t(4, tU - 8, 'N') + t(38, 266, 'cascade', 's', 'start', 11);
    erd.innerHTML = out;
  }
}
