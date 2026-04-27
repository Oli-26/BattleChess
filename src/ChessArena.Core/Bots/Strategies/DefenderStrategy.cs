using Chess;

namespace ChessArena.Core.Bots.Strategies;

// Picks the move that minimises the value of our pieces the opponent can
// immediately capture. Effectively "don't hang material".
public class DefenderStrategy : IChessStrategy
{
    public string Name => "Defender";

    public Move PickMove(ChessBoard board, TimeSpan budget, CancellationToken ct, Action<string> emitInfo)
    {
        var moves = board.Moves();
        var mySide = board.Turn;

        return StrategyHelpers.PickBest(moves, m =>
        {
            var after = StrategyHelpers.TryApply(board, m);
            if (after is null) return double.NegativeInfinity;

            // Highest-value enemy capture available after our move = threat.
            var threat = 0;
            foreach (var reply in after.Moves())
            {
                if (reply.CapturedPiece is null) continue;
                if (reply.CapturedPiece.Color != mySide) continue;
                var v = PieceValues.Of(reply.CapturedPiece.Type);
                if (v > threat) threat = v;
            }

            double score = -threat * 10;
            // Modest bonus for our own captures so we don't just shuffle forever.
            if (m.CapturedPiece is not null)
                score += PieceValues.Of(m.CapturedPiece.Type);
            return score;
        });
    }
}
