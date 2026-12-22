# Pattern Match: a YARA room. The (harmless) sample files are generated when the lab starts.
FROM python:3.12-alpine

ENV PYTHONDONTWRITEBYTECODE=1 \
    PYTHONUNBUFFERED=1

WORKDIR /app

COPY requirements.txt .
RUN pip install --no-cache-dir -r requirements.txt

COPY app.py samples.py ./
COPY templates ./templates

# Non-root, on a port above 1024: the platform strips all Linux capabilities.
RUN adduser -D analyst
USER analyst

EXPOSE 8356
CMD ["python", "app.py"]
