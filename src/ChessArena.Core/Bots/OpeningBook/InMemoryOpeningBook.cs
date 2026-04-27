using Chess;

namespace ChessArena.Core.Bots.OpeningBook;

// Hand-curated dictionary of common openings, keyed by the UCI move history
// from the starting position. Picks a uniformly-random book reply for each
// known prefix, dropping out once the position leaves book.
//
// Goal isn't comprehensive theory — just enough variety that two minimax
// bots playing each other don't always start with the same line. Every
// entry is a standard move played at every level of human chess.
public class InMemoryOpeningBook : IOpeningBook
{
    private readonly Dictionary<string, string[]> _book;

    public InMemoryOpeningBook()
    {
        _book = new Dictionary<string, string[]>
        {
            // Move 1: pick from major first-move replies
            [""] = new[] { "e2e4", "d2d4", "c2c4", "g1f3", "b1c3" },

            // 1.e4 — black's classical answers
            ["e2e4"] = new[] { "e7e5", "c7c5", "e7e6", "c7c6", "d7d5", "g8f6" },
            // 1.e4 e5 — open game
            ["e2e4 e7e5"] = new[] { "g1f3", "b1c3", "f1c4" },
            ["e2e4 e7e5 g1f3"] = new[] { "b8c6", "g8f6", "d7d6" },
            ["e2e4 e7e5 g1f3 b8c6"] = new[] { "f1b5", "f1c4", "b1c3" },
            // 1.e4 c5 — sicilian
            ["e2e4 c7c5"] = new[] { "g1f3", "b1c3", "c2c3" },
            ["e2e4 c7c5 g1f3"] = new[] { "d7d6", "b8c6", "e7e6", "g7g6" },
            // 1.e4 e6 — french
            ["e2e4 e7e6"] = new[] { "d2d4", "b1c3" },
            ["e2e4 e7e6 d2d4"] = new[] { "d7d5" },
            // 1.e4 c6 — caro-kann
            ["e2e4 c7c6"] = new[] { "d2d4", "b1c3" },
            ["e2e4 c7c6 d2d4"] = new[] { "d7d5" },

            // 1.d4 — closed games
            ["d2d4"] = new[] { "d7d5", "g8f6", "e7e6", "f7f5" },
            // 1.d4 d5 — queen's pawn
            ["d2d4 d7d5"] = new[] { "c2c4", "g1f3", "b1c3" },
            ["d2d4 d7d5 c2c4"] = new[] { "e7e6", "c7c6", "d5c4" },
            // 1.d4 Nf6 — indian defenses
            ["d2d4 g8f6"] = new[] { "c2c4", "g1f3" },
            ["d2d4 g8f6 c2c4"] = new[] { "g7g6", "e7e6", "c7c5" },

            // 1.c4 — english
            ["c2c4"] = new[] { "e7e5", "g8f6", "c7c5", "e7e6" },

            // 1.Nf3 — reti
            ["g1f3"] = new[] { "g8f6", "d7d5", "c7c5" },

            // 1.Nc3 — van geet
            ["b1c3"] = new[] { "d7d5", "g8f6", "e7e5" },
        };
    }

    public string? PickMove(ChessBoard board, IReadOnlyList<string> playedMoves, Random rng)
    {
        var key = string.Join(' ', playedMoves);
        if (!_book.TryGetValue(key, out var options) || options.Length == 0) return null;

        // Validate against legal moves on the current board (defends against
        // a doctored move list). First legal hit wins; fall through to next
        // option if the chosen one isn't legal.
        var shuffled = options.OrderBy(_ => rng.Next()).ToArray();
        foreach (var uci in shuffled)
        {
            if (UciConvert.Resolve(board, uci) is not null) return uci;
        }
        return null;
    }
}
