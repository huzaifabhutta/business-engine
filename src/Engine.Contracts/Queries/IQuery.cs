namespace Engine.Contracts.Queries;

/// <summary>A question that changes nothing.</summary>
/// <typeparam name="TResult">The answer.</typeparam>
#pragma warning disable CA1040 // The type of the answer is what this interface is for.
public interface IQuery<TResult>;
#pragma warning restore CA1040
