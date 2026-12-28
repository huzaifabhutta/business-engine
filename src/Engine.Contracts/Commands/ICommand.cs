namespace Engine.Contracts.Commands;

/// <summary>A request to change something. Commands are data only; the engine carries them out.</summary>
/// <typeparam name="TResult">What the caller gets back.</typeparam>
public interface ICommand<TResult>;
