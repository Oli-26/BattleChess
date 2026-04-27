using Chess;

namespace ChessArena.Core.Bots.Strategies;

// Centipawn eval combining material + PSTs + (optionally) mobility, king
// safety, pawn structure. Always returns the score from White's perspective.
//
// `Mode` flags control which terms are summed so we can compare apples-to-
// apples in the matchup matrix:
//   - PstOnly  = material + PSTs                  (#9)
//   - Full     = material + PSTs + mobility +     (#13)
//                king safety + pawn structure
public static class EvalAdvanced
{
    [Flags]
    public enum Mode
    {
        Material = 1,
        Pst = 2,
        Mobility = 4,
        KingSafety = 8,
        PawnStructure = 16,

        PstOnly = Material | Pst,
        Full = Material | Pst | Mobility | KingSafety | PawnStructure,
    }

    // 0 = pure endgame, 256 = pure middlegame. Standard tapered-eval phasing
    // weighted by remaining non-pawn material. Knights/bishops 1, rooks 2,
    // queens 4 — sums to 24 at the start.
    public static int Phase(ChessBoard b)
    {
        int phase = 0;
        for (short f = 0; f < 8; f++)
        for (short r = 0; r < 8; r++)
        {
            var p = b[f, r];
            if (p is null) continue;
            phase += p.Type.AsChar switch
            {
                'n' or 'b' => 1,
                'r' => 2,
                'q' => 4,
                _ => 0,
            };
        }
        // Cap so promoted material doesn't drive phase above the start phase.
        if (phase > 24) phase = 24;
        return (phase * 256 + 12) / 24;
    }

    // Score in centipawns from White's perspective. Positive = White better.
    public static int Score(ChessBoard b, Mode mode)
    {
        // Mate is reported as a sentinel by callers; this just produces a
        // static eval of the position under the requested terms.
        var phase = Phase(b);

        int material = 0;
        int pstMg = 0;
        int pstEg = 0;
        int pawnStructure = 0;

        // Per-file pawn counts for doubled / isolated.
        Span<int> wPawnFile = stackalloc int[8];
        Span<int> bPawnFile = stackalloc int[8];

        Position? wKing = null, bKing = null;

        for (short f = 0; f < 8; f++)
        for (short r = 0; r < 8; r++)
        {
            var p = b[f, r];
            if (p is null) continue;

            var v = PieceValues.Of(p.Type);
            material += p.Color == PieceColor.White ? v : -v;

            if ((mode & Mode.Pst) != 0)
            {
                int mg, eg;
                switch (p.Type.AsChar)
                {
                    case 'p':
                        mg = PieceSquareTables.Lookup(PieceSquareTables.PawnMg, p.Color, f, r);
                        eg = PieceSquareTables.Lookup(PieceSquareTables.PawnEg, p.Color, f, r);
                        break;
                    case 'n':
                        mg = eg = PieceSquareTables.Lookup(PieceSquareTables.Knight, p.Color, f, r);
                        break;
                    case 'b':
                        mg = eg = PieceSquareTables.Lookup(PieceSquareTables.Bishop, p.Color, f, r);
                        break;
                    case 'r':
                        mg = eg = PieceSquareTables.Lookup(PieceSquareTables.Rook, p.Color, f, r);
                        break;
                    case 'q':
                        mg = eg = PieceSquareTables.Lookup(PieceSquareTables.Queen, p.Color, f, r);
                        break;
                    case 'k':
                        mg = PieceSquareTables.Lookup(PieceSquareTables.KingMg, p.Color, f, r);
                        eg = PieceSquareTables.Lookup(PieceSquareTables.KingEg, p.Color, f, r);
                        break;
                    default:
                        mg = eg = 0;
                        break;
                }
                if (p.Color == PieceColor.White) { pstMg += mg; pstEg += eg; }
                else { pstMg -= mg; pstEg -= eg; }
            }

            if (p.Type == PieceType.Pawn)
            {
                if (p.Color == PieceColor.White) wPawnFile[f]++;
                else bPawnFile[f]++;
            }
            else if (p.Type == PieceType.King)
            {
                if (p.Color == PieceColor.White) wKing = new Position(f, r);
                else bKing = new Position(f, r);
            }
        }

        if ((mode & Mode.PawnStructure) != 0)
        {
            // Doubled: each file with >1 pawn loses 15 cp per extra pawn.
            // Isolated: pawn with no friendly pawns on adjacent files = -10 cp.
            // Passed: no enemy pawns ahead on same/adjacent files = +20 cp + rank bonus.
            for (var f = 0; f < 8; f++)
            {
                if (wPawnFile[f] > 1) pawnStructure -= 15 * (wPawnFile[f] - 1);
                if (bPawnFile[f] > 1) pawnStructure += 15 * (bPawnFile[f] - 1);

                bool wIsolated = wPawnFile[f] > 0
                    && (f == 0 || wPawnFile[f - 1] == 0)
                    && (f == 7 || wPawnFile[f + 1] == 0);
                bool bIsolated = bPawnFile[f] > 0
                    && (f == 0 || bPawnFile[f - 1] == 0)
                    && (f == 7 || bPawnFile[f + 1] == 0);
                if (wIsolated) pawnStructure -= 10 * wPawnFile[f];
                if (bIsolated) pawnStructure += 10 * bPawnFile[f];
            }

            // Passed pawns — scan again for ranks (cheap O(64)).
            for (short f = 0; f < 8; f++)
            for (short r = 0; r < 8; r++)
            {
                var p = b[f, r];
                if (p is null || p.Type != PieceType.Pawn) continue;
                bool passed = true;
                if (p.Color == PieceColor.White)
                {
                    for (var rr = r + 1; rr < 7 && passed; rr++)
                    for (var df = -1; df <= 1; df++)
                    {
                        var ff = f + df;
                        if (ff < 0 || ff > 7) continue;
                        var q = b[(short)ff, (short)rr];
                        if (q is not null && q.Type == PieceType.Pawn && q.Color == PieceColor.Black)
                            passed = false;
                    }
                    if (passed) pawnStructure += 20 + 10 * Math.Max(0, r - 1);
                }
                else
                {
                    for (var rr = r - 1; rr > 0 && passed; rr--)
                    for (var df = -1; df <= 1; df++)
                    {
                        var ff = f + df;
                        if (ff < 0 || ff > 7) continue;
                        var q = b[(short)ff, (short)rr];
                        if (q is not null && q.Type == PieceType.Pawn && q.Color == PieceColor.White)
                            passed = false;
                    }
                    if (passed) pawnStructure -= 20 + 10 * Math.Max(0, 6 - r);
                }
            }
        }

        int kingSafety = 0;
        if ((mode & Mode.KingSafety) != 0)
        {
            // Pawn shield: count friendly pawns within 1 file and 1-2 ranks ahead
            // of the king. Each shield pawn = +10 cp (mg-only — irrelevant in eg).
            int wShield = wKing is null ? 0 : CountShield(b, wKing.Value, PieceColor.White);
            int bShield = bKing is null ? 0 : CountShield(b, bKing.Value, PieceColor.Black);
            kingSafety += (wShield - bShield) * 10;

            // Open file penalty: king on file with no friendly pawn = -25 cp.
            if (wKing is not null && wPawnFile[wKing.Value.X] == 0) kingSafety -= 25;
            if (bKing is not null && bPawnFile[bKing.Value.X] == 0) kingSafety += 25;
        }

        int mobility = 0;
        if ((mode & Mode.Mobility) != 0)
        {
            // Side-to-move's own legal-move count. We don't probe the opposite
            // side here (would require flipping turn / cloning) — keeping it
            // cheap. The minimax search itself averages out turn-asymmetry
            // across plies.
            int myMobility = b.Moves().Length;
            mobility = (b.Turn == PieceColor.White ? 1 : -1) * (myMobility / 2);
        }

        // Tapered: blend mg/eg PST by phase, then mix in king safety (mg-heavy).
        int pstScore = (pstMg * phase + pstEg * (256 - phase)) / 256;
        int kingScore = (kingSafety * phase) / 256;

        int total = 0;
        if ((mode & Mode.Material) != 0) total += material;
        if ((mode & Mode.Pst) != 0) total += pstScore;
        if ((mode & Mode.Mobility) != 0) total += mobility;
        if ((mode & Mode.KingSafety) != 0) total += kingScore;
        if ((mode & Mode.PawnStructure) != 0) total += pawnStructure;
        return total;
    }

    private static int CountShield(ChessBoard b, Position king, PieceColor color)
    {
        int count = 0;
        int forward = color == PieceColor.White ? 1 : -1;
        for (var df = -1; df <= 1; df++)
        for (var dr = 1; dr <= 2; dr++)
        {
            var f = king.X + df;
            var r = king.Y + forward * dr;
            if (f < 0 || f > 7 || r < 0 || r > 7) continue;
            var p = b[(short)f, (short)r];
            if (p is not null && p.Type == PieceType.Pawn && p.Color == color) count++;
        }
        return count;
    }
}
