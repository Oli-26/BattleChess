using Chess;
using ChessArena.Core.Bots.Strategies;

namespace ChessArena.Core.Bots.OpeningBook;

// Wraps an inner strategy with an opening book. The book gets first dibs;
// if it has a move for the current position the inner strategy isn't
// consulted — meaning we don't burn search budget on positions theory has
// already settled.
//
// Reconstructs the move history from the current board's ExecutedMoves,
// since IChessStrategy.PickMove receives just the live board.
public class BookStrategy : IChessStrategy
{
    private readonly IChessStrategy _inner;
    private readonly IOpeningBook _book;
    private static readonly Random _seedRng = new();

    public string Name { get; }

    public BookStrategy(IChessStrategy inner, IOpeningBook book, string? name = null)
    {
        _inner = inner;
        _book = book;
        Name = name ?? $"{inner.Name}+Book";
    }

    public Move PickMove(ChessBoard board, TimeSpan budget, CancellationToken ct, Action<string> emitInfo)
    {
        var rng = new Random(unchecked(_seedRng.Next() ^ Environment.TickCount));
        var history = board.ExecutedMoves
            .Select(m => UciConvert.ToUci(m))
            .ToList();

        var bookUci = _book.PickMove(board, history, rng);
        if (bookUci is not null && UciConvert.Resolve(board, bookUci) is { } legal)
        {
            emitInfo($"info string book {bookUci}");
            return legal;
        }

        return _inner.PickMove(board, budget, ct, emitInfo);
    }
}
