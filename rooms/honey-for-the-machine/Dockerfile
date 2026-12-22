# Honey for the Machine: the player sets traps for an AI intruder. The language model is not
# in this image: the platform passes its address (PWNLABS_AI_URL, PWNLABS_AI_MODEL).
FROM python:3.12-alpine

ENV PYTHONDONTWRITEBYTECODE=1 \
    PYTHONUNBUFFERED=1

WORKDIR /app

COPY requirements.txt .
RUN pip install --no-cache-dir -r requirements.txt

COPY app.py agent.py ai.py museum.py ./
COPY templates ./templates

# Non-root, on a port above 1024: the platform strips all Linux capabilities.
RUN adduser -D museum
USER museum

EXPOSE 8353
CMD ["python", "app.py"]
