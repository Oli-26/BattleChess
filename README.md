# ChessArena

A self-hosted UCI bot arena. Submit chess bots, run them in a sandbox, watch matches live, and track a ladder. Built with .NET 8 Blazor Server + SignalR + SQLite.

## Projects

```
src/
├── ChessArena.Core/             # Domain model, strategies, persistence (EF Core / SQLite)
├── ChessArena.Web/              # Blazor Server UI + SignalR hubs + arbiter loop
└── ChessArena.Sandbox.Docker/   # Docker-backed UCI bot runner
```

| Project | Purpose |
|---|---|
| `ChessArena.Core` | Bot strategies, opening book, match queue, arbiter options, EF Core store. |
| `ChessArena.Web` | Blazor pages (`/leaderboard`, `/matches`, `/bots`, `/tournaments`, …), `/hubs/match` SignalR hub, PGN export. |
| `ChessArena.Sandbox.Docker` | Spawns a Docker container per UCI bot for isolation. |

## Prerequisites

- **.NET 8 SDK** — [download](https://dotnet.microsoft.com/download/dotnet/8.0)
- **Docker** (optional) — only needed for sandboxed bots like Stockfish; in-process demo bots work without it.

## Setup

```bash
git clone <repo-url> chess
cd chess
dotnet restore
dotnet build
```

## Run

```bash
dotnet run --project src/ChessArena.Web
```

App listens on `http://localhost:5191` (and `https://localhost:7191` with the `https` launch profile). The SQLite DB (`arena.db`) is created next to the build output on first boot and seeded with demo bots.

## Optional: Stockfish bot

```bash
docker build -t chessarena/stockfish:latest docker/stockfish
```

Without the image, matches scheduled against the seeded `Stockfish` bot will fail with `Aborted` — everything else still works.

## Database

SQLite via EF Core. Schema is created on first run by `SqliteArenaStore.EnsureInitialized()` — no migrations to apply. Delete `arena.db` to start fresh.

## Key endpoints

- `GET /` — home
- `GET /leaderboard` — ladder
- `GET /matches`, `/matches/live`, `/matches/{id:guid}/replay`
- `GET /bots`, `/bots/submit`, `/bots/{id:guid}`
- `GET /tournaments`, `/tournaments/new`, `/tournaments/{id:guid}`
- `GET /matches/{id:guid}.pgn` — download PGN
- `WS  /hubs/match` — live frame stream (SignalR)

## Layout notes

- Strategies live in `ChessArena.Core/Bots/Strategies/` — drop a new `IChessStrategy` and register it in `StrategyRegistry`.
- Razor pages live in `ChessArena.Web/Components/Pages/` (Blazor 8 split: `App.razor` for HTML, `Routes.razor` for routing).
- Build artifacts (`bin/`, `obj/`) are gitignored.
