#!/bin/sh
# Each argument is <port to listen on>:<host>:<port>, e.g. 8080:room:5000
for route in "$@"; do
    port="${route%%:*}"
    target="${route#*:}"
    # The room needs about a second to start: a visitor who is faster waits for it (up to 5 seconds).
    socat "TCP-LISTEN:$port,fork,reuseaddr,max-children=80" "TCP:$target,retry=50,interval=0.1" &
done
wait
