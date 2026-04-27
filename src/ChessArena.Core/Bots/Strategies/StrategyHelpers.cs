using Chess;

namespace ChessArena.Core.Bots.Strategies;

internal static class StrategyHelpers
{
    // Pick the move with the highest score. Ties broken randomly so two games
    // between the same bots won't be carbon copies.
    public static Move PickBest(
        IReadOnlyList<Move> moves,
        Func<Move, double> score,
        Random? rng = null)
    {
        rng ??= Random.Shared;
        var best = moves[0];
        var bestScore = double.NegativeInfinity;
        var tieCount = 0;
        foreach (var m in moves)
        {
            var s = score(m);
            if (s > bestScore)
            {
                bestScore = s;
                best = m;
                tieCount = 1;
            }
            else if (s == bestScore)
            {
                tieCount++;
                if (rng.Next(tieCount) == 0) best = m;
            }
        }
        return best;
    }

    public static int FileOf(Position p) => p.X;
    public static int RankOf(Position p) => p.Y;

    public static int ManhattanDist(Position a, Position b) =>
        Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y);

    // 0 at corner, 6 at centre square. Higher = more central.
    public static int Centrality(int file, int rank)
    {
        var df = Math.Min(file, 7 - file);
        var dr = Math.Min(rank, 7 - rank);
        return df + dr;
    }

    // Find square of the king of the given colour.
    public static Position? FindKing(ChessBoard b, PieceColor color)
    {
        for (short f = 0; f < 8; f++)
        for (short r = 0; r < 8; r++)
        {
            var p = b[f, r];
            if (p is null) continue;
            if (p.Type == PieceType.King && p.Color == color)
                return new Position(f, r);
        }
        return null;
    }

    public static ChessBoard Clone(ChessBoard b) => ChessBoard.LoadFromFen(b.ToFen());

    // Apply a legal move on a clone. Returns null if the move isn't legal in the clone.
    public static ChessBoard? TryApply(ChessBoard board, Move move)
    {
        var clone = Clone(board);
        var resolved = UciConvert.Resolve(clone, UciConvert.ToUci(move));
        if (resolved is null) return null;
        if (!clone.Move(resolved)) return null;
        return clone;
    }
}
