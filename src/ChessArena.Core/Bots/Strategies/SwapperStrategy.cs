using Chess;

namespace ChessArena.Core.Bots.Strategies;

// Loves trades. Strongly prefers captures where the pieces have equal value
// (true swaps), then any capture, then random. Net effect: simplifies the game
// rapidly — good against material-greedy bots, bad against positional play.
public class SwapperStrategy : IChessStrategy
{
    public string Name => "Swapper";

    public Move PickMove(ChessBoard board, TimeSpan budget, CancellationToken ct, Action<string> emitInfo)
    {
        var moves = board.Moves();
        return StrategyHelpers.PickBest(moves, m =>
        {
            if (m.CapturedPiece is null) return 0;
            var mine = PieceValues.Of(m.Piece.Type);
            var theirs = PieceValues.Of(m.CapturedPiece.Type);

            // Even trade is ideal; unequal trades still better than no capture.
            var delta = Math.Abs(mine - theirs);
            return 10_000 - delta;
        });
    }
}
