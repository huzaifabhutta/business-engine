namespace Engine.Contracts.Approvals;

/// <summary>What became of a question to the owners.</summary>
public enum OwnerQuestionState
{
    /// <summary>No owner has answered yet.</summary>
    Waiting,

    /// <summary>An owner allowed it.</summary>
    Approved,

    /// <summary>An owner did not allow it.</summary>
    Declined,

    /// <summary>It is over without an answer: too late, not needed any more, or about something that changed.</summary>
    Ended,

    /// <summary>No owner of the site can sign in over the internet yet.</summary>
    NobodyThere,
}
