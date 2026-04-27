using Chess;

namespace ChessArena.Core.Bots.OpeningBook;

// Pluggable source of opening moves. Wrapped around an inner strategy by
// BookStrategy: while the book has a hit, the strategy is bypassed.
//
// Returning a UCI string keeps the contract simple — the wrapper resolves
// it against the live board before playing.
public interface IOpeningBook
{
    // Returns a book move (UCI longalg) for `board`, or null if out of book.
    // `playedMoves` is the full UCI history from the starting position so
    // history-keyed books (the simple in-memory one) can match exactly.
    string? PickMove(ChessBoard board, IReadOnlyList<string> playedMoves, Random rng);
}
