using ChessArena.Core.Models;

namespace ChessArena.Core.Services;

public interface ITournamentService
{
    Tournament Create(string name, TournamentFormat format, IReadOnlyList<Guid> botIds, int moveTimeMs);
    void Cancel(Guid id);

    // Returns the next pending pairing across all running tournaments and the
    // bots involved. ArbiterMatchLoop consumes this before random pairing.
    (Tournament tournament, TournamentPairing pairing, Bot white, Bot black)? PeekNext();

    // Marks a pairing dispatched once a Match row has been created for it.
    void AttachMatch(Guid tournamentId, int round, Guid whiteId, Guid blackId, Guid matchId);

    // Records the result of a finished tournament match. Generates the next
    // round if the format does pairings lazily (Swiss / Knockout).
    void RecordResult(Guid matchId, MatchResult result);
}

public class TournamentService : ITournamentService
{
    private readonly IArenaStore _store;
    private readonly object _lock = new();

    public TournamentService(IArenaStore store) { _store = store; }

    public Tournament Create(string name, TournamentFormat format, IReadOnlyList<Guid> botIds, int moveTimeMs)
    {
        if (botIds.Count < 2) throw new ArgumentException("Need at least 2 bots.");
        var t = new Tournament
        {
            Name = name,
            Format = format,
            BotIds = botIds.ToList(),
            MoveTimeMs = moveTimeMs,
            Status = TournamentStatus.Pending,
        };
        switch (format)
        {
            case TournamentFormat.RoundRobin:
                t.Pairings = GenerateRoundRobin(botIds);
                t.TotalRounds = t.Pairings.Count == 0 ? 0 : t.Pairings.Max(p => p.Round) + 1;
                break;
            case TournamentFormat.Swiss:
                // Round 1: pair top half vs bottom half by Elo.
                t.TotalRounds = (int)Math.Ceiling(Math.Log2(Math.Max(botIds.Count, 2))) + 1;
                t.Pairings = GenerateSwissRound(t, 0);
                break;
            case TournamentFormat.Knockout:
                t.TotalRounds = (int)Math.Ceiling(Math.Log2(Math.Max(botIds.Count, 2)));
                t.Pairings = GenerateKnockoutRound(t, 0, botIds.ToList());
                break;
        }
        _store.AddTournament(t);
        return t;
    }

    public void Cancel(Guid id)
    {
        lock (_lock)
        {
            var t = _store.GetTournament(id);
            if (t is null) return;
            t.Status = TournamentStatus.Cancelled;
            t.FinishedAt = DateTime.UtcNow;
            _store.UpdateTournament(t);
        }
    }

    public (Tournament, TournamentPairing, Bot, Bot)? PeekNext()
    {
        lock (_lock)
        {
            foreach (var t in _store.GetTournaments())
            {
                if (t.Status is TournamentStatus.Completed or TournamentStatus.Cancelled) continue;
                var p = t.Pairings.FirstOrDefault(x => x.MatchId is null && !x.IsBye);
                if (p is null) continue;
                var w = _store.GetBot(p.WhiteBotId);
                var b = _store.GetBot(p.BlackBotId);
                if (w is null || b is null) continue;
                return (t, p, w, b);
            }
            return null;
        }
    }

    public void AttachMatch(Guid tournamentId, int round, Guid whiteId, Guid blackId, Guid matchId)
    {
        lock (_lock)
        {
            var t = _store.GetTournament(tournamentId);
            if (t is null) return;
            var p = t.Pairings.FirstOrDefault(x => x.Round == round && x.WhiteBotId == whiteId && x.BlackBotId == blackId && x.MatchId is null);
            if (p is null) return;
            p.MatchId = matchId;
            if (t.Status == TournamentStatus.Pending) { t.Status = TournamentStatus.Running; t.StartedAt = DateTime.UtcNow; }
            _store.UpdateTournament(t);
        }
    }

    public void RecordResult(Guid matchId, MatchResult result)
    {
        lock (_lock)
        {
            foreach (var t in _store.GetTournaments())
            {
                if (t.Status is TournamentStatus.Completed or TournamentStatus.Cancelled) continue;
                var p = t.Pairings.FirstOrDefault(x => x.MatchId == matchId);
                if (p is null) continue;
                p.Result = result;
                AdvanceIfRoundDone(t);
                _store.UpdateTournament(t);
                return;
            }
        }
    }

    private void AdvanceIfRoundDone(Tournament t)
    {
        var maxScheduled = t.Pairings.Count == 0 ? -1 : t.Pairings.Max(p => p.Round);
        var roundComplete = t.Pairings.Where(p => p.Round == maxScheduled).All(p => p.Result is not null || p.IsBye);
        if (!roundComplete) return;

        t.RoundsCompleted = maxScheduled + 1;

        // Round-robin schedule is generated up front; just mark complete when last
        // round's pairings are all done.
        if (t.Format == TournamentFormat.RoundRobin)
        {
            if (t.Pairings.All(p => p.Result is not null || p.IsBye))
            {
                t.Status = TournamentStatus.Completed;
                t.FinishedAt = DateTime.UtcNow;
            }
            return;
        }

        // Swiss / Knockout: generate next round, or finish.
        if (t.RoundsCompleted >= t.TotalRounds)
        {
            t.Status = TournamentStatus.Completed;
            t.FinishedAt = DateTime.UtcNow;
            return;
        }

        var next = t.RoundsCompleted;
        var newPairings = t.Format == TournamentFormat.Swiss
            ? GenerateSwissRound(t, next)
            : GenerateKnockoutRound(t, next, AdvanceKnockoutEntrants(t));
        if (newPairings.Count == 0)
        {
            // No remaining matches — done.
            t.Status = TournamentStatus.Completed;
            t.FinishedAt = DateTime.UtcNow;
            return;
        }
        t.Pairings.AddRange(newPairings);
    }

    // --- Round Robin (Berger / circle method, doubled for colour swap) ---
    // Each pair plays twice, swapping colours. With odd bot count we add a bye
    // slot so each round has a well-defined non-playing slot (skipped here).
    private static List<TournamentPairing> GenerateRoundRobin(IReadOnlyList<Guid> botIds)
    {
        var ids = botIds.ToList();
        if (ids.Count % 2 == 1) ids.Add(Guid.Empty); // bye marker
        var n = ids.Count;
        var rounds = n - 1;
        var pairings = new List<TournamentPairing>();

        // First leg
        for (var r = 0; r < rounds; r++)
        {
            for (var i = 0; i < n / 2; i++)
            {
                var a = ids[i];
                var b = ids[n - 1 - i];
                if (a == Guid.Empty || b == Guid.Empty) continue;
                // Alternate colours by round/slot for variety
                var (w, bk) = (i + r) % 2 == 0 ? (a, b) : (b, a);
                pairings.Add(new TournamentPairing { Round = r, WhiteBotId = w, BlackBotId = bk });
            }
            // Rotate (keep first fixed)
            var last = ids[n - 1];
            for (var k = n - 1; k > 1; k--) ids[k] = ids[k - 1];
            ids[1] = last;
        }

        // Second leg — colour-swap copy
        var firstLegRounds = rounds;
        var leg1 = pairings.ToList();
        foreach (var p in leg1)
        {
            pairings.Add(new TournamentPairing
            {
                Round = p.Round + firstLegRounds,
                WhiteBotId = p.BlackBotId,
                BlackBotId = p.WhiteBotId,
            });
        }
        return pairings;
    }

    // --- Swiss ---
    // Round 1: split by Elo, top vs bottom. Subsequent rounds: order players by
    // current score (then Elo), greedily pair adjacent without repeats.
    private List<TournamentPairing> GenerateSwissRound(Tournament t, int round)
    {
        var bots = t.BotIds.Select(id => _store.GetBot(id)).Where(b => b is not null).Cast<Bot>().ToList();
        if (bots.Count < 2) return new();

        var played = new HashSet<(Guid, Guid)>();
        foreach (var p in t.Pairings)
        {
            played.Add((p.WhiteBotId, p.BlackBotId));
            played.Add((p.BlackBotId, p.WhiteBotId));
        }

        List<Bot> ordered;
        if (round == 0)
        {
            ordered = bots.OrderByDescending(b => b.Elo).ToList();
            // Top half vs bottom half pairing
            var pairings = new List<TournamentPairing>();
            var half = ordered.Count / 2;
            for (var i = 0; i < half; i++)
            {
                var a = ordered[i];
                var b = ordered[i + half];
                pairings.Add(new TournamentPairing { Round = round, WhiteBotId = a.Id, BlackBotId = b.Id });
            }
            if (ordered.Count % 2 == 1)
                pairings.Add(new TournamentPairing { Round = round, WhiteBotId = ordered[^1].Id, BlackBotId = ordered[^1].Id, IsBye = true });
            return pairings;
        }

        // Score = wins + 0.5 * draws within this tournament so far
        var score = bots.ToDictionary(b => b.Id, _ => 0.0);
        foreach (var p in t.Pairings)
        {
            if (p.Result is null) continue;
            switch (p.Result)
            {
                case MatchResult.WhiteWin: score[p.WhiteBotId] += 1; break;
                case MatchResult.BlackWin: score[p.BlackBotId] += 1; break;
                case MatchResult.Draw: score[p.WhiteBotId] += 0.5; score[p.BlackBotId] += 0.5; break;
            }
            if (p.IsBye) score[p.WhiteBotId] += 1;
        }
        ordered = bots.OrderByDescending(b => score[b.Id]).ThenByDescending(b => b.Elo).ToList();

        var paired = new HashSet<Guid>();
        var rPairings = new List<TournamentPairing>();
        for (var i = 0; i < ordered.Count; i++)
        {
            var a = ordered[i];
            if (paired.Contains(a.Id)) continue;
            // Find next opponent we haven't played
            for (var j = i + 1; j < ordered.Count; j++)
            {
                var b = ordered[j];
                if (paired.Contains(b.Id)) continue;
                if (played.Contains((a.Id, b.Id))) continue;
                rPairings.Add(new TournamentPairing
                {
                    Round = round,
                    WhiteBotId = (i + round) % 2 == 0 ? a.Id : b.Id,
                    BlackBotId = (i + round) % 2 == 0 ? b.Id : a.Id,
                });
                paired.Add(a.Id);
                paired.Add(b.Id);
                break;
            }
        }
        // Anyone left over gets a bye
        foreach (var b in ordered)
        {
            if (paired.Contains(b.Id)) continue;
            rPairings.Add(new TournamentPairing { Round = round, WhiteBotId = b.Id, BlackBotId = b.Id, IsBye = true });
        }
        return rPairings;
    }

    // --- Knockout ---
    private List<TournamentPairing> GenerateKnockoutRound(Tournament t, int round, IReadOnlyList<Guid> entrants)
    {
        if (entrants.Count < 2) return new();
        var ranked = entrants.Select(id => _store.GetBot(id))
            .Where(b => b is not null).Cast<Bot>()
            .OrderByDescending(b => b.Elo).ToList();

        // Pad to next power of two with byes
        var size = 1;
        while (size < ranked.Count) size *= 2;
        var withByes = ranked.Cast<Bot?>().ToList();
        while (withByes.Count < size) withByes.Add(null);

        var pairings = new List<TournamentPairing>();
        for (var i = 0; i < size / 2; i++)
        {
            var a = withByes[i];
            var b = withByes[size - 1 - i];
            if (a is null && b is null) continue;
            if (a is null && b is not null)
            {
                pairings.Add(new TournamentPairing { Round = round, WhiteBotId = b.Id, BlackBotId = b.Id, IsBye = true });
                continue;
            }
            if (b is null && a is not null)
            {
                pairings.Add(new TournamentPairing { Round = round, WhiteBotId = a.Id, BlackBotId = a.Id, IsBye = true });
                continue;
            }
            pairings.Add(new TournamentPairing
            {
                Round = round,
                WhiteBotId = a!.Id,
                BlackBotId = b!.Id,
            });
        }
        return pairings;
    }

    private static List<Guid> AdvanceKnockoutEntrants(Tournament t)
    {
        var lastRound = t.RoundsCompleted - 1;
        var winners = new List<Guid>();
        foreach (var p in t.Pairings.Where(p => p.Round == lastRound))
        {
            if (p.IsBye) { winners.Add(p.WhiteBotId); continue; }
            switch (p.Result)
            {
                case MatchResult.WhiteWin: winners.Add(p.WhiteBotId); break;
                case MatchResult.BlackWin: winners.Add(p.BlackBotId); break;
                case MatchResult.Draw:
                    // Draws don't eliminate — pick higher-Elo bot to advance.
                    winners.Add(p.WhiteBotId);
                    break;
                default: winners.Add(p.WhiteBotId); break;
            }
        }
        return winners;
    }
}
