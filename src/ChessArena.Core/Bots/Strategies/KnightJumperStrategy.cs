using Chess;

namespace ChessArena.Core.Bots.Strategies;

// Always moves a knight if any knight move is legal. Else random.
public class KnightJumperStrategy : IChessStrategy
{
    public string Name => "KnightJumper";
    private readonly Random _rng = Random.Shared;

    public Move PickMove(ChessBoard board, TimeSpan budget, CancellationToken ct, Action<string> emitInfo)
    {
        var moves = board.Moves();
        var knightMoves = moves.Where(m => m.Piece.Type == PieceType.Knight).ToArray();
        if (knightMoves.Length > 0)
        {
            var bestCap = knightMoves
                .Where(m => m.CapturedPiece is not null)
                .OrderByDescending(m => PieceValues.Of(m.CapturedPiece!.Type))
                .FirstOrDefault();
            return bestCap ?? knightMoves[_rng.Next(knightMoves.Length)];
        }
        return moves[_rng.Next(moves.Length)];
    }
}
