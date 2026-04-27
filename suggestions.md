# Suggestions for ChessArena

Suggestions #1–3 (persistence, Docker bot, compute metrics) are already shipped. Everything below is open.

---

## Deeper features

### 4. Match replay page
`/matches/{id}/replay` with play/pause/step buttons over the stored move list. Finished matches are currently write-only — SignalR live view stops as soon as the match ends. Cheap win: Moves already persisted, just need a component that walks them with a timer. Would also enable game annotation later (highlight blunders, eval curve).

### 5. PGN export
One-click download in standard PGN format. Makes matches shareable to lichess study / ChessBase / Stockfish analysis. Tiny: serialise `match.Moves` + headers to `[Event] [Site] [White] [Black] [Result] \n 1. e4 e5 ...`. Could also offer "import from PGN" later for replaying historic games.

### 6. Bot detail page
`/bots/{id}` — click a bot, see: all matches, W/L vs each opponent, average game length, most-played openings, Elo-over-time chart, total compute accumulated. Currently there's no per-bot drill-down; matchup matrix is the closest we have.

### 7. Tournament modes
Real tournaments instead of random pairing:
- **Round-robin** — every bot plays every other bot N times each colour.
- **Swiss** — pairs bots with similar scores, no repeats.
- **Knockout bracket** — visual bracket UI, single elimination.

Changes ladder loop to read from a "tournament schedule" table. Creates actual narrative: "Minimax won the Spring 2026 Round Robin."

### 8. Bot version control
User submits Bot v2; v1's match history preserved, but new matches use v2. Useful for iterative development — "v2 was 80 Elo stronger than v1 across 200 games" is a meaningful claim. Add `Version int` + `ParentBotId Guid?` to Bot.

---

## Strategy / engine quality

### 9. Piece-square tables + better Minimax eval
Currently material-only. Adding PSTs (Pawn prefers centre, Knight hates rim, King hides in opening / activates in endgame) takes ~50 lines and meaningfully strengthens Minimax. Would reduce the "200-ply shuffle draw" problem and produce more decisive games in the matchup matrix.

### 10. Opening book (Polyglot)
Parse a `.bin` book file, look up first ~10 plies. Solves "every Minimax vs Minimax game starts the same way." Diversifies openings, more realistic chess, better narrative in matchup matrix. Lichess provides public Polyglot books.

### 11. MCTS strategy
Monte Carlo Tree Search with UCB1 + random rollouts. Genuinely uses budget differently from alpha-beta (no fixed depth, scales with compute). Rock-paper-scissors content: alpha-beta tends to overvalue shallow tactics; MCTS finds long-term positional moves. Good matrix diversity.

### 12. Endgame tablebases
Syzygy 3-4-5 piece tablebases — perfect play in endgames. Dramatically reduces "max-plies draw" outcomes because bots actually know how to mate with K+Q vs K. Large files but well-compressed.

### 13. Stronger eval: mobility, king safety, pawn structure
Classical positional terms beyond PST. Each is 20–50 lines, each adds ~50–100 Elo to a minimax-style bot. Good for a "reference" bot that's genuinely strong without being Stockfish.

---

## Fairness / "least compute wins" thesis

### 14. Pin CPU + disable turbo for match host
Machine-wide fairness: `taskset -c 0 …` (pin to one core), disable boost/turbo so timing is deterministic. Currently wall-clock varies with host load. Matters once the arena hosts competitive user-submitted bots.

### 15. Colour-swap pairing
When bots A and B play, run two matches (A-white, B-white) from same opening. Sums decisive edge — removes white-first-move advantage bias from Elo. Standard in TCEC.

### 16. Fairness audit: self-play
Seed a deterministic-same-bot pair and run 1000 matches. Expected: roughly 50-50 (accounting for white's opening edge). Anomalies indicate arbiter / timing bugs. Nightly sanity check.

### 17. Proper resource metering for Docker bots
Currently we measure wall time. `docker stats --format` can sample CPU + memory. Or read cgroup files (`/sys/fs/cgroup/.../cpu.stat`) at match end. Required to claim "compute-per-Elo" fairly for heterogeneous bots (a bot that uses 2x memory is consuming more compute).

### 18. Full FIDE time control (wtime/btime/winc/binc)
Currently `go movetime N` — fixed per-move budget. Real chess uses wtime/btime (per-side total remaining) + winc/binc (increment per move). Matters for bots that allocate time unevenly (save budget for complex positions). Arbiter tracks per-side clock, kills on flag-fall.

### 19. TEE-local mode (promised in project scope, not built)
Project memory says we'd hedge server-hosted and TEE-local modes. Still only server-hosted works. Second mode would need: attestation quote verification (AWS Nitro is simplest), a local client that runs the bot inside an enclave and submits move + attestation, arbiter that trusts attestation rather than running the bot itself. Big scope.

---

## Infrastructure / production

### 20. Dockerfile for the arena itself
`docker compose up` → full arena running with persistence volume. Low effort, makes it trivial to try on a VPS, screenshot-able for demos.

### 21. HTTP API + OpenAPI spec
Endpoints: `POST /api/bots` (submit), `POST /api/matches` (trigger), `GET /api/matches/{id}` (fetch). OpenAPI JSON auto-generated. Enables CI-integration bots ("every PR triggers a match against reference bot"). Mostly wraps existing services.

### 22. Multi-user auth
Currently anyone can submit as any owner. Real: OAuth (GitHub login), bots owned by user, per-user leaderboard, private bots for development. Nontrivial but unlocks a real community angle.

### 23. Proper EF Core migrations
Currently `EnsureCreated()` — fine for dev, brittle for schema changes. Adding a column requires deleting `arena.db`. Switch to `dotnet ef migrations add Initial` pattern for production evolution.

### 24. Multi-threaded arbiter (parallel matches)
Currently one match at a time. Could run N matches in parallel (one arbiter task per CPU core). Complicates per-bot Elo updates (need locking / serialisation at bot level), but 10x+ throughput for the ladder.

### 25. Match queue priority + fair scheduling
Custom matches currently jump the queue. More sophisticated: weight ladder matches so newer/under-played bots get more games, decay rating of inactive bots. Matters once there are many bots.

### 26. Tests
Currently zero. At minimum:
- Arbiter unit tests (fake IBotRunner, verify termination detection, metrics attribution)
- Strategy snapshot tests (given position X, strategy Y must choose move from set Z)
- Integration: spin up in-memory store + ArbiterMatchLoop + two strategies, assert one match completes correctly.

### 27. Rating history chart
Per-bot Elo over time. Requires snapshotting Elo on each match. Small new table `EloSnapshot(botId, at, elo)`. Gives clear visual of "when did my rewrite start winning?" — big authoring UX win.

---

## Chess.com / lichess interop

### 28. Share match as lichess URL
After a match finishes, generate a lichess "paste PGN" URL. One click → full analysis board with Stockfish eval on lichess. Massive interop win for ~10 lines of code.

### 29. Submit a bot as a lichess bot account
Lichess has a bot API. Users authenticate their lichess bot, we bridge ChessArena matches to it. Makes bots playable by actual humans on lichess — different kind of ladder.

---

## Nice-to-haves

### 30. Bot template repo
`github.com/chessarena/bot-template` — clone, implement UCI, `docker build` locally, submit. Lowers barrier for users who don't know where to start.

### 31. Puzzle mode
Given a tactical puzzle FEN, ask every bot to solve it under fixed budget. Separate ranking: "best tactical bot" might differ from "best match bot."

### 32. Bot fork / copy-and-tweak
Click "fork" on an existing demo bot, tweak params (e.g. Minimax with your own eval weights), submit as new bot. No need to start from scratch.

### 33. Arena state export
Full backup: matches, bots, Elo history → tar. Reimport to restore. Useful before destructive schema changes, or sharing an arena snapshot.

### 34. Keyboard shortcuts on live match view
Space = pause, arrow keys = step, F = flip board. Small UX polish.

### 35. Sound cues
Quiet "click" on move, chime on check, ding on mate. Off by default. Makes live view watchable.

---

## Highest leverage (if you want just one)

**#4 Match replay** + **#5 PGN export** together make every match *reviewable*. Right now matches are effectively consumed on play — finished matches are rows in a table with no way to see how the game actually went. These two turn the arena from a live-only ticker into a historical record you can study. Low effort, big shift in feel.
