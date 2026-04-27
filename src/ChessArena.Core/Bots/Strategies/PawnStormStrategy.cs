using Chess;

namespace ChessArena.Core.Bots.Strategies;

// Prefers pawn moves, especially advances. Falls back to captures then random.
public class PawnStormStrategy : IChessStrategy
{
    public string Name => "PawnStorm";

    public Move PickMove(ChessBoard board, TimeSpan budget, CancellationToken ct, Action<string> emitInfo)
    {
        var moves = board.Moves();
        var side = board.Turn;
        return StrategyHelpers.PickBest(moves, m =>
        {
            double score = 0;
            if (m.Piece.Type == PieceType.Pawn) score += 1000;

            // Further advance = higher score (toward the 8th rank for white).
            var fromR = m.OriginalPosition.Y;
            var toR = m.NewPosition.Y;
            var advance = side == PieceColor.White ? (toR - fromR) : (fromR - toR);
            score += advance * 50;

            if (m.CapturedPiece is not null)
                score += PieceValues.Of(m.CapturedPiece.Type);

            return score;
        });
    }
}
