using ChessArena.Core.Models;

namespace ChessArena.Core.Services;

public interface IArenaStore
{
    IReadOnlyList<Bot> GetBots();
    Bot? GetBot(Guid id);
    void AddBot(Bot bot);

    IReadOnlyList<Match> GetMatches();
    Match? GetMatch(Guid id);
    void AddMatch(Match match);

    // Update stored bot state (elo, win counts). Called after a match finishes.
    void UpdateBot(Bot bot);

    // Persist post-match mutations (moves, result, metrics). Safe to call on
    // the in-memory impl (no-op) since the caller already holds the reference.
    void UpdateMatch(Match match);

    IReadOnlyList<Bot> GetLeaderboard();

    IReadOnlyList<Tournament> GetTournaments();
    Tournament? GetTournament(Guid id);
    void AddTournament(Tournament tournament);
    void UpdateTournament(Tournament tournament);
}
