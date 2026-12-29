using App.Printing.Printers;

namespace App.Printing.Tests.Printers;

/// <summary>A computer that knows one printer by its name, and keeps a queue for it as Windows does.</summary>
internal sealed class SimulatedSpooler(string name) : ISpooler
{
    private readonly Lock _guard = new();
    private readonly Dictionary<int, ReadOnlyMemory<byte>> _queue = [];
    private int _entries;

    public PrintedPaper Paper { get; } = new();

    /// <summary>What the computer knows before anything is sent.</summary>
    public PrinterProblem? Problem { get; set; }

    /// <summary>What it only learns while it sends.</summary>
    public PrinterProblem? LateProblem { get; set; }

    /// <summary>How many bytes the printer takes before it stops.</summary>
    public int StopsAfter { get; set; } = int.MaxValue;

    /// <summary>How often the computer still says that it is printing.</summary>
    public int Looks { get; set; } = 2;

    public bool RefusesAll { get; set; }

    /// <summary>What still waits in the queue.</summary>
    public int Waiting
    {
        get
        {
            lock (_guard) return _queue.Count;
        }
    }

    public IReadOnlyList<string> List() => [name, "Microsoft Print to PDF"];

    public PrinterProblem? FindProblem(string printer) => printer == name ? Problem : PrinterProblem.Off;

    public int Add(string printer, ReadOnlyMemory<byte> bytes)
    {
        Assert.Equal(name, printer);
        if (RefusesAll) throw new IOException("The queue is full.");
        lock (_guard)
        {
            _queue.Add(++_entries, bytes);
            Paper.Feed(bytes.Span[..Math.Min(StopsAfter, bytes.Length)]);
            return _entries;
        }
    }

    public SpoolerProgress Look(string printer, int entry)
    {
        lock (_guard)
        {
            if (!_queue.TryGetValue(entry, out var bytes)) return new SpoolerProgress(true, null);
            if (bytes.Length > StopsAfter) return new SpoolerProgress(false, LateProblem);
            if (--Looks >= 0) return new SpoolerProgress(false, null);
            _queue.Remove(entry);
            return new SpoolerProgress(true, null);
        }
    }

    public bool TakeBack(string printer, int entry)
    {
        lock (_guard)
        {
            _queue.Remove(entry);
            return StopsAfter == 0;
        }
    }
}
