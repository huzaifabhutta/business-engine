using Engine.Contracts.Modules;

namespace Engine.Contracts.Events;

/// <summary>Runs inside the transaction that recorded the event. Throwing cancels the whole change.</summary>
public interface IEventReaction
{
    /// <summary>Reacts to one event.</summary>
    /// <param name="engineEvent">What was recorded.</param>
    /// <param name="context">Who, where, when, and the module's own tables.</param>
    /// <param name="cancel">Set when the time limit for modules has passed.</param>
    /// <returns>A task that ends when the reaction is complete.</returns>
    Task ReactAsync(EventEnvelope engineEvent, ModuleContext context, CancellationToken cancel);
}
