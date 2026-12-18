# pwnlabs docs

Documentation of the project as a small static website, in English and Romanian. It explains the architecture, the database, the API, authentication, the Docker labs, the Angular client, testing and security, and has a page to prepare the thesis presentation.

## Open it

Open `index.html` in a browser. No build step and no server are needed; every page works from the file system.

If the browser blocks local scripts, serve the folder instead:

```powershell
python -m http.server 8000 --directory docs
```

Then open `http://localhost:8000`.

## Files

| File | Purpose |
| --- | --- |
| `index.html` and the other `*.html` | One page per topic |
| `_template.html` | Starting point for a new page |
| `assets/nav.js` | **The list of pages** (sidebar, order, previous/next), repository URL, commit the docs were checked against |
| `assets/site.js` | Page shell: sidebar, section menu, language and theme switches, code block headers, source links |
| `assets/diagrams.js` | Sequence diagrams drawn from JSON, and the database diagram |
| `assets/early.js` | Applies the saved language and theme before the page is drawn |
| `assets/style.css` | Layout, colours, light and dark theme, callouts (same colours and fonts as the client) |
| `assets/favicon.svg` | The pwnlabs icon, a copy of `client/public/favicon.svg` |

## Add a page

1. Copy `_template.html` to a new file, for example `flags.html`.
2. Add one line for it in `assets/nav.js`, inside the right group.
3. Write one `<section id="..." data-nav="English|Romana">` per topic. The sidebar lists the sections of the current page automatically.
4. Write every text twice: one element with `lang="en"`, one with `lang="ro"`. Code and identifiers are written once.

## Building blocks

| Markup | Result |
| --- | --- |
| `<pre data-file="server/src/...">` | Code block with the file path (link to GitHub) and a copy button |
| `<pre data-label="PowerShell">` | Code block with a plain label |
| `<a data-src="server/src/...">` | Link to a source file on GitHub |
| `<div class="tip">` | "Remember" box |
| `<div class="warn">` | "Known gap" box |
| `<div class="refs"><ul>...</ul></div>` | "Read more" list with official links |
| `<span class="badge done/open/idea">` | Status badge |
| `<div class="seq"><script type="application/json">...</script></div>` | Sequence diagram; format at the top of `assets/diagrams.js`. The page must load `assets/diagrams.js`. |

## Keep it true

The pages quote the code. After a feature is merged, update the pages it touches and set `snapshot.commit` in `assets/nav.js` to the commit you checked against; every page footer shows it.
