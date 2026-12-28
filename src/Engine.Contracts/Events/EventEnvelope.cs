namespace Engine.Contracts.Events;

/// <summary>A saved fact, as it is stored and sent to the cloud.</summary>
/// <param name="EventId">Used to recognise a repeat.</param>
/// <param name="BusinessId">The business it belongs to.</param>
/// <param name="SiteId">The site where it happened.</param>
/// <param name="NodeId">The computer that recorded it.</param>
/// <param name="Sequence">Counts up without gaps for each site on each node.</param>
/// <param name="Type">What happened, for example "sale.completed".</param>
/// <param name="Version">The version of the payload's format.</param>
/// <param name="OccurredAt">When it happened.</param>
/// <param name="BusinessDate">The business day it counts towards.</param>
/// <param name="PayloadJson">The details.</param>
public sealed record EventEnvelope(
    Guid EventId, Guid BusinessId, Guid SiteId, Guid NodeId, long Sequence,
    string Type, int Version, DateTimeOffset OccurredAt, DateOnly BusinessDate, string PayloadJson);
