using Chess;

namespace ChessArena.Core.Bots.Strategies;

internal static class PieceValues
{
    public static int Of(PieceType? t) => t?.AsChar switch
    {
        'p' => 100,
        'n' => 320,
        'b' => 330,
        'r' => 500,
        'q' => 900,
        'k' => 20000,
        _ => 0,
    };

    public static int Material(ChessBoard b)
    {
        var score = 0;
        for (short f = 0; f < 8; f++)
        for (short r = 0; r < 8; r++)
        {
            var p = b[f, r];
            if (p is null) continue;
            var v = Of(p.Type);
            score += p.Color == PieceColor.White ? v : -v;
        }
        return score;
    }
}
