# The only way in and out of a lab. The lab's own network has no route to the internet, and Docker
# cannot publish a port from such a network, so this container stands in both networks and passes
# TCP connections through. It is not a room (no room.json); the platform adds one to every lab.
FROM alpine:3.22

RUN apk add --no-cache socat && adduser -D gateway

COPY gateway.sh /gateway.sh
USER gateway

ENTRYPOINT ["sh", "/gateway.sh"]
