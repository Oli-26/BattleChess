using System.Diagnostics;
using Chess;

namespace ChessArena.Core.Bots.Strategies;

// Iterative deepening alpha-beta minimax with material eval.
// Emits UCI `info depth N nodes M time T` after each completed iteration so
// the arbiter can account for compute used.
public class MinimaxStrategy : IChessStrategy
{
    public string Name => "Minimax";
    private const int MaxDepth = 20;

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

    private static int Search(ChessBoard board, int depth, int alpha, int beta, CancellationToken ct, ref long nodes)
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

    private static int Evaluate(ChessBoard b)
    {
        if (b.IsEndGame && b.EndGame?.EndgameType == EndgameType.Checkmate)
        {
            return b.Turn == PieceColor.White ? -100000 : 100000;
        }
        return PieceValues.Material(b);
    }
}
