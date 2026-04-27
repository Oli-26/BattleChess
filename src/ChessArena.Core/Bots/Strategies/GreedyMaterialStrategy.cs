using Chess;

namespace ChessArena.Core.Bots.Strategies;

// Always takes the highest-value capture available. No capture? random.
public class GreedyMaterialStrategy : IChessStrategy
{
    public string Name => "GreedyMaterial";
    private readonly Random _rng = Random.Shared;

    public Move PickMove(ChessBoard board, TimeSpan budget, CancellationToken ct, Action<string> emitInfo)
    {
        var moves = board.Moves();
        Move? best = null;
        var bestVal = 0;
        foreach (var m in moves)
        {
            if (m.CapturedPiece is null) continue;
            var v = PieceValues.Of(m.CapturedPiece.Type);
            if (v > bestVal)
            {
                bestVal = v;
                best = m;
            }
        }
        return best ?? moves[_rng.Next(moves.Length)];
    }
}
