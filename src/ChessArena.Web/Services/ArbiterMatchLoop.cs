using ChessArena.Core.Arena;
using ChessArena.Core.Models;
using ChessArena.Core.Services;

namespace ChessArena.Web.Services;

// Picks two bots at random, runs a match via the Arbiter, updates Elo,
// then loops forever. Replaces the old scripted MatchSimulator.
public class ArbiterMatchLoop : BackgroundService
{
    private readonly IServiceProvider _sp;
    private readonly ILogger<ArbiterMatchLoop> _log;
    private readonly Random _rng = Random.Shared;

    public ArbiterMatchLoop(IServiceProvider sp, ILogger<ArbiterMatchLoop> log)
    {
        _sp = sp;
        _log = log;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try { await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken); }
        catch (OperationCanceledException) { return; }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _sp.CreateScope();
                var store = scope.ServiceProvider.GetRequiredService<IArenaStore>();
                var factory = scope.ServiceProvider.GetRequiredService<IBotRunnerFactory>();
                var broadcaster = scope.ServiceProvider.GetRequiredService<IMatchBroadcaster>();
                var queue = scope.ServiceProvider.GetRequiredService<IMatchQueue>();
                var settings = scope.ServiceProvider.GetRequiredService<LadderSettings>();
                var tournaments = scope.ServiceProvider.GetRequiredService<ITournamentService>();

                var bots = store.GetBots();
                if (bots.Count < 2)
                {
                    await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
                    continue;
                }

                Bot white, black;
                Match match;
                bool isCustom = false;
                Guid? tournamentId = null;
                int? tournamentRound = null;

                // Always drain queued custom matches first — user clicks run even
                // when the ladder is paused.
                if (queue is ChannelMatchQueue cq && cq.TryDequeue(out var queued) && queued is not null)
                {
                    var existing = store.GetMatch(queued.MatchId);
                    if (existing is null)
                    {
                        _log.LogWarning("Queued match {Id} missing from store", queued.MatchId);
                        continue;
                    }
                    var w = bots.FirstOrDefault(b => b.Id == existing.WhiteBotId);
                    var b = bots.FirstOrDefault(b => b.Id == existing.BlackBotId);
                    if (w is null || b is null)
                    {
                        _log.LogWarning("Queued match {Id}: bot missing", queued.MatchId);
                        continue;
                    }
                    white = w;
                    black = b;
                    match = existing;
                    match.StartedAt = DateTime.UtcNow;
                    isCustom = true;
                }
                else if (tournaments.PeekNext() is { } pending)
                {
                    if (!settings.Enabled)
                    {
                        await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
                        continue;
                    }
                    var (t, p, w, b) = pending;
                    white = w;
                    black = b;
                    match = new Match
                    {
                        WhiteBotId = white.Id,
                        BlackBotId = black.Id,
                        WhiteBotName = white.Name,
                        BlackBotName = black.Name,
                        Mode = white.Mode,
                        MoveTimeMs = t.MoveTimeMs,
                    };
                    store.AddMatch(match);
                    tournaments.AttachMatch(t.Id, p.Round, white.Id, black.Id, match.Id);
                    tournamentId = t.Id;
                    tournamentRound = p.Round;
                }
                else
                {
                    if (!settings.Enabled)
                    {
                        // Training paused — idle briefly, check queue again.
                        await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
                        continue;
                    }
                    (white, black) = PickPair(bots);
                    match = new Match
                    {
                        WhiteBotId = white.Id,
                        BlackBotId = black.Id,
                        WhiteBotName = white.Name,
                        BlackBotName = black.Name,
                        Mode = white.Mode,
                    };
                    store.AddMatch(match);
                }

                _log.LogInformation("Match {Id} ({Custom}): {W} (white) vs {B} (black) @ {Mt}ms",
                    match.Id, isCustom ? "custom" : "ladder", white.Name, black.Name, match.MoveTimeMs);

                var runnerW = factory.Create(white);
                var runnerB = factory.Create(black);
                var arbiter = new Arbiter(broadcaster);

                MatchReport report;
                try
                {
                    report = await arbiter.RunAsync(match, runnerW, runnerB, stoppingToken);
                }
                catch (Exception ex)
                {
                    _log.LogWarning(ex, "Match {Id} threw", match.Id);
                    match.Result = MatchResult.Aborted;
                    match.TerminationReason = ex.GetType().Name;
                    match.FinishedAt = DateTime.UtcNow;
                    store.UpdateMatch(match);
                    await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
                    continue;
                }

                ApplyElo(store, white, black, report.Result);
                AccumulateBotCompute(store, white, black, match);
                store.UpdateMatch(match);

                if (tournamentId is not null)
                    tournaments.RecordResult(match.Id, report.Result);
                _log.LogInformation(
                    "Match {Id} done: {R} ({Reason}) | W {Wn} nodes/{Wms}ms d{Wd} | B {Bn} nodes/{Bms}ms d{Bd}",
                    match.Id, report.Result, report.TerminationReason,
                    match.WhiteNodes, match.WhiteThinkMs, match.WhiteMaxDepth,
                    match.BlackNodes, match.BlackThinkMs, match.BlackMaxDepth);

                // Only ladder matches respect the user-configurable pace. Custom
                // matches fall through immediately so the user's next queued
                // game doesn't wait for the ladder delay.
                var delay = isCustom ? TimeSpan.Zero : TimeSpan.FromSeconds(settings.DelaySeconds);
                if (delay > TimeSpan.Zero)
                    await Task.Delay(delay, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "Match loop error");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }

    private (Bot white, Bot black) PickPair(IReadOnlyList<Bot> bots)
    {
        var i = _rng.Next(bots.Count);
        int j;
        do { j = _rng.Next(bots.Count); } while (j == i);
        return (bots[i], bots[j]);
    }

    private static void ApplyElo(IArenaStore store, Bot white, Bot black, MatchResult result)
    {
        // Simple Elo, K=32.
        const int K = 32;
        var expW = 1.0 / (1.0 + Math.Pow(10, (black.Elo - white.Elo) / 400.0));
        var expB = 1.0 - expW;
        var scoreW = result switch
        {
            MatchResult.WhiteWin => 1.0,
            MatchResult.BlackWin => 0.0,
            MatchResult.Draw => 0.5,
            _ => 0.5,
        };
        var scoreB = 1.0 - scoreW;

        white.Elo = (int)Math.Round(white.Elo + K * (scoreW - expW));
        black.Elo = (int)Math.Round(black.Elo + K * (scoreB - expB));

        switch (result)
        {
            case MatchResult.WhiteWin: white.Wins++; black.Losses++; break;
            case MatchResult.BlackWin: black.Wins++; white.Losses++; break;
            case MatchResult.Draw: white.Draws++; black.Draws++; break;
        }

        store.UpdateBot(white);
        store.UpdateBot(black);
    }

    private static void AccumulateBotCompute(IArenaStore store, Bot white, Bot black, Match match)
    {
        white.TotalThinkMs += match.WhiteThinkMs;
        white.TotalNodes += match.WhiteNodes;
        black.TotalThinkMs += match.BlackThinkMs;
        black.TotalNodes += match.BlackNodes;
        store.UpdateBot(white);
        store.UpdateBot(black);
    }
}
