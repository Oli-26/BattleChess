# Minimal UCI-speaking image for ChessArena. Reads UCI from stdin, writes to stdout.
# stockfish is installed from Debian's package repo so we don't need to compile it.
FROM debian:bookworm-slim

RUN apt-get update \
 && apt-get install -y --no-install-recommends stockfish \
 && rm -rf /var/lib/apt/lists/*

# The binary is installed at /usr/games/stockfish on Debian.
# ENTRYPOINT so `docker run -i chessarena/stockfish` drops straight into UCI.
ENTRYPOINT ["/usr/games/stockfish"]
