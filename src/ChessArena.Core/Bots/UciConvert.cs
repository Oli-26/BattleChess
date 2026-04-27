using Chess;

namespace ChessArena.Core.Bots;

// Shared UCI <-> library Move translation.
// UCI promotion suffix is lowercase piece letter (e.g. "e7e8q").
public static class UciConvert
{
    public static string ToUci(Move m)
    {
        var uci = $"{m.OriginalPosition}{m.NewPosition}";
        if (m.Parameter is MovePromotion mp)
        {
            uci += mp.PromotionType switch
            {
                PromotionType.ToQueen => "q",
                PromotionType.ToRook => "r",
                PromotionType.ToBishop => "b",
                PromotionType.ToKnight => "n",
                _ => ""
            };
        }
        return uci;
    }

    // Match a UCI-formatted move against the legal move list on `board`.
    // Returns null if no legal move matches (caller treats this as illegal/abort).
    public static Move? Resolve(ChessBoard board, string uci)
    {
        if (uci.Length < 4) return null;
        var origin = uci.Substring(0, 2);
        var dest = uci.Substring(2, 2);
        var promo = uci.Length >= 5 ? char.ToLowerInvariant(uci[4]) : '\0';

        foreach (var m in board.Moves())
        {
            if (m.OriginalPosition.ToString() != origin) continue;
            if (m.NewPosition.ToString() != dest) continue;
            if (promo == '\0')
            {
                if (m.Parameter is not MovePromotion) return m;
                // Skip promotion variants when no suffix given.
                continue;
            }
            if (m.Parameter is MovePromotion mp)
            {
                var expected = mp.PromotionType switch
                {
                    PromotionType.ToQueen => 'q',
                    PromotionType.ToRook => 'r',
                    PromotionType.ToBishop => 'b',
                    PromotionType.ToKnight => 'n',
                    _ => '\0'
                };
                if (expected == promo) return m;
            }
        }
        return null;
    }
}
