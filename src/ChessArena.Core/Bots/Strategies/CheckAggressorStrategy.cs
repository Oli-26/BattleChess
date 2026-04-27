using Chess;

namespace ChessArena.Core.Bots.Strategies;

// Prioritise: checkmate > check > best capture > random.
public class CheckAggressorStrategy : IChessStrategy
{
    public string Name => "CheckAggressor";
    private readonly Random _rng = Random.Shared;

    public Move PickMove(ChessBoard board, TimeSpan budget, CancellationToken ct, Action<string> emitInfo)
    {
        var moves = board.Moves();

        // Probe each move to spot checks/mates on a cloned board.
        Move? bestCheck = null;
        Move? mate = null;
        Move? bestCapture = null;
        var bestCapVal = 0;

        foreach (var m in moves)
        {
            if (m.CapturedPiece is not null)
            {
                var v = PieceValues.Of(m.CapturedPiece.Type);
                if (v > bestCapVal) { bestCapVal = v; bestCapture = m; }
            }

            var clone = ChessBoard.LoadFromFen(board.ToFen());
            var replay = UciConvert.Resolve(clone, UciConvert.ToUci(m));
            if (replay is null) continue;
            clone.Move(replay);
            if (clone.IsEndGame && clone.EndGame?.EndgameType == EndgameType.Checkmate)
            {
                mate = m;
                break;
            }
            if (clone.WhiteKingChecked || clone.BlackKingChecked)
            {
                bestCheck = m;
            }
        }

        if (mate is not null) return mate;
        if (bestCheck is not null) return bestCheck;
        if (bestCapture is not null) return bestCapture;
        return moves[_rng.Next(moves.Length)];
    }
}
