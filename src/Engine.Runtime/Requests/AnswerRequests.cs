using Engine.Contracts.Commands;

namespace Engine.Runtime.Requests;

/// <summary>
/// Brings the answers of a site to the cloud. One that comes too late, or again, changes nothing: the list of what waits then tells the site
/// what counts. Returns how many counted.
/// </summary>
/// <param name="Answers">The answers.</param>
public sealed record AnswerRequests(IReadOnlyList<RequestAnswer> Answers) : ICommand<int>;
