using Chess;

namespace ChessArena.Core.Bots.Strategies;

// Scores by how close the moving piece lands to the enemy king, with a
// big bonus for checks / mates. Material is a minor tiebreaker.
public class KingHunterStrategy : IChessStrategy
{
    public string Name => "KingHunter";

    public Move PickMove(ChessBoard board, TimeSpan budget, CancellationToken ct, Action<string> emitInfo)
    {
        var moves = board.Moves();
        var enemyColor = board.Turn == PieceColor.White ? PieceColor.Black : PieceColor.White;

        return StrategyHelpers.PickBest(moves, m =>
        {
            var after = StrategyHelpers.TryApply(board, m);
            if (after is null) return double.NegativeInfinity;

            double score = 0;
            if (after.IsEndGame && after.EndGame?.EndgameType == EndgameType.Checkmate)
                score += 100_000;
            if (after.WhiteKingChecked || after.BlackKingChecked)
                score += 500;

            var enemyKing = StrategyHelpers.FindKing(after, enemyColor);
            if (enemyKing is { } kingSquare)
            {
                var dist = StrategyHelpers.ManhattanDist(m.NewPosition, kingSquare);
                score += (14 - dist) * 10; // closer to enemy king = better
            }

            if (m.CapturedPiece is not null)
                score += PieceValues.Of(m.CapturedPiece.Type) * 0.2;

            return score;
        });
    }
}
