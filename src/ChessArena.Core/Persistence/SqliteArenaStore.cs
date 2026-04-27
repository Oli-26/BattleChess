using ChessArena.Core.Models;
using ChessArena.Core.Services;
using Microsoft.EntityFrameworkCore;

namespace ChessArena.Core.Persistence;

// IArenaStore backed by EF Core + SQLite.
//
// Uses a single DbContext instance with a lock for thread safety rather than
// opening a new context per call. This is simpler and plenty fast for the
// arena's write rates (~tens of matches/sec). Swap to scoped contexts if
// this ever grows into a real multi-node service.
public class SqliteArenaStore : IArenaStore
{
    private readonly ArenaDbContext _db;
    private readonly object _lock = new();

    public SqliteArenaStore(ArenaDbContext db)
    {
        _db = db;
    }

    public IReadOnlyList<Bot> GetBots()
    {
        lock (_lock) return _db.Bots.AsNoTracking().ToList();
    }

    public Bot? GetBot(Guid id)
    {
        lock (_lock) return _db.Bots.AsNoTracking().FirstOrDefault(b => b.Id == id);
    }

    public void AddBot(Bot bot)
    {
        lock (_lock)
        {
            _db.Bots.Add(bot);
            _db.SaveChanges();
            _db.ChangeTracker.Clear();
        }
    }

    public IReadOnlyList<Match> GetMatches()
    {
        lock (_lock)
        {
            return _db.Matches
                .AsNoTracking()
                .OrderByDescending(m => m.StartedAt)
                .ToList();
        }
    }

    public Match? GetMatch(Guid id)
    {
        lock (_lock) return _db.Matches.AsNoTracking().FirstOrDefault(m => m.Id == id);
    }

    public void AddMatch(Match match)
    {
        lock (_lock)
        {
            _db.Matches.Add(match);
            _db.SaveChanges();
            _db.ChangeTracker.Clear();
        }
    }

    public void UpdateBot(Bot bot)
    {
        lock (_lock)
        {
            _db.Bots.Update(bot);
            _db.SaveChanges();
            _db.ChangeTracker.Clear();
        }
    }

    public void UpdateMatch(Match match)
    {
        lock (_lock)
        {
            _db.Matches.Update(match);
            _db.SaveChanges();
            _db.ChangeTracker.Clear();
        }
    }

    public IReadOnlyList<Bot> GetLeaderboard()
    {
        lock (_lock)
        {
            return _db.Bots
                .AsNoTracking()
                .OrderByDescending(b => b.Elo)
                .ToList();
        }
    }

    public IReadOnlyList<Tournament> GetTournaments()
    {
        lock (_lock)
        {
            return _db.Tournaments
                .AsNoTracking()
                .OrderByDescending(t => t.CreatedAt)
                .ToList();
        }
    }

    public Tournament? GetTournament(Guid id)
    {
        lock (_lock) return _db.Tournaments.AsNoTracking().FirstOrDefault(t => t.Id == id);
    }

    public void AddTournament(Tournament tournament)
    {
        lock (_lock)
        {
            _db.Tournaments.Add(tournament);
            _db.SaveChanges();
            _db.ChangeTracker.Clear();
        }
    }

    public void UpdateTournament(Tournament tournament)
    {
        lock (_lock)
        {
            _db.Tournaments.Update(tournament);
            _db.SaveChanges();
            _db.ChangeTracker.Clear();
        }
    }

    // Called once on startup. Creates schema if missing, seeds demo bots if empty.
    public void EnsureInitialized()
    {
        lock (_lock)
        {
            _db.Database.EnsureCreated();

            if (!_db.Bots.Any())
            {
                foreach (var b in DemoBotSeed.AllDemoBots()) _db.Bots.Add(b);
                _db.Bots.Add(DemoBotSeed.StockfishDockerBot());
                _db.SaveChanges();
                _db.ChangeTracker.Clear();
            }

            // Match requires persistent state per game — also need to persist
            // Match.Result enum as int. EF handles enums by default.
        }
    }
}
