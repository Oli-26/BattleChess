using Chess;

namespace ChessArena.Core.Bots.OpeningBook;

// Reader for the standard Polyglot .bin opening book format.
//
// Polyglot stores 16-byte entries: u64 zobrist key, u16 move, u16 weight,
// u32 learn — sorted ascending by key so binary search finds matching
// positions.
//
// THIS IMPLEMENTATION IS NOT COMPLETE. The Polyglot Zobrist hash uses 781
// well-known 64-bit constants (12 piece types × 64 squares + 4 castling +
// 8 en-passant + 1 turn). Reproducing them here verbatim would inflate this
// file with constants Claude can't reliably recall to exact bit patterns;
// getting any single one wrong silently produces wrong hashes and the book
// returns nothing.
//
// Recommended path forward when you want this:
//   1. Drop a `polyglot_zobrist.bin` (the 781 u64 constant table from the
//      Polyglot project) into App_Data and load it at startup.
//   2. Implement Hash(ChessBoard) using those constants.
//   3. Wire this class into BookStrategy via DI in Program.cs.
//
// Until then, BotRunnerFactory wires InMemoryOpeningBook for "*-book" bots,
// which gives meaningful opening variety without the binary-file dependency.
public sealed class PolyglotBook : IOpeningBook, IDisposable
{
    private readonly List<Entry> _entries;

    private readonly record struct Entry(ulong Key, ushort Move, ushort Weight);

    public PolyglotBook(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"Polyglot book not found: {path}");

        _entries = new List<Entry>();
        using var fs = File.OpenRead(path);
        using var br = new BinaryReader(fs);
        Span<byte> buf = stackalloc byte[16];
        while (fs.Read(buf) == 16)
        {
            // Polyglot is big-endian.
            ulong key = ReadU64Be(buf.Slice(0, 8));
            ushort move = ReadU16Be(buf.Slice(8, 2));
            ushort weight = ReadU16Be(buf.Slice(10, 2));
            _entries.Add(new Entry(key, move, weight));
        }
    }

    public string? PickMove(ChessBoard board, IReadOnlyList<string> playedMoves, Random rng)
    {
        // Stub — Hash() needs the 781-constant Zobrist table to produce real
        // Polyglot keys. See file-level comment.
        _ = ComputeKey(board);
        return null;
    }

    private static ulong ComputeKey(ChessBoard board)
    {
        // Placeholder — return 0 so callers always miss until the Zobrist
        // table is in place.
        return 0UL;
    }

    private static ulong ReadU64Be(ReadOnlySpan<byte> b) =>
        ((ulong)b[0] << 56) | ((ulong)b[1] << 48) | ((ulong)b[2] << 40) | ((ulong)b[3] << 32) |
        ((ulong)b[4] << 24) | ((ulong)b[5] << 16) | ((ulong)b[6] << 8) | b[7];

    private static ushort ReadU16Be(ReadOnlySpan<byte> b) =>
        (ushort)((b[0] << 8) | b[1]);

    public void Dispose() { /* no unmanaged resources held */ }
}
