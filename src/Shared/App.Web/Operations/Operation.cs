using Engine.Contracts.Commands;

namespace App.Web.Operations;

/// <summary>A command or query that can be reached over the network.</summary>
/// <param name="Name">Its name in the address.</param>
/// <param name="IsCommand">Whether it changes something.</param>
/// <param name="InputType">The command or query itself.</param>
/// <param name="ResultType">What it returns.</param>
/// <param name="Proof">What a request must prove.</param>
/// <param name="RunAsync">Sends it to the engine.</param>
public sealed record Operation(
    string Name, bool IsCommand, Type InputType, Type ResultType, ProofNeeded Proof,
    Func<object, CommandContext, CancellationToken, Task<object>> RunAsync)
{
    /// <summary>How often somebody who is not signed in may ask for this in an hour, or null if only the limit for each minute counts.</summary>
    public int? MostInHour { get; init; }

    /// <summary>The address. A change that breaks older programs needs a new version in it.</summary>
    public string Path => $"/v1/{(IsCommand ? "commands" : "queries")}/{Name}";
}
