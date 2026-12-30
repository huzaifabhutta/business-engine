namespace App.Site;

/// <summary>A database that is prepared beside the one in use.</summary>
internal sealed class CandidateFile : OpenedFile
{
    private bool _isKept;

    /// <param name="file">Where it is.</param>
    /// <param name="isKept">Whether an unfinished one stays for the next try.</param>
    public CandidateFile(string file, bool isKept)
        : base(file)
    {
        _isKept = isKept;
        if (!isKept) Remove();
    }

    public override void Dispose()
    {
        base.Dispose();
        if (!_isKept) Remove();
    }

    /// <summary>It is complete, so it stays when this ends.</summary>
    public void Keep() => _isKept = true;

    public void Remove()
    {
        Close();
        foreach (var end in new[] { string.Empty, "-journal", "-wal", "-shm" }) System.IO.File.Delete(File + end);
    }
}
