#!/bin/sh
# Each argument is <port to listen on>:<host>:<port>, e.g. 8080:room:5000
for route in "$@"; do
    port="${route%%:*}"
    target="${route#*:}"
    socat "TCP-LISTEN:$port,fork,reuseaddr,max-children=80" "TCP:$target" &
done
wait
