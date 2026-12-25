// pwnlabs docs: diagrams drawn from data, so they are easy to change.
//
// 1) Sequence diagrams. In a page:
//      <div class="seq"><script type="application/json">
//        { "actors": ["Browser", "Api|Api"],               // "English|Romana" or one name for both
//          "steps": [
//            { "f": 0, "t": 1, "en": "POST /login", "ro": "POST /login" },       // request (solid arrow)
//            { "f": 1, "t": 1, "en": "check password" },                         // f == t: self call
//            { "f": 1, "t": 0, "en": "200 OK", "reply": true },                  // reply (dashed arrow)
//            { "f": 1, "t": 0, "en": "401", "hl": true },                        // highlighted (accent colour)
//            { "note": [0, 1], "en": "a note across actors 0..1" } ] }
//      </script></div>
//    Steps are numbered automatically, so the text can say "step 3".
//
// 2) The database diagram (#erd): edit SCHEMA and the relation paths at the bottom.
{
  const esc = (s) => String(s ?? '').replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');
  const label = (x, y, step, anchor = 'middle', cls = '') => {
    const en = esc(step.en), ro = esc(step.ro ?? step.en);
    const t = (lang, s) => `<text x="${x}" y="${y}" text-anchor="${anchor}" class="${cls}" lang="${lang}" font-size="12.5">${s}</text>`;
    return en === ro ? `<text x="${x}" y="${y}" text-anchor="${anchor}" class="${cls}" font-size="12.5">${en}</text>` : t('en', en) + t('ro', ro);
  };

  // ---------- Sequence diagrams ----------
  let seqId = 0;
  for (const holder of document.querySelectorAll('.seq')) {
    const spec = JSON.parse(holder.querySelector('script').textContent);
    const id = 'sq' + (seqId++);
    const COL = spec.col || 190, BOX = 150, PAD = 90;
    const n = spec.actors.length;
    const W = PAD * 2 + COL * (n - 1);
    const cx = (i) => PAD + i * COL;
    let y = 78, num = 0, body = '';

    for (const s of spec.steps) {
      if (s.note) {
        const [a, b] = s.note;
        const x1 = Math.min(cx(a), cx(b)) - 70, x2 = Math.max(cx(a), cx(b)) + 70;
        body += `<rect x="${x1}" y="${y - 14}" width="${x2 - x1}" height="26" rx="5" class="note-box"/>`;
        body += label((x1 + x2) / 2, y + 4, s, 'middle', 's');
        y += 40;
        continue;
      }
      num++;
      const cls = s.hl ? 'ln-a' : 'ln';
      const marker = s.hl ? `url(#${id}-ara)` : `url(#${id}-ar)`;
      const dash = s.reply ? ' dash' : '';
      const text = { en: `${num}. ${s.en}`, ro: `${num}. ${s.ro ?? s.en}` };
      if (s.f === s.t) {
        const x = cx(s.f);
        body += `<path class="${cls}${dash}" d="M${x} ${y}H${x + 34}V${y + 18}H${x + 3}" marker-end="${marker}"/>`;
        body += label(x + 42, y + 13, text, 'start', s.hl ? 'a' : '');
        y += 46;
      } else {
        const x1 = cx(s.f), x2 = cx(s.t), dir = x2 > x1 ? 1 : -1;
        body += `<path class="${cls}${dash}" d="M${x1} ${y}H${x2 - dir * 3}" marker-end="${marker}"/>`;
        body += label((x1 + x2) / 2, y - 7, text, 'middle', s.hl ? 'a' : '');
        y += 40;
      }
    }

    const H = y + 6;
    let head = `<defs>
      <marker id="${id}-ar" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="7" markerHeight="7" orient="auto-start-reverse"><path d="M0 0L10 5L0 10z" fill="var(--soft)"/></marker>
      <marker id="${id}-ara" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="7" markerHeight="7" orient="auto-start-reverse"><path d="M0 0L10 5L0 10z" fill="var(--accent)"/></marker></defs>`;
    spec.actors.forEach((a, i) => {
      const [en, ro] = a.split('|');
      head += `<line x1="${cx(i)}" x2="${cx(i)}" y1="46" y2="${H}" class="life"/>`;
      head += `<rect x="${cx(i) - BOX / 2}" y="8" width="${BOX}" height="38" rx="7" class="box"/>`;
      head += label(cx(i), 32, { en, ro: ro ?? en }, 'middle', 'actor');
    });

    holder.innerHTML = `<svg viewBox="0 0 ${W} ${H}" style="min-width:${Math.min(W, 140 * n)}px" role="img" aria-label="${esc(spec.aria || 'Sequence diagram')}">${head}${body}</svg>`;
  }

  // ---------- Database diagram ----------
  // pk = primary key, fk = foreign key, u = unique, n = nullable
  const SCHEMA = {
    Users: { x: 30, y: 20, cols: [
      ['Id', 'uuid', 'pk'], ['Username', 'varchar(16)'], ['NormalizedUsername', 'varchar(16)', 'u'],
      ['Email', 'varchar(254)', 'n'], ['PasswordHash', 'text'], ['Role', 'varchar(16)'],
      ['EmailConfirmed', 'boolean'], ['CreatedAt', 'timestamptz'], ['LastLoginAt', 'timestamptz', 'n']] },
    RefreshTokens: { x: 30, y: 280, cols: [
      ['Id', 'uuid', 'pk'], ['UserId', 'uuid', 'fk'], ['TokenHash', 'varchar(64)', 'u'],
      ['ExpiresAt', 'timestamptz'], ['CreatedAt', 'timestamptz'], ['RevokedAt', 'timestamptz', 'n'], ['ReplacedAt', 'timestamptz', 'n']] },
    LabInstances: { x: 360, y: 20, cols: [
      ['Id', 'uuid', 'pk'], ['UserId', 'uuid', 'fk'], ['RoomId', 'uuid', 'fk'], ['ContainerId', 'varchar(64)'],
      ['Image', 'varchar(256)'], ['HostPort', 'integer'], ['Status', 'varchar(16)'],
      ['CreatedAt', 'timestamptz'], ['ExpiresAt', 'timestamptz'], ['StoppedAt', 'timestamptz', 'n']] },
    Rooms: { x: 690, y: 20, cols: [
      ['Id', 'uuid', 'pk'], ['Slug', 'varchar(64)', 'u'], ['Title', 'varchar(128)'], ['Description', 'varchar(4000)'],
      ['Category', 'varchar(16)'], ['Difficulty', 'varchar(16)'], ['Points', 'integer'], ['Image', 'varchar(256)'],
      ['ContainerPort', 'integer'], ['IsPublished', 'boolean'], ['StartingUsername', 'varchar(64)', 'n'],
      ['StartingPassword', 'varchar(128)', 'n'], ['Companions', 'jsonb'], ['UsesAi', 'boolean'], ['AiModel', 'varchar(100)', 'n'], ['Topic', 'varchar(40)', 'n'], ['CreatedAt', 'timestamptz']] },
    LabFlags: { x: 360, y: 300, cols: [
      ['Id', 'uuid', 'pk'], ['LabInstanceId', 'uuid', 'fk'], ['RoomFlagId', 'uuid', 'fk'], ['FlagHash', 'varchar(64)']] },
    RoomFlags: { x: 690, y: 400, cols: [
      ['Id', 'uuid', 'pk'], ['RoomId', 'uuid', 'fk'], ['Key', 'varchar(32)'], ['Title', 'varchar(128)'],
      ['Hint', 'varchar(500)'], ['Order', 'integer']] },
    FlagCaptures: { x: 360, y: 460, cols: [
      ['Id', 'uuid', 'pk'], ['UserId', 'uuid', 'fk'], ['RoomFlagId', 'uuid', 'fk'], ['CapturedAt', 'timestamptz']] },
    Solves: { x: 690, y: 600, cols: [
      ['Id', 'uuid', 'pk'], ['UserId', 'uuid', 'fk'], ['RoomId', 'uuid', 'fk'], ['SolvedAt', 'timestamptz']] }
  };
  const erd = document.getElementById('erd');
  if (erd) {
    const W = 280, HEAD = 32, ROW = 20;
    const rowY = (t, c) => SCHEMA[t].y + HEAD + ROW * SCHEMA[t].cols.findIndex(x => x[0] === c) + ROW / 2 + 3;
    const t = (x, y, s, cls = '', anchor = 'start', size = 12.5, bold = false) =>
      `<text x="${x}" y="${y}" class="${cls}" text-anchor="${anchor}" font-size="${size}"${bold ? ' font-weight="600"' : ''}>${s}</text>`;
    let out = '<defs><marker id="er-ar" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="7" markerHeight="7" orient="auto-start-reverse"><path d="M0 0L10 5L0 10z" fill="var(--accent)"/></marker></defs>';
    for (const [name, tb] of Object.entries(SCHEMA)) {
      const h = HEAD + ROW * tb.cols.length + 8;
      out += `<rect x="${tb.x}" y="${tb.y}" width="${W}" height="${h}" rx="8" class="box"/>`;
      out += `<line x1="${tb.x}" x2="${tb.x + W}" y1="${tb.y + HEAD}" y2="${tb.y + HEAD}" stroke="var(--line)"/>`;
      out += t(tb.x + 12, tb.y + 21, name, '', 'start', 14, true);
      tb.cols.forEach((c, i) => {
        const y = tb.y + HEAD + ROW * i + 15;
        const key = c[2] === 'pk' ? 'PK ' : c[2] === 'fk' ? 'FK ' : '';
        out += t(tb.x + 12, y, c[0], c[2] === 'fk' ? 'a' : '', 'start', 12.5, c[2] === 'pk' || c[2] === 'fk');
        const extra = c[2] === 'u' ? ' unique' : c[2] === 'n' ? ' null' : '';
        out += t(tb.x + W - 12, y, key + c[1] + extra, 's mono', 'end', 11);
      });
    }
    const path = d => `<path class="ln-a" d="${d}" marker-end="url(#er-ar)"/>`;
    const uId = rowY('Users', 'Id'), lU = rowY('LabInstances', 'UserId'), lR = rowY('LabInstances', 'RoomId');
    const rId = rowY('Rooms', 'Id'), tU = rowY('RefreshTokens', 'UserId');
    // Relations: each one is a path from the foreign key to the primary key it points at
    out += path(`M360 ${lU}H335V${uId}H312`);
    out += path(`M640 ${lR}H665V${rId}H688`);
    out += path(`M30 ${tU}H14V${uId}H28`);
    out += t(316, uId - 7, '1') + t(355, lU - 7, 'N', '', 'end') + t(335, lR + 30, 'cascade', 's', 'middle', 11);
    out += t(684, rId - 7, '1', '', 'end') + t(645, lR - 7, 'N') + t(665, lR + 30, 'restrict', 's', 'middle', 11);
    out += t(4, uId - 8, '1') + t(4, tU - 8, 'N') + t(38, 266, 'cascade', 's', 'start', 11);

    // Flags. LabFlags.LabInstanceId goes to the bottom of LabInstances; both RoomFlagId keys
    // share one line into RoomFlags.Id.
    const lfL = rowY('LabFlags', 'LabInstanceId'), lfR = rowY('LabFlags', 'RoomFlagId');
    const rfId = rowY('RoomFlags', 'Id'), rfR = rowY('RoomFlags', 'RoomId');
    const fcU = rowY('FlagCaptures', 'UserId'), fcR = rowY('FlagCaptures', 'RoomFlagId');
    out += path(`M640 ${lfL}H652V280H560V262`);
    out += t(566, 276, '1') + t(645, lfL - 7, 'N') + t(606, 296, 'cascade', 's', 'middle', 11);
    out += path(`M640 ${lfR}H665V${rfId}H688`);
    out += path(`M640 ${fcR}H665V${rfId}H688`);
    out += t(684, rfId - 7, '1', '', 'end') + t(645, lfR - 7, 'N') + t(645, fcR - 7, 'N') + t(640, 444, 'cascade', 's', 'end', 11);

    // RoomFlags.RoomId and Solves.RoomId share a line on the right edge into Rooms.Id
    const sU = rowY('Solves', 'UserId'), sR = rowY('Solves', 'RoomId');
    out += path(`M970 ${rfR}H986V${rId}H972`);
    out += path(`M970 ${sR}H986V${rId}H972`);
    out += t(976, rId - 7, '1') + t(975, rfR - 7, 'N') + t(975, sR - 7, 'N');
    out += t(930, 394, 'cascade', 's', 'middle', 11) + t(930, 594, 'restrict', 's', 'middle', 11);

    // FlagCaptures.UserId and Solves.UserId run under the tables and join the left line into Users.Id
    out += path(`M360 ${fcU}H345V740H14V${uId}H28`);
    out += path(`M690 ${sU}H676V740H14V${uId}H28`);
    out += t(355, fcU - 7, 'N', '', 'end') + t(685, sU - 7, 'N', '', 'end') + t(200, 734, 'cascade', 's', 'middle', 11);
    erd.innerHTML = out;
  }
}
