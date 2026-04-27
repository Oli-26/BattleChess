using System.Diagnostics;
using Chess;
using ChessArena.Core.Bots.Endgame;

namespace ChessArena.Core.Bots.Strategies;

// Iterative-deepening alpha-beta minimax that combines material with
// piece-square tables (and optionally mobility / king safety / pawn structure
// when constructed with EvalAdvanced.Mode.Full). Same time-budgeted control
// flow as the baseline MinimaxStrategy so the matchup matrix is a clean
// apples-to-apples comparison: identical search, richer eval.
public class MinimaxPstStrategy : IChessStrategy
{
    public string Name { get; }
    private readonly EvalAdvanced.Mode _mode;
    private readonly IEndgameTablebase _tb;
    private const int MaxDepth = 20;

    public MinimaxPstStrategy(string name = "MinimaxPst",
                              EvalAdvanced.Mode mode = EvalAdvanced.Mode.PstOnly,
                              IEndgameTablebase? tb = null)
    {
        Name = name;
        _mode = mode;
        _tb = tb ?? new NoOpEndgameTablebase();
    }

    public Move PickMove(ChessBoard board, TimeSpan budget, CancellationToken ct, Action<string> emitInfo)
    {
        var rootMoves = board.Moves();
        if (rootMoves.Length == 0) throw new InvalidOperationException("no legal moves");

        var whiteToMove = board.Turn == PieceColor.White;
        Move bestOverall = rootMoves[0];
        var totalNodes = 0L;
        var sw = Stopwatch.StartNew();

        for (var depth = 1; depth <= MaxDepth; depth++)
        {
            Move? bestThisDepth = null;
            var bestScore = whiteToMove ? int.MinValue : int.MaxValue;
            var completed = true;
            var nodesThisDepth = 0L;

            foreach (var m in rootMoves)
            {
                if (ct.IsCancellationRequested) { completed = false; break; }

                var child = StrategyHelpers.TryApply(board, m);
                if (child is null) continue;
                nodesThisDepth++;

                int score;
                try
                {
                    score = Search(child, depth - 1, int.MinValue, int.MaxValue, ct, ref nodesThisDepth);
                }
                catch (OperationCanceledException)
                {
                    completed = false;
                    break;
                }

                if (whiteToMove ? score > bestScore : score < bestScore)
                {
                    bestScore = score;
                    bestThisDepth = m;
                }
            }

            totalNodes += nodesThisDepth;

            if (completed && bestThisDepth is not null)
            {
                bestOverall = bestThisDepth;
                emitInfo($"info depth {depth} nodes {totalNodes} time {sw.ElapsedMilliseconds} score cp {bestScore}");
            }
            else
            {
                emitInfo($"info nodes {totalNodes} time {sw.ElapsedMilliseconds}");
                break;
            }
        }

        return bestOverall;
    }

    private int Search(ChessBoard board, int depth, int alpha, int beta, CancellationToken ct, ref long nodes)
    {
        ct.ThrowIfCancellationRequested();
        if (depth == 0 || board.IsEndGame) return Evaluate(board);

        var moves = board.Moves();
        if (moves.Length == 0) return Evaluate(board);

        if (board.Turn == PieceColor.White)
        {
            var value = int.MinValue;
            foreach (var m in moves)
            {
                ct.ThrowIfCancellationRequested();
                var child = StrategyHelpers.TryApply(board, m);
                if (child is null) continue;
                nodes++;
                value = Math.Max(value, Search(child, depth - 1, alpha, beta, ct, ref nodes));
                alpha = Math.Max(alpha, value);
                if (alpha >= beta) break;
            }
            return value;
        }
        else
        {
            var value = int.MaxValue;
            foreach (var m in moves)
            {
                ct.ThrowIfCancellationRequested();
                var child = StrategyHelpers.TryApply(board, m);
                if (child is null) continue;
                nodes++;
                value = Math.Min(value, Search(child, depth - 1, alpha, beta, ct, ref nodes));
                beta = Math.Min(beta, value);
                if (alpha >= beta) break;
            }
            return value;
        }
    }

    private int Evaluate(ChessBoard b)
    {
        if (b.IsEndGame && b.EndGame?.EndgameType == EndgameType.Checkmate)
            return b.Turn == PieceColor.White ? -100000 : 100000;

        // If we're inside the tablebase's piece-count window, prefer the
        // exact answer over heuristic eval. NoOp returns null so this is a
        // free pass-through until a real probe ships.
        if (_tb.MaxPieces > 0 && CountPieces(b) <= _tb.MaxPieces)
        {
            var tb = _tb.Probe(b);
            if (tb is { } r)
                return b.Turn == PieceColor.White ? r.ToCentipawns() : -r.ToCentipawns();
        }

        return EvalAdvanced.Score(b, _mode);
    }

    private static int CountPieces(ChessBoard b)
    {
        int n = 0;
        for (short f = 0; f < 8; f++)
        for (short r = 0; r < 8; r++)
            if (b[f, r] is not null) n++;
        return n;
    }
}
