using ChessArena.Core.Models;

namespace ChessArena.Core.Services;

public class InMemoryArenaStore : IArenaStore
{
    private readonly List<Bot> _bots = new();
    private readonly List<Match> _matches = new();
    private readonly List<Tournament> _tournaments = new();
    private readonly object _lock = new();

    public InMemoryArenaStore()
    {
        // Seed four in-process demo bots so the arbiter loop has players without
        // requiring Docker. Replace/augment with real server-hosted bots later.
        _bots.Add(new Bot
        {
            Name = "RandoBot",
            Owner = "demo",
            Description = "Plays a random legal move.",
            Mode = SubmissionMode.ServerHosted,
            StrategyKey = "random",
        });
        _bots.Add(new Bot
        {
            Name = "GreedyGus",
            Owner = "demo",
            Description = "Always grabs the highest-value capture available.",
            Mode = SubmissionMode.ServerHosted,
            StrategyKey = "greedy-material",
        });
        _bots.Add(new Bot
        {
            Name = "CheckSeeker",
            Owner = "demo",
            Description = "Prefers moves that give check or mate.",
            Mode = SubmissionMode.ServerHosted,
            StrategyKey = "check-aggressor",
        });
        _bots.Add(new Bot
        {
            Name = "Minimax",
            Owner = "demo",
            Description = "Iterative-deepening alpha-beta minimax. Searches deeper the more think time it gets.",
            Mode = SubmissionMode.ServerHosted,
            StrategyKey = "minimax2",
        });
        _bots.Add(new Bot
        {
            Name = "PawnStorm",
            Owner = "demo",
            Description = "Pushes pawns relentlessly.",
            Mode = SubmissionMode.ServerHosted,
            StrategyKey = "pawn-storm",
        });
        _bots.Add(new Bot
        {
            Name = "Centralizer",
            Owner = "demo",
            Description = "Occupies the centre with every piece.",
            Mode = SubmissionMode.ServerHosted,
            StrategyKey = "centralizer",
        });
        _bots.Add(new Bot
        {
            Name = "EdgeRunner",
            Owner = "demo",
            Description = "Sends pieces to the edge. Usually loses, occasionally surprises.",
            Mode = SubmissionMode.ServerHosted,
            StrategyKey = "edge-runner",
        });
        _bots.Add(new Bot
        {
            Name = "Developer",
            Owner = "demo",
            Description = "Plays classical opening principles: minor pieces out, castle early.",
            Mode = SubmissionMode.ServerHosted,
            StrategyKey = "developer",
        });
        _bots.Add(new Bot
        {
            Name = "QueenLover",
            Owner = "demo",
            Description = "Moves the queen whenever possible, even at great cost.",
            Mode = SubmissionMode.ServerHosted,
            StrategyKey = "queen-lover",
        });
        _bots.Add(new Bot
        {
            Name = "KnightJumper",
            Owner = "demo",
            Description = "Moves a knight on every turn if legal.",
            Mode = SubmissionMode.ServerHosted,
            StrategyKey = "knight-jumper",
        });
        _bots.Add(new Bot
        {
            Name = "Swapper",
            Owner = "demo",
            Description = "Loves trades. Seeks equal-value exchanges relentlessly.",
            Mode = SubmissionMode.ServerHosted,
            StrategyKey = "swapper",
        });
        _bots.Add(new Bot
        {
            Name = "Defender",
            Owner = "demo",
            Description = "Avoids hanging pieces. Passive but solid.",
            Mode = SubmissionMode.ServerHosted,
            StrategyKey = "defender",
        });
        _bots.Add(new Bot
        {
            Name = "MobilityRestrictor",
            Owner = "demo",
            Description = "Picks moves that starve the opponent of replies.",
            Mode = SubmissionMode.ServerHosted,
            StrategyKey = "mobility-restrictor",
        });
        _bots.Add(new Bot
        {
            Name = "KingHunter",
            Owner = "demo",
            Description = "Closes distance to the enemy king every move.",
            Mode = SubmissionMode.ServerHosted,
            StrategyKey = "king-hunter",
        });
        _bots.Add(new Bot
        {
            Name = "MinimaxPst",
            Owner = "demo",
            Description = "Iterative-deepening alpha-beta with material + piece-square tables.",
            Mode = SubmissionMode.ServerHosted,
            StrategyKey = "minimax-pst",
        });
        _bots.Add(new Bot
        {
            Name = "MinimaxFull",
            Owner = "demo",
            Description = "PSTs plus mobility, king safety, pawn structure (doubled / isolated / passed).",
            Mode = SubmissionMode.ServerHosted,
            StrategyKey = "minimax-full",
        });
        _bots.Add(new Bot
        {
            Name = "MinimaxBook",
            Owner = "demo",
            Description = "MinimaxPst with an in-memory opening book — diversifies openings between rematches.",
            Mode = SubmissionMode.ServerHosted,
            StrategyKey = "minimax-pst-book",
        });
        _bots.Add(new Bot
        {
            Name = "MinimaxFullBook",
            Owner = "demo",
            Description = "MinimaxFull with the same opening book.",
            Mode = SubmissionMode.ServerHosted,
            StrategyKey = "minimax-full-book",
        });
        _bots.Add(new Bot
        {
            Name = "MCTS",
            Owner = "demo",
            Description = "Monte Carlo Tree Search with UCB1 selection and random rollouts.",
            Mode = SubmissionMode.ServerHosted,
            StrategyKey = "mcts",
        });
    }

    public IReadOnlyList<Bot> GetBots()
    {
        lock (_lock) return _bots.ToList();
    }

    public Bot? GetBot(Guid id)
    {
        lock (_lock) return _bots.FirstOrDefault(b => b.Id == id);
    }

    public void AddBot(Bot bot)
    {
        lock (_lock) _bots.Add(bot);
    }

    public IReadOnlyList<Match> GetMatches()
    {
        lock (_lock) return _matches.OrderByDescending(m => m.StartedAt).ToList();
    }

    public Match? GetMatch(Guid id)
    {
        lock (_lock) return _matches.FirstOrDefault(m => m.Id == id);
    }

    public void AddMatch(Match match)
    {
        lock (_lock) _matches.Add(match);
    }

    public void UpdateBot(Bot bot)
    {
        lock (_lock)
        {
            var idx = _bots.FindIndex(b => b.Id == bot.Id);
            if (idx >= 0) _bots[idx] = bot;
        }
    }

    public void UpdateMatch(Match match)
    {
        lock (_lock)
        {
            var idx = _matches.FindIndex(m => m.Id == match.Id);
            if (idx >= 0) _matches[idx] = match;
        }
    }

    public IReadOnlyList<Bot> GetLeaderboard()
    {
        lock (_lock) return _bots.OrderByDescending(b => b.Elo).ToList();
    }

    public IReadOnlyList<Tournament> GetTournaments()
    {
        lock (_lock) return _tournaments.OrderByDescending(t => t.CreatedAt).ToList();
    }

    public Tournament? GetTournament(Guid id)
    {
        lock (_lock) return _tournaments.FirstOrDefault(t => t.Id == id);
    }

    public void AddTournament(Tournament tournament)
    {
        lock (_lock) _tournaments.Add(tournament);
    }

    public void UpdateTournament(Tournament tournament)
    {
        lock (_lock)
        {
            var idx = _tournaments.FindIndex(t => t.Id == tournament.Id);
            if (idx >= 0) _tournaments[idx] = tournament;
        }
    }
}
