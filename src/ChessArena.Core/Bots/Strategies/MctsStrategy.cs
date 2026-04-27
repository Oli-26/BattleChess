using System.Diagnostics;
using Chess;

namespace ChessArena.Core.Bots.Strategies;

// Monte Carlo Tree Search with UCB1 selection and random playouts.
//
// Genuinely uses the budget differently from alpha-beta minimax — no fixed
// depth, time spent expands the tree where it disagrees most with the
// playout-derived expectation. Tends to find long-term positional moves that
// shallow alpha-beta misses, while losing tactics that need deep verification.
// Good rock-paper-scissors content for the matchup matrix.
//
// Implementation notes:
//   - One ChessBoard per node (cloned on expansion). Avoids replaying move
//     histories from scratch and keeps node code simple at the cost of memory.
//   - Wins stored from the perspective of the side that *just moved* into
//     this node — flipped on backprop walk so each parent sees its own POV.
//   - Rollout caps at 60 plies; positions still on the board adjudicate by
//     material delta rather than declaring a draw.
public class MctsStrategy : IChessStrategy
{
    public string Name => "MCTS";

    private const double UcbC = 1.4;       // sqrt(2) — standard UCB1 exploration constant
    private const int RolloutCap = 60;     // ply cap for random playouts
    private static readonly Random _seedRng = new();

    public Move PickMove(ChessBoard board, TimeSpan budget, CancellationToken ct, Action<string> emitInfo)
    {
        var legal = board.Moves();
        if (legal.Length == 0) throw new InvalidOperationException("no legal moves");

        var rng = new Random(unchecked(_seedRng.Next() ^ Environment.TickCount));
        var root = new Node(parent: null, moveFromParent: null, board: StrategyHelpers.Clone(board));
        var sw = Stopwatch.StartNew();
        long iterations = 0;

        while (!ct.IsCancellationRequested)
        {
            // Selection — descend with UCB1 until we hit a node with untried moves.
            var node = root;
            while (node.UntriedMoves.Count == 0 && node.Children.Count > 0)
                node = SelectUcb(node);

            // Expansion — one new child per iteration.
            if (node.UntriedMoves.Count > 0 && !node.Board.IsEndGame)
            {
                var idx = rng.Next(node.UntriedMoves.Count);
                var move = node.UntriedMoves[idx];
                node.UntriedMoves.RemoveAt(idx);
                var nextBoard = StrategyHelpers.TryApply(node.Board, move);
                if (nextBoard is null) continue;
                node = new Node(parent: node, moveFromParent: move, board: nextBoard);
                node.Parent!.Children.Add(node);
            }

            // Simulation — random playout from this node.
            double result = Rollout(node.Board, rng);

            // Backpropagation — alternate perspective each parent step.
            // `result` is from the perspective of the side that just moved
            // into `node`. Walking up, that flips at every level.
            var n = node;
            double r = result;
            while (n is not null)
            {
                n.Visits++;
                n.Wins += r;
                r = 1.0 - r;
                n = n.Parent;
            }

            iterations++;
            if ((iterations & 0xFFF) == 0)
                emitInfo($"info nodes {iterations} time {sw.ElapsedMilliseconds}");
        }

        // Most-visited root child is the chosen move (more robust than highest
        // win rate — matches typical MCTS practice).
        var bestChild = root.Children.OrderByDescending(c => c.Visits).First();
        emitInfo($"info nodes {iterations} time {sw.ElapsedMilliseconds} score cp {(int)((bestChild.Wins / Math.Max(1, bestChild.Visits) - 0.5) * 200)}");
        return bestChild.MoveFromParent!;
    }

    private static Node SelectUcb(Node parent)
    {
        var lnN = Math.Log(Math.Max(1, parent.Visits));
        Node? best = null;
        double bestScore = double.NegativeInfinity;
        foreach (var c in parent.Children)
        {
            // Unvisited children take precedence — UCB1 sets exploitation = 0
            // and exploration = +inf for those.
            double score = c.Visits == 0
                ? double.PositiveInfinity
                : (c.Wins / c.Visits) + UcbC * Math.Sqrt(lnN / c.Visits);
            if (score > bestScore) { bestScore = score; best = c; }
        }
        return best!;
    }

    // Random playout returning value from the perspective of the side that
    // just moved into `start`. 1 = that side won, 0 = that side lost,
    // 0.5 = draw or material-based adjudication near 0.
    private static double Rollout(ChessBoard start, Random rng)
    {
        var board = StrategyHelpers.Clone(start);
        var sideAfter = Opposite(board.Turn); // side that just moved into `start`

        for (var ply = 0; ply < RolloutCap; ply++)
        {
            if (board.IsEndGame)
            {
                var e = board.EndGame;
                if (e is null) return 0.5;
                if (e.EndgameType == EndgameType.Checkmate)
                    return e.WonSide == sideAfter ? 1.0 : 0.0;
                return 0.5; // any drawn endgame
            }
            var moves = board.Moves();
            if (moves.Length == 0) return 0.5;
            var pick = moves[rng.Next(moves.Length)];
            if (!board.Move(pick)) return 0.5; // shouldn't happen
        }

        // Adjudicate by material delta.
        var diff = PieceValues.Material(board);
        var fromSide = sideAfter == PieceColor.White ? diff : -diff;
        if (fromSide > 200) return 1.0;
        if (fromSide < -200) return 0.0;
        return 0.5;
    }

    private static PieceColor Opposite(PieceColor c) =>
        c == PieceColor.White ? PieceColor.Black : PieceColor.White;

    private sealed class Node
    {
        public Node? Parent;
        public Move? MoveFromParent;
        public ChessBoard Board;
        public List<Node> Children = new();
        public List<Move> UntriedMoves;
        public long Visits;
        public double Wins;

        public Node(Node? parent, Move? moveFromParent, ChessBoard board)
        {
            Parent = parent;
            MoveFromParent = moveFromParent;
            Board = board;
            UntriedMoves = board.Moves().ToList();
        }
    }
}
