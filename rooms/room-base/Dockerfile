# The base image of the rooms with a pwnlabs page: Flask, the shared style, the flag list with
# Copy buttons and the code editor. Everything is served by the room, so it works offline.
FROM node:22-alpine AS assets

WORKDIR /assets
COPY package.json package-lock.json ./
RUN npm ci --ignore-scripts --no-audit --no-fund
RUN mkdir out && cd node_modules/codemirror && cat \
        lib/codemirror.js mode/python/python.js addon/mode/simple.js \
        addon/edit/matchbrackets.js addon/edit/closebrackets.js addon/selection/active-line.js \
        addon/comment/comment.js addon/dialog/dialog.js addon/search/searchcursor.js addon/search/search.js \
        addon/hint/show-hint.js addon/hint/anyword-hint.js addon/lint/lint.js \
        addon/fold/foldcode.js addon/fold/foldgutter.js addon/fold/indent-fold.js keymap/sublime.js \
        > /assets/out/codemirror.js \
    && cat lib/codemirror.css addon/dialog/dialog.css addon/hint/show-hint.css addon/lint/lint.css \
        addon/fold/foldgutter.css > /assets/out/codemirror.css \
    && cp LICENSE /assets/out/codemirror.LICENSE.txt \
    && cd ../@fontsource \
    && cp ibm-plex-sans/files/ibm-plex-sans-latin-400-normal.woff2 ibm-plex-sans/files/ibm-plex-sans-latin-600-normal.woff2 \
        ibm-plex-mono/files/ibm-plex-mono-latin-400-normal.woff2 \
        ibm-plex-mono/files/ibm-plex-mono-latin-600-normal.woff2 /assets/out/ \
    && for font in oswald-latin-500 courier-prime-latin-400 courier-prime-latin-700 caveat-latin-600 newsreader-latin-400 \
        newsreader-latin-600 vt323-latin-400 barlow-condensed-latin-500 barlow-condensed-latin-600 fredoka-latin-500; do \
        cp "${font%-latin-*}/files/$font-normal.woff2" /assets/out/ || exit 1; done \
    && cp ibm-plex-sans/LICENSE /assets/out/ibm-plex.LICENSE.txt

FROM python:3.12-alpine

ENV PYTHONDONTWRITEBYTECODE=1 \
    PYTHONUNBUFFERED=1

WORKDIR /app

COPY requirements.txt .
RUN pip install --no-cache-dir -r requirements.txt

# Flask serves this folder as /static. A room adds its own app.py and templates.
COPY static ./static
COPY templates ./templates
COPY kit.py ai.py fat.py ./
COPY --from=assets /assets/out ./static/vendor
