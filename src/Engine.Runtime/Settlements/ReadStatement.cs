using Engine.Contracts.Queries;
using Engine.Contracts.Sales;
using Engine.Core.Settlements;

namespace Engine.Runtime.Settlements;

/// <summary>Shows what an import would do, without doing it.</summary>
/// <param name="Method">Card, Raast or wallet.</param>
/// <param name="Text">The whole file.</param>
/// <param name="Layout">Where to find what. Without it, the engine guesses.</param>
public sealed record ReadStatement(PaymentMethod Method, string Text, StatementLayout? Layout) : IQuery<StatementPreview>;
