namespace App.Printing.Tests.Printers;

/// <summary>Understands the language of receipt printers, written from its description and not from our code. Unknown words fail.</summary>
internal sealed class PrintedPaper
{
    private readonly List<byte> _dots = [];
    private readonly List<byte> _unread = [];
    private int _bytesInRow;

    /// <summary>Everything between two cuts.</summary>
    public List<DotImage> Pieces { get; } = [];

    public int DrawerPulses { get; private set; }

    public int LargestPart { get; private set; }

    /// <summary>Whether something is on the paper that was not cut off yet.</summary>
    public bool HasLooseEnd => _dots.Count > 0;

    /// <summary>What has not arrived completely.</summary>
    public int Unread => _unread.Count;

    public void Feed(ReadOnlySpan<byte> bytes)
    {
        _unread.AddRange(bytes);
        while (_unread.Count > 0 && Understand(_unread) is > 0 and var length) _unread.RemoveRange(0, length);
    }

    /// <summary>Returns how long the first word is, or 0 if it is not complete yet.</summary>
    private int Understand(List<byte> bytes)
    {
        if (bytes.Count < 2) return 0;
        switch (bytes[0], bytes[1])
        {
            case (0x1B, 0x40):
                return 2;
            case (0x10, 0x04) or (0x1D, 0x72):
                // Questions leave nothing on the paper.
                return bytes.Count < 3 ? 0 : 3;
            case (0x1B, 0x70):
                if (bytes.Count < 5) return 0;
                DrawerPulses++;
                return 5;
            case (0x1D, 0x56):
                if (bytes.Count < 4) return 0;
                if (_dots.Count > 0) Pieces.Add(new DotImage(_bytesInRow * 8, [.. _dots]));
                _dots.Clear();
                return 4;
            case (0x1D, 0x76):
                if (bytes.Count < 8) return 0;
                var (width, rows) = (bytes[4] + (256 * bytes[5]), bytes[6] + (256 * bytes[7]));
                Assert.Equal((0x30, 0), (bytes[2], bytes[3]));
                if (bytes.Count < 8 + (width * rows)) return 0;
                _bytesInRow = width;
                _dots.AddRange(bytes.GetRange(8, width * rows));
                LargestPart = Math.Max(LargestPart, width * rows);
                return 8 + (width * rows);
            default:
                throw new InvalidOperationException($"No printer understands {bytes[0]:X2} {bytes[1]:X2}.");
        }
    }
}
