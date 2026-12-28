namespace Engine.Runtime.Storage;

/// <summary>Something that just happened.</summary>
/// <param name="Type">For example "sale.completed".</param>
/// <param name="Version">The version of the payload's format.</param>
/// <param name="BusinessDate">The business day it counts towards.</param>
/// <param name="PayloadJson">The details.</param>
public sealed record NewEvent(string Type, int Version, DateOnly BusinessDate, string PayloadJson);
