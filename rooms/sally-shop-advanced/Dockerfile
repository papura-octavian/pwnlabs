# Sally's Shop Advanced: a deliberately vulnerable training room 
# (exposed .git -> admin login -> command injection -> 
# -> reverse shell -> database).
FROM python:3.12-alpine

# Do not write .pyc files (the root filesystem is read-only at runtime) and
# stream logs straight to stdout.
ENV PYTHONDONTWRITEBYTECODE=1 \
    PYTHONUNBUFFERED=1

WORKDIR /app

COPY requirements.txt .
RUN pip install --no-cache-dir -r requirements.txt

COPY app.py config.py templates.py ./

# The deliberately "leaked" git repository, served as static files at /.git.
COPY dotgit /app/webroot/.git

# Run as a non-root user; the platform also strips all Linux capabilities and
# forbids gaining new ones, so the app must bind a port above 1024.
RUN adduser -D shop
USER shop

EXPOSE 8350
CMD ["python", "app.py"]
