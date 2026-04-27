namespace ChessArena.Core.Arena;

public record LiveMatchFrame(
    string MatchId,
    int Ply,
    string Fen,
    string? LastMoveUci,
    bool IsFinal,
    string? Result);

// Transport-agnostic hook so the arbiter (in Core) doesn't pull in SignalR.
// Web layer implements this against IHubContext<MatchHub>.
public interface IMatchBroadcaster
{
    Task PublishAsync(LiveMatchFrame frame, CancellationToken ct = default);
}
