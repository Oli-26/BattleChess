using Chess;

namespace ChessArena.Core.Bots.Strategies;

// Moves the queen every chance it gets. Plays random moves otherwise.
public class QueenLoverStrategy : IChessStrategy
{
    public string Name => "QueenLover";
    private readonly Random _rng = Random.Shared;

    public Move PickMove(ChessBoard board, TimeSpan budget, CancellationToken ct, Action<string> emitInfo)
    {
        var moves = board.Moves();
        var queenMoves = moves.Where(m => m.Piece.Type == PieceType.Queen).ToArray();
        if (queenMoves.Length > 0)
        {
            // Prefer captures within queen moves.
            var bestCap = queenMoves
                .Where(m => m.CapturedPiece is not null)
                .OrderByDescending(m => PieceValues.Of(m.CapturedPiece!.Type))
                .FirstOrDefault();
            return bestCap ?? queenMoves[_rng.Next(queenMoves.Length)];
        }
        return moves[_rng.Next(moves.Length)];
    }
}
