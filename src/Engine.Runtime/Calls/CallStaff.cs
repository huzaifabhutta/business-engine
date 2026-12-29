using Engine.Contracts.Calls;
using Engine.Contracts.Commands;

namespace Engine.Runtime.Calls;

/// <summary>
/// Calls the staff of a site. Only the program in the cloud sends it, for a customer. If the same place already waits for the same thing, that call
/// is the answer, so nobody can fill the screens by tapping again.
/// </summary>
/// <param name="CallId">The ID of a new call.</param>
/// <param name="Topic">What for.</param>
/// <param name="Place">Where the customer is, as the staff call it. The program knows it, and not the phone.</param>
/// <param name="Attributes">Named values that only the modules understand.</param>
public sealed record CallStaff(Guid CallId, string Topic, string Place, IReadOnlyDictionary<string, string>? Attributes) : ICommand<CustomerCall>;
