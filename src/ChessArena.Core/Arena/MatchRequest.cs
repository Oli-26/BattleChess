namespace ChessArena.Core.Arena;

// A queued request refers to a Match that already exists in the store
// (status Pending) — simplifies UI flow because the caller already knows
// the match id to redirect to the live view.
public record MatchRequest(Guid MatchId);

public interface IMatchQueue
{
    Task EnqueueAsync(MatchRequest request, CancellationToken ct = default);
    Task<MatchRequest?> DequeueAsync(CancellationToken ct = default);
    int Count { get; }
}
