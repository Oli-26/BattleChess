using Chess;

namespace ChessArena.Core.Bots.Endgame;

// Probe an endgame tablebase for a position with ≤ N pieces.
//
// `Probe` returns null when the position isn't covered (too many pieces, no
// table available), or a TablebaseResult with WDL (Win/Draw/Loss for the
// side to move) and DTZ (distance to zeroing — 50-move rule consideration).
//
// Implementations:
//   - NoOpEndgameTablebase — always returns null. Default.
//   - SyzygyEndgameTablebase (not built) — wraps Fathom or a managed Syzygy
//     port. Requires native lib + .rtbw/.rtbz tablebase files on disk.
public interface IEndgameTablebase
{
    int MaxPieces { get; }
    TablebaseResult? Probe(ChessBoard board);
}

public enum TablebaseWdl
{
    Loss = -2,         // Loss for side to move
    BlessedLoss = -1,  // Loss but drawn by 50-move rule
    Draw = 0,
    CursedWin = 1,     // Win but drawn by 50-move rule
    Win = 2,
}

public readonly record struct TablebaseResult(TablebaseWdl Wdl, int Dtz)
{
    // Centipawn-equivalent for static eval. Mate scores cap at ±32000 so
    // search can still distinguish mate-in-N preferences.
    public int ToCentipawns() => Wdl switch
    {
        TablebaseWdl.Win => 30000 - Dtz,
        TablebaseWdl.CursedWin => 100,
        TablebaseWdl.Draw => 0,
        TablebaseWdl.BlessedLoss => -100,
        TablebaseWdl.Loss => -30000 + Dtz,
        _ => 0,
    };
}
