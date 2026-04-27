using Microsoft.AspNetCore.SignalR;

namespace ChessArena.Web.Hubs;

// Clients join a per-match group; server pushes FEN + move events.
public class MatchHub : Hub
{
    public Task Subscribe(string matchId) =>
        Groups.AddToGroupAsync(Context.ConnectionId, matchId);

    public Task Unsubscribe(string matchId) =>
        Groups.RemoveFromGroupAsync(Context.ConnectionId, matchId);
}
