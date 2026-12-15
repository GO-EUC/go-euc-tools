namespace GoTint;

/// <summary>
/// The colour test pattern, drawn in sRGB (8-bit, full range), the same size as the marker:
/// 20 x 8 cells (320 x 128 pixels at the default cell of 16). A one-cell mid-grey border
/// surrounds 12 x 3 patches, each 1.5 x 2 cells (24 x 32 pixels at the default).
///   patches 1-24   X-Rite ColorChecker Classic 24 (the usual reference chart), as commonly
///                  published sRGB values, in reading order over the first two rows
///   patches 25-30  full-strength primaries and secondaries: red, green, blue, cyan, magenta, yellow
///   patches 31-36  grey steps 0, 16, 64, 128, 235, 255 (shows limited/full range mistakes and clipping)
/// The reader (reader/go_tint.py) holds the same table and checks the two stay identical.
/// </summary>
public sealed class Pattern
{
    public const int Cols = 12, Rows = 3, CellsWide = 20, CellsHigh = 8;
    private const int Border = unchecked((int)0xFF808080);

    public static readonly (byte R, byte G, byte B)[] Reference =
    [
        (115, 82, 68), (194, 150, 130), (98, 122, 157), (87, 108, 67), (133, 128, 177), (103, 189, 170),
        (214, 126, 44), (80, 91, 166), (193, 90, 99), (94, 60, 108), (157, 188, 64), (224, 163, 46),
        (56, 61, 150), (70, 148, 73), (175, 54, 60), (231, 199, 31), (187, 86, 149), (8, 133, 161),
        (243, 243, 242), (200, 200, 200), (160, 160, 160), (122, 122, 121), (85, 85, 85), (52, 52, 52),
        (255, 0, 0), (0, 255, 0), (0, 0, 255), (0, 255, 255), (255, 0, 255), (255, 255, 0),
        (0, 0, 0), (16, 16, 16), (64, 64, 64), (128, 128, 128), (235, 235, 235), (255, 255, 255),
    ];

    public int Cell { get; }
    public int Width => CellsWide * Cell;
    public int Height => CellsHigh * Cell;
    public int PatchWidth => Cell * 3 / 2;
    public int PatchHeight => Cell * 2;

    /// <summary>32-bit BGRA pixels, top row first.</summary>
    public int[] Pixels { get; }

    public Pattern(int cell)
    {
        Cell = cell;
        Pixels = new int[Width * Height];
    }

    /// <summary>Draw the pattern; flipped puts the 36 patches in reverse order (a different picture).</summary>
    public void Draw(bool flipped)
    {
        Array.Fill(Pixels, Border);
        for (int i = 0; i < Reference.Length; i++)
        {
            var (red, green, blue) = Reference[flipped ? Reference.Length - 1 - i : i];
            int colour = unchecked((int)0xFF000000) | (red << 16) | (green << 8) | blue;
            int x = Cell + (i % Cols) * PatchWidth, y = Cell + (i / Cols) * PatchHeight;
            for (int row = 0; row < PatchHeight; row++)
                Pixels.AsSpan((y + row) * Width + x, PatchWidth).Fill(colour);
        }
    }

    public void SaveBmp(string path)
    {
        using var w = new BinaryWriter(File.Create(path));
        int bytes = Pixels.Length * 4;
        w.Write((ushort)0x4D42); w.Write(54 + bytes); w.Write(0); w.Write(54);
        w.Write(40); w.Write(Width); w.Write(-Height); w.Write((ushort)1); w.Write((ushort)32);
        w.Write(0); w.Write(bytes); w.Write(0); w.Write(0); w.Write(0); w.Write(0);
        foreach (int p in Pixels) w.Write(p);
    }
}
