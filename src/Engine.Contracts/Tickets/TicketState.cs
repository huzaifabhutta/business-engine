namespace Engine.Contracts.Tickets;

/// <summary>How far a ticket is.</summary>
public enum TicketState
{
    /// <summary>It was never sent to a printer.</summary>
    Waiting,

    /// <summary>It was sent, but nobody knows whether it came out. It is printed again with the mark Reprint.</summary>
    MayHavePrinted,

    /// <summary>It was printed.</summary>
    Printed,
}
