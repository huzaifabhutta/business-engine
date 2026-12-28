namespace Engine.Runtime.Commands;

/// <summary>Carries out one type of command. Derive from <see cref="CommandHandler{TCommand, TResult}"/>.</summary>
public interface ICommandHandler
{
    /// <summary>The type it carries out.</summary>
    Type CommandType { get; }
}
