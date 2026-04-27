using Chess;

namespace ChessArena.Core.Bots.Strategies;

// Prefers moves that land pieces in or near the centre.
public class CentralizerStrategy : IChessStrategy
{
    public string Name => "Centralizer";

    public Move PickMove(ChessBoard board, TimeSpan budget, CancellationToken ct, Action<string> emitInfo)
    {
        var moves = board.Moves();
        return StrategyHelpers.PickBest(moves, m =>
        {
            double score = StrategyHelpers.Centrality(m.NewPosition.X, m.NewPosition.Y) * 10;
            if (m.CapturedPiece is not null)
                score += PieceValues.Of(m.CapturedPiece.Type) / 10.0;
            return score;
        });
    }
}
