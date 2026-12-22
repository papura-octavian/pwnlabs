# Companion container: runs the code a player writes in a room. It is not a room itself
# (no room.json); rooms ask for it with "companions" in their manifest.
FROM python:3.12-alpine

ENV PYTHONDONTWRITEBYTECODE=1 \
    PYTHONUNBUFFERED=1

WORKDIR /runner

# Flask is here for the applications players repair; the runner itself needs nothing.
COPY requirements.txt .
RUN pip install --no-cache-dir -r requirements.txt

COPY runner.py .

RUN adduser -D runner
USER runner

CMD ["python", "runner.py"]
