namespace ChessArena.Core.Models;

public enum TournamentFormat
{
    RoundRobin,  // Every bot plays every other bot, twice — once each colour.
    Swiss,       // Pair similar-score bots each round; no repeats.
    Knockout,    // Single elimination; seeds by Elo; padded with byes to next power of two.
}

public enum TournamentStatus
{
    Pending,
    Running,
    Completed,
    Cancelled,
}

public class Tournament
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public TournamentFormat Format { get; set; }
    public TournamentStatus Status { get; set; } = TournamentStatus.Pending;
    public List<Guid> BotIds { get; set; } = new();
    public int MoveTimeMs { get; set; } = 500;
    public int TotalRounds { get; set; }    // 0 if open-ended (Swiss with no cap)
    public int RoundsCompleted { get; set; }
    public List<TournamentPairing> Pairings { get; set; } = new();
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? StartedAt { get; set; }
    public DateTime? FinishedAt { get; set; }
}

public class TournamentPairing
{
    public int Round { get; set; }
    public Guid WhiteBotId { get; set; }
    public Guid BlackBotId { get; set; }
    public Guid? MatchId { get; set; }      // set when dispatched
    public MatchResult? Result { get; set; } // set when match finishes
    public bool IsBye { get; set; }          // odd-bot-count free pass; counts as a win
}
