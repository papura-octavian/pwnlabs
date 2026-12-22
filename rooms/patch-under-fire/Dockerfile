# Patch Under Fire: a defence room. This image is the arena (editor, referee, attacker);
# the player's code runs in the pwnlabs/code-runner companion container.
FROM python:3.12-alpine

ENV PYTHONDONTWRITEBYTECODE=1 \
    PYTHONUNBUFFERED=1

WORKDIR /app

COPY requirements.txt .
RUN pip install --no-cache-dir -r requirements.txt

COPY app.py battle.py target_app.py ./
COPY templates ./templates

# Non-root, on a port above 1024: the platform strips all Linux capabilities.
RUN adduser -D arena
USER arena

EXPOSE 8352
CMD ["python", "app.py"]
