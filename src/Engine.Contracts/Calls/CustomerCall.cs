namespace Engine.Contracts.Calls;

/// <summary>A customer wants somebody of the staff to come. Nobody has to answer it on a screen. Going there is the answer.</summary>
/// <param name="CallId">Its ID.</param>
/// <param name="Topic">What for, as a fixed word that the module of the business chose.</param>
/// <param name="Place">Where they are, as the staff call it.</param>
/// <param name="Attributes">Named values that only the modules understand, such as where the place is.</param>
/// <param name="CalledAt">When they called.</param>
/// <param name="EndsAt">After this moment, it leaves the screens by itself.</param>
public sealed record CustomerCall(
    Guid CallId, string Topic, string Place, IReadOnlyDictionary<string, string>? Attributes, DateTimeOffset CalledAt, DateTimeOffset EndsAt);
