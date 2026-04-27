using Chess;

namespace ChessArena.Core.Bots.Strategies;

// Opening principles: develop knights, then bishops, then castle. Random afterwards.
public class DeveloperStrategy : IChessStrategy
{
    public string Name => "Developer";

    public Move PickMove(ChessBoard board, TimeSpan budget, CancellationToken ct, Action<string> emitInfo)
    {
        var moves = board.Moves();
        var side = board.Turn;
        var homeRank = side == PieceColor.White ? 0 : 7;

        return StrategyHelpers.PickBest(moves, m =>
        {
            double score = 0;

            // Bonus for moving a knight off the home rank.
            if (m.Piece.Type == PieceType.Knight && m.OriginalPosition.Y == homeRank)
                score += 500;
            // Then bishops.
            if (m.Piece.Type == PieceType.Bishop && m.OriginalPosition.Y == homeRank)
                score += 400;
            // Central pawn moves early (e-file, d-file).
            if (m.Piece.Type == PieceType.Pawn &&
                (m.OriginalPosition.X == 3 || m.OriginalPosition.X == 4))
                score += 250;
            // Castling (detected via king moving two squares).
            if (m.Piece.Type == PieceType.King &&
                Math.Abs(m.OriginalPosition.X - m.NewPosition.X) == 2)
                score += 600;

            if (m.CapturedPiece is not null)
                score += PieceValues.Of(m.CapturedPiece.Type) * 0.5;

            // Penalise early queen adventures.
            if (m.Piece.Type == PieceType.Queen && m.OriginalPosition.Y == homeRank)
                score -= 200;

            return score;
        });
    }
}
