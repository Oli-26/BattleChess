using Chess;

namespace ChessArena.Core.Bots;

// Picks a move for the side to move on the given board.
//
// Contract:
//   - `budget` is the wall-clock time the arbiter allocated for this move
//     (`go movetime N`). Strategies may use it however they like.
//   - `ct` will fire when the budget has elapsed. Strategies that search
//     should poll it and bail out gracefully, returning their best move so far.
//   - `emitInfo(line)` writes a UCI-style info line to the bot's output channel.
//     The arbiter parses these for compute metrics. Format examples:
//       emitInfo("info depth 4 nodes 12345 time 310");
//       emitInfo("info string whatever diagnostic");
//     Strategies that don't need this can pass nothing — the default delegate
//     in InProcessUciBotRunner is a no-op.
//   - The board is a fresh snapshot — strategies may mutate freely.
public interface IChessStrategy
{
    string Name { get; }
    Move PickMove(ChessBoard board, TimeSpan budget, CancellationToken ct, Action<string> emitInfo);
}
