namespace GoMark;

/// <summary>
/// The marker image, matching reader/go_mark.py: 4 rows x 16 cells (white = 1, left = highest bit)
/// holding sync, frame counter, clock in ms and CRC-16, inside a white margin and black outline.
/// </summary>
public sealed class Marker
{
    private const int Cols = 16, Rows = 4;
    private const int Black = unchecked((int)0xFF000000), White = unchecked((int)0xFFFFFFFF);

    public int Cell { get; }
    public int Width => (Cols + 4) * Cell;
    public int Height => (Rows + 4) * Cell;

    /// <summary>32-bit BGRA pixels, top row first. Reused between calls, so drawing allocates nothing.</summary>
    public int[] Pixels { get; }

    public Marker(int cell)
    {
        Cell = cell;
        Pixels = new int[Width * Height];
    }

    /// <summary>CRC-16/CCITT-FALSE, the same as Python's binascii.crc_hqx(data, 0xFFFF).</summary>
    public static int Crc16(ReadOnlySpan<byte> data)
    {
        int crc = 0xFFFF;
        foreach (byte b in data)
        {
            crc ^= b << 8;
            for (int i = 0; i < 8; i++)
                crc = ((crc & 0x8000) != 0 ? (crc << 1) ^ 0x1021 : crc << 1) & 0xFFFF;
        }
        return crc;
    }

    public void Draw(int frame, int ms)
    {
        frame &= 0xFFFF;
        ms &= 0xFFFF;
        Span<byte> data = [(byte)(frame >> 8), (byte)frame, (byte)(ms >> 8), (byte)ms];
        Span<int> words = [0xAAAA, frame, ms, Crc16(data)];

        Fill(0, 0, Cols + 4, Rows + 4, Black);
        Fill(1, 1, Cols + 2, Rows + 2, White);
        for (int r = 0; r < Rows; r++)
            for (int c = 0; c < Cols; c++)
                if (((words[r] >> (Cols - 1 - c)) & 1) == 0)
                    Fill(c + 2, r + 2, 1, 1, Black);
    }

    /// <summary>Fill a rectangle given in cells.</summary>
    private void Fill(int x, int y, int w, int h, int colour)
    {
        for (int row = y * Cell; row < (y + h) * Cell; row++)
            Pixels.AsSpan(row * Width + x * Cell, w * Cell).Fill(colour);
    }

    /// <summary>Write the current image as a BMP (used to check it against the Python decoder).</summary>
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
