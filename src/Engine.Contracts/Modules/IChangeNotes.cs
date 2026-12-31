namespace Engine.Contracts.Modules;

/// <summary>Takes down what a command of a module changed, so that the activity log can show it. Without it, the log has the command itself.</summary>
public interface IChangeNotes
{
    /// <summary>Says what was there before and what is there now. Whoever calls it again replaces it.</summary>
    /// <param name="before">Null when it is new.</param>
    /// <param name="now">Null when it is gone.</param>
    void Note(object? before, object? now);
}
