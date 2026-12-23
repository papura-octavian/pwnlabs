# Parcel Duel

Two students, two copies of ParcelBox (the website of [Patch Under Fire](../patch-under-fire)), each with the same four holes. A player repairs their own copy and attacks the other one. **Spoilers below.**

## Containers

| Container | What it does |
|---|---|
| main (`app.py`, `duel.py`, `visitors.py`) | the arena: page, rounds, points, and the way to the rival's website |
| `site1`, `site2` (`pwnlabs/code-runner`) | the code of each player, each on a closed network of its own |

The first player comes in on port 8360 and the second on 8361. The platform lets each student through one of them only, so the arena knows who is who without a password.

## Rules

- 2 minutes to prepare, then at most 20 minutes of rounds of 30 seconds. The first to 10 points wins.
- Each round, visitors bring a new parcel with a new pickup code. Stealing it gives one point, once a round.
- A website that does not work for an ordinary visitor gives the rival one point in that round. Failing only for O'Brien (the apostrophe) is a warning, because the original code already does that.
- A deploy empties the database, so visitors bring new parcels at once, and the next deploy has to wait 10 seconds.
- A draw has no winner.
- Minutes the teacher adds make the duel longer, but it always ends 90 seconds before the lab does. Time given to one player counts once the other one has it too.
- While the session is paused the clock stands still, nobody scores, and deploys and `/rival/` are refused.

The platform tells the arena about both by adding a line to `/tmp/pwnlabs-clock` in its container, which the players cannot reach.

## Attacks on the rival

Everything goes through `/rival/`, which counts the robberies and shows the rival what was sent. The four holes and their repairs are the ones in `patch-under-fire/solve.py`. For example, signed in: `/rival/receipt?file=../parcelbox.db`.

## What keeps a player from cheating

- The code of a player cannot reach the arena (refused by address), the other website or its runner (another network).
- The page of the rival is shown without scripts (`Content-Security-Policy: sandbox`), so it cannot act for the player who opens it.
- Both players' requests reach the website with the same headers as the visitors' requests.

## Try it without the platform

`PREPARE_SECONDS`, `DUEL_SECONDS` and `ROUND_SECONDS` shorten a duel, and `SITE1_HOST` and `SITE2_HOST` point the arena at the two runners. `python -m unittest test_duel` checks the clock.
