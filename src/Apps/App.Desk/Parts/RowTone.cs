namespace App.Desk.Parts;

/// <summary>What somebody should see at a row from far away.</summary>
public enum RowTone
{
    /// <summary>Nothing. It is free.</summary>
    None,

    /// <summary>In use, and all is well.</summary>
    Busy,

    /// <summary>Something waits there to be brought.</summary>
    Ready,

    /// <summary>It takes too long.</summary>
    Late,

    /// <summary>Somebody waits there to pay.</summary>
    Due,

    /// <summary>In use, and nothing is left to pay.</summary>
    Paid,
}
