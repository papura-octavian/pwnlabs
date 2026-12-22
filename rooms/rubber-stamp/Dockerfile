# Rubber Stamp: prompt injection against an AI agent with tools, then its containment.
# The language model is not in this image: the platform passes its address. The player's guard
# runs in the pwnlabs/code-runner companion container.
FROM python:3.12-alpine

ENV PYTHONDONTWRITEBYTECODE=1 \
    PYTHONUNBUFFERED=1

WORKDIR /app

COPY requirements.txt .
RUN pip install --no-cache-dir -r requirements.txt

COPY app.py agent.py ai.py audit.py guard.py guard_server.py ./
COPY templates ./templates

# Non-root, on a port above 1024: the platform strips all Linux capabilities.
RUN adduser -D clerk
USER clerk

EXPOSE 8354
CMD ["python", "app.py"]
