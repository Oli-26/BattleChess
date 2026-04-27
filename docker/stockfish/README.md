# Stockfish sandbox bot

Build a Docker image that ChessArena can spawn inside its sandbox.

```bash
docker build -t chessarena/stockfish:latest docker/stockfish
```

Then start the arena. The `Stockfish` bot is already seeded, and matches
against it will run the image with the same cgroup / network / filesystem
limits every server-hosted bot gets.

If you don't have Docker installed, skip the build — the rest of the arena
runs fine with the in-process demo bots. Matches scheduled against
`Stockfish` will simply fail with a "docker: command not found" error and
the result will show `Aborted`.
