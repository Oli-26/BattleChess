using System.Diagnostics;
using Chess;
using ChessArena.Core.Bots;
using ChessArena.Core.Models;
using ChessArena.Core.Sandbox;

namespace ChessArena.Core.Arena;

public record ArbiterOptions
{
    // Hard per-move deadline. Strategy slower than this forfeits on timeout.
    public TimeSpan MoveTimeout { get; init; } = TimeSpan.FromSeconds(3);

    // "movetime N" sent to bots (the fair compute budget per move).
    public int GoMovetimeMs { get; init; } = 500;

    // Safety cap — abort after this many plies even if nobody's in mate.
    public int MaxPlies { get; init; } = 200;
}

public class Arbiter
{
    private readonly IMatchBroadcaster _broadcaster;
    private readonly ArbiterOptions _opts;

    public Arbiter(IMatchBroadcaster broadcaster, ArbiterOptions? opts = null)
    {
        _broadcaster = broadcaster;
        _opts = opts ?? new ArbiterOptions();
    }

    public async Task<MatchReport> RunAsync(
        Match match,
        IBotRunner white,
        IBotRunner black,
        CancellationToken ct = default)
    {
        var board = new ChessBoard();
        await white.StartAsync(ct);
        await black.StartAsync(ct);

        try
        {
            await HandshakeAsync(white, ct);
            await HandshakeAsync(black, ct);

            await PushFrame(match, ply: 0, board.ToFen(), lastMove: null, isFinal: false, result: null, ct);

            for (var ply = 0; ply < _opts.MaxPlies; ply++)
            {
                var side = board.Turn == PieceColor.White ? white : black;
                var sideName = board.Turn == PieceColor.White ? match.WhiteBotName : match.BlackBotName;

                // Tell the engine the full move history — "position startpos moves ..." is
                // simplest and avoids relying on each engine's own state tracking.
                var movesStr = match.Moves.Count == 0 ? "" : " moves " + string.Join(' ', match.Moves);
                await side.SendAsync($"position startpos{movesStr}", ct);
                var movetime = match.MoveTimeMs > 0 ? match.MoveTimeMs : _opts.GoMovetimeMs;
                await side.SendAsync($"go movetime {movetime}", ct);

                // Grace window: allow bot up to 2x movetime + 500ms before forfeit.
                var deadline = TimeSpan.FromMilliseconds(movetime * 2 + 500);
                if (deadline < _opts.MoveTimeout) deadline = _opts.MoveTimeout;

                var sw = Stopwatch.StartNew();
                var moveResult = await ReadBestMoveAsync(side, deadline, ct);
                sw.Stop();
                AttributeMetrics(match, board.Turn, sw.ElapsedMilliseconds, moveResult.Stats);

                if (moveResult.Uci is null)
                {
                    return await FinishAsync(match, board, winner: Opposite(board.Turn),
                        reason: $"timeout-or-crash ({sideName})", ct);
                }
                if (moveResult.Uci == "0000")
                {
                    return await FinishAsync(match, board, winner: Opposite(board.Turn),
                        reason: $"resign-or-nullmove ({sideName})", ct);
                }

                var legal = UciConvert.Resolve(board, moveResult.Uci);
                if (legal is null)
                {
                    return await FinishAsync(match, board, winner: Opposite(board.Turn),
                        reason: $"illegal-move {moveResult.Uci} by {sideName}", ct);
                }

                board.Move(legal);
                match.Moves.Add(moveResult.Uci);

                var terminal = DetectTermination(board);
                if (terminal is not null)
                {
                    return await FinishAsync(match, board, terminal.Value.winner,
                        terminal.Value.reason, ct,
                        lastMove: moveResult.Uci);
                }

                await PushFrame(match, ply + 1, board.ToFen(), moveResult.Uci, isFinal: false, result: null, ct);
            }

            return await FinishAsync(match, board, winner: null,
                reason: "max-plies (adjudicated draw)", ct);
        }
        finally
        {
            try { await white.SendAsync("quit", ct); } catch { }
            try { await black.SendAsync("quit", ct); } catch { }
            await white.DisposeAsync();
            await black.DisposeAsync();
        }
    }

    private static PieceColor Opposite(PieceColor c) =>
        c == PieceColor.White ? PieceColor.Black : PieceColor.White;

    private static (PieceColor? winner, string reason)? DetectTermination(ChessBoard board)
    {
        if (!board.IsEndGame) return null;
        var e = board.EndGame;
        if (e is null) return (null, "endgame-unknown");
        return e.EndgameType switch
        {
            EndgameType.Checkmate => (e.WonSide, "checkmate"),
            EndgameType.Stalemate => ((PieceColor?)null, "stalemate"),
            EndgameType.FiftyMoveRule => ((PieceColor?)null, "fifty-move-rule"),
            EndgameType.Repetition => ((PieceColor?)null, "threefold-repetition"),
            EndgameType.InsufficientMaterial => ((PieceColor?)null, "insufficient-material"),
            EndgameType.DrawDeclared => ((PieceColor?)null, "draw-declared"),
            EndgameType.Resigned => (e.WonSide, "resignation"),
            EndgameType.Timeout => (e.WonSide, "timeout"),
            _ => (e.WonSide, e.EndgameType.ToString()),
        };
    }

    private async Task HandshakeAsync(IBotRunner bot, CancellationToken ct)
    {
        await bot.SendAsync("uci", ct);
        await WaitForLineAsync(bot, l => l == "uciok", TimeSpan.FromSeconds(2), ct);
        await bot.SendAsync("isready", ct);
        await WaitForLineAsync(bot, l => l == "readyok", TimeSpan.FromSeconds(2), ct);
        await bot.SendAsync("ucinewgame", ct);
    }

    private static async Task<bool> WaitForLineAsync(
        IBotRunner bot, Func<string, bool> pred, TimeSpan timeout, CancellationToken ct)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeout);
        try
        {
            while (true)
            {
                var line = await bot.ReadLineAsync(cts.Token);
                if (line is null) return false;
                if (pred(line)) return true;
            }
        }
        catch (OperationCanceledException) { return false; }
    }

    private readonly record struct MoveStats(long MaxNodes, int MaxDepth);
    private readonly record struct MoveReply(string? Uci, MoveStats Stats);

    private static async Task<MoveReply> ReadBestMoveAsync(
        IBotRunner bot, TimeSpan timeout, CancellationToken ct)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeout);
        long maxNodes = 0;
        int maxDepth = 0;
        try
        {
            while (true)
            {
                var line = await bot.ReadLineAsync(cts.Token);
                if (line is null) return new MoveReply(null, new(maxNodes, maxDepth));
                if (line.StartsWith("info "))
                {
                    ParseInfoLine(line, ref maxNodes, ref maxDepth);
                    continue;
                }
                if (line.StartsWith("bestmove "))
                {
                    var parts = line.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);
                    var uci = parts.Length >= 2 ? parts[1] : null;
                    return new MoveReply(uci, new(maxNodes, maxDepth));
                }
            }
        }
        catch (OperationCanceledException) { return new MoveReply(null, new(maxNodes, maxDepth)); }
    }

    // UCI info line format: `info depth D seldepth S nodes N time T score cp X ...`
    // Tokens are space-separated; we care about depth + nodes only.
    private static void ParseInfoLine(string line, ref long maxNodes, ref int maxDepth)
    {
        var tokens = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (var i = 1; i < tokens.Length - 1; i++)
        {
            switch (tokens[i])
            {
                case "depth":
                    if (int.TryParse(tokens[i + 1], out var d) && d > maxDepth) maxDepth = d;
                    break;
                case "nodes":
                    if (long.TryParse(tokens[i + 1], out var n) && n > maxNodes) maxNodes = n;
                    break;
            }
        }
    }

    private static void AttributeMetrics(Match match, PieceColor sideJustMoved, long elapsedMs, MoveStats stats)
    {
        if (sideJustMoved == PieceColor.White)
        {
            match.WhiteThinkMs += elapsedMs;
            match.WhiteNodes += stats.MaxNodes;
            if (stats.MaxDepth > match.WhiteMaxDepth) match.WhiteMaxDepth = stats.MaxDepth;
        }
        else
        {
            match.BlackThinkMs += elapsedMs;
            match.BlackNodes += stats.MaxNodes;
            if (stats.MaxDepth > match.BlackMaxDepth) match.BlackMaxDepth = stats.MaxDepth;
        }
    }

    private async Task<MatchReport> FinishAsync(
        Match match,
        ChessBoard board,
        PieceColor? winner,
        string reason,
        CancellationToken ct,
        string? lastMove = null)
    {
        match.Result =
            winner is null ? MatchResult.Draw :
            winner == PieceColor.White ? MatchResult.WhiteWin :
            winner == PieceColor.Black ? MatchResult.BlackWin :
            MatchResult.Aborted;
        match.TerminationReason = reason;
        match.FinishedAt = DateTime.UtcNow;

        var resultStr = match.Result switch
        {
            MatchResult.WhiteWin => $"1-0 ({reason})",
            MatchResult.BlackWin => $"0-1 ({reason})",
            MatchResult.Draw => $"1/2-1/2 ({reason})",
            _ => $"* ({reason})",
        };

        await PushFrame(match, match.Moves.Count, board.ToFen(), lastMove, isFinal: true, result: resultStr, ct);
        return new MatchReport(match.Result, reason);
    }

    private Task PushFrame(
        Match match, int ply, string fen, string? lastMove,
        bool isFinal, string? result, CancellationToken ct) =>
        _broadcaster.PublishAsync(new LiveMatchFrame(
            MatchId: match.Id.ToString(),
            Ply: ply,
            Fen: fen,
            LastMoveUci: lastMove,
            IsFinal: isFinal,
            Result: result), ct);
}

public record MatchReport(MatchResult Result, string TerminationReason);
