namespace ChessArena.Core.Models;

public enum MatchResult
{
    Pending,
    WhiteWin,
    BlackWin,
    Draw,
    Aborted
}

public class Match
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WhiteBotId { get; set; }
    public Guid BlackBotId { get; set; }
    public string WhiteBotName { get; set; } = "";
    public string BlackBotName { get; set; } = "";
    public List<string> Moves { get; set; } = new(); // UCI longalg, e.g. "e2e4"
    public MatchResult Result { get; set; } = MatchResult.Pending;
    public SubmissionMode Mode { get; set; }
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public DateTime? FinishedAt { get; set; }
    public string? TerminationReason { get; set; } // "timeout", "illegal-move", "crash", "checkmate", ...

    // Per-match "think time" budget sent as `go movetime N` to each bot.
    public int MoveTimeMs { get; set; } = 500;

    // Distinguishes user-initiated matches from the random ladder loop.
    public bool IsCustom { get; set; }

    // Compute actually used by each side (accumulated across all moves in this match).
    public long WhiteThinkMs { get; set; }
    public long BlackThinkMs { get; set; }
    public long WhiteNodes { get; set; }
    public long BlackNodes { get; set; }
    public int WhiteMaxDepth { get; set; }
    public int BlackMaxDepth { get; set; }
}
