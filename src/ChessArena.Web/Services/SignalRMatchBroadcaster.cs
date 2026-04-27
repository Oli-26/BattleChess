using ChessArena.Core.Arena;
using ChessArena.Web.Hubs;
using Microsoft.AspNetCore.SignalR;

namespace ChessArena.Web.Services;

public class SignalRMatchBroadcaster : IMatchBroadcaster
{
    private readonly IHubContext<MatchHub> _hub;

    public SignalRMatchBroadcaster(IHubContext<MatchHub> hub) => _hub = hub;

    public async Task PublishAsync(LiveMatchFrame frame, CancellationToken ct = default)
    {
        // Send to the match-specific group (subscribers who picked a match)
        // AND to all connected clients (so the "Live" no-id page sees every
        // frame and can latch onto the first match it sees).
        await _hub.Clients.Group(frame.MatchId).SendAsync("Frame", frame, ct);
        await _hub.Clients.All.SendAsync("Frame", frame, ct);
    }
}
