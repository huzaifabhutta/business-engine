using Engine.Contracts.Commands;

namespace Engine.Runtime.Licences;

/// <summary>The online service renewed the licence of this computer. Only the program itself sends it. Returns false if it already had this one or a newer one.</summary>
/// <param name="Text">The signed licence.</param>
public sealed record ReceiveLicence(string Text) : ICommand<bool>;
