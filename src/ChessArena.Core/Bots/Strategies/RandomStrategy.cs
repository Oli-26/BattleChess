using Chess;

namespace ChessArena.Core.Bots.Strategies;

public class RandomStrategy : IChessStrategy
{
    public string Name => "Random";
    private readonly Random _rng;

    public RandomStrategy(int? seed = null)
    {
        _rng = seed is int s ? new Random(s) : Random.Shared;
    }

    public Move PickMove(ChessBoard board, TimeSpan budget, CancellationToken ct, Action<string> emitInfo)
    {
        var moves = board.Moves();
        return moves[_rng.Next(moves.Length)];
    }
}
