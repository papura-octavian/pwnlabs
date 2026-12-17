# Sally's Shop: a deliberately vulnerable training room (SQL injection at login).
FROM python:3.12-alpine

# Do not write .pyc files (the root filesystem is read-only at runtime) and
# stream logs straight to stdout.
ENV PYTHONDONTWRITEBYTECODE=1 \
    PYTHONUNBUFFERED=1

WORKDIR /app

COPY requirements.txt .
RUN pip install --no-cache-dir -r requirements.txt

COPY app.py .

# Run as a non-root user; the platform also strips all Linux capabilities and
# forbids gaining new ones, so the app must bind a port above 1024.
RUN adduser -D sally
USER sally

EXPOSE 8349
CMD ["python", "app.py"]
