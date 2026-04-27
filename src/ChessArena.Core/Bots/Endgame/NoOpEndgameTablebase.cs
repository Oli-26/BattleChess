using Chess;

namespace ChessArena.Core.Bots.Endgame;

// Default — never returns a tablebase result. Wired by DI so search code can
// always call Probe() without null-checking the tablebase reference itself.
//
// Real Syzygy probing requires a native library (Fathom is the typical
// choice) plus the .rtbw/.rtbz files on disk for each 3-4-5 piece set. Swap
// this implementation for a SyzygyEndgameTablebase once both are available.
public class NoOpEndgameTablebase : IEndgameTablebase
{
    public int MaxPieces => 0;
    public TablebaseResult? Probe(ChessBoard board) => null;
}
