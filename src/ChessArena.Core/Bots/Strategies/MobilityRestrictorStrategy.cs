using Chess;

namespace ChessArena.Core.Bots.Strategies;

// Picks the move that leaves the opponent with the fewest legal replies.
// Naturally tends toward pins, forks, and constriction.
public class MobilityRestrictorStrategy : IChessStrategy
{
    public string Name => "MobilityRestrictor";

    public Move PickMove(ChessBoard board, TimeSpan budget, CancellationToken ct, Action<string> emitInfo)
    {
        var moves = board.Moves();
        return StrategyHelpers.PickBest(moves, m =>
        {
            var after = StrategyHelpers.TryApply(board, m);
            if (after is null) return double.NegativeInfinity;

            // Fewer opponent moves = higher score for us.
            var oppMoveCount = after.Moves().Length;
            double score = -oppMoveCount;

            if (after.IsEndGame && after.EndGame?.EndgameType == EndgameType.Checkmate)
                score += 100_000; // winning mate — obviously preferred

            if (m.CapturedPiece is not null)
                score += PieceValues.Of(m.CapturedPiece.Type) * 0.1;
            return score;
        });
    }
}
