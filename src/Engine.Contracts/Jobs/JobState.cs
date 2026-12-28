namespace Engine.Contracts.Jobs;

/// <summary>How far a job is.</summary>
public enum JobState
{
    /// <summary>It was never sent to a printer.</summary>
    Waiting,

    /// <summary>It was sent, but nobody knows whether it came out. It is printed again with the mark Reprint.</summary>
    MayHavePrinted,

    /// <summary>It was printed.</summary>
    Printed,
}
