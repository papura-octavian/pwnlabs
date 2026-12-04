# pwnlabs docs

Backend documentation as a static page, in English and Romanian.

## Open it

Open `index.html` in a browser. No build step and no server are needed.

## Files

| File | Purpose |
| --- | --- |
| `index.html` | All the content, one `<section>` per topic |
| `assets/style.css` | Layout, colors, light and dark theme |
| `assets/docs.js` | Language and theme switches, section menu, database diagram |

## Add a section

1. Copy a `<section id="..." data-nav="English|Romana">` block in `index.html`.
2. Give it a unique `id` and a short menu label in `data-nav`.
3. Write each text twice: one element with `lang="en"`, one with `lang="ro"`.

The menu on the left is built from the sections automatically.

## Change the database diagram

Edit `SCHEMA` (tables and columns) and the relation paths in `assets/docs.js`.
