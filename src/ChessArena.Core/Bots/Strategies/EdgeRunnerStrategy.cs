using Chess;

namespace ChessArena.Core.Bots.Strategies;

// Deliberately anti-centralising — pushes pieces toward the edges and corners.
// Usually loses, but punishes bots that mismanage rim pieces.
public class EdgeRunnerStrategy : IChessStrategy
{
    public string Name => "EdgeRunner";

    public Move PickMove(ChessBoard board, TimeSpan budget, CancellationToken ct, Action<string> emitInfo)
    {
        var moves = board.Moves();
        return StrategyHelpers.PickBest(moves, m =>
        {
            // Inverse of centrality — 6 at corner, 0 at centre.
            var anti = 6 - StrategyHelpers.Centrality(m.NewPosition.X, m.NewPosition.Y);
            double score = anti * 10;
            if (m.CapturedPiece is not null)
                score += PieceValues.Of(m.CapturedPiece.Type) / 10.0;
            return score;
        });
    }
}
