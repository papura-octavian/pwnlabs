# Runs the solve.py of a room a teacher uploaded, inside the closed network of a test copy.
# It is not a room (no room.json). There is no internet at that point, so the libraries are here.
FROM python:3.12-alpine

ENV PYTHONDONTWRITEBYTECODE=1 \
    PYTHONUNBUFFERED=1

RUN pip install --no-cache-dir requests==2.32.3 beautifulsoup4==4.12.3 pycryptodome==3.21.0 pillow==11.0.0 && adduser -D solver

WORKDIR /solve
USER solver
