# A person with a real browser, for the rooms where somebody else has to open the page.
# It is not a room (no room.json): a room names it as a companion, with "memoryMb": 384.
FROM python:3.12-alpine

RUN apk add --no-cache chromium-headless-shell font-dejavu && adduser -D reader

WORKDIR /app
COPY reader.py ./
USER reader

EXPOSE 9000
CMD ["python", "reader.py"]
