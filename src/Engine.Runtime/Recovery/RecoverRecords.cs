using Engine.Contracts.Commands;

namespace Engine.Runtime.Recovery;

/// <summary>
/// Adds what the replaced computer had not sent. It can be repeated: what is already here stays as it is. Only the program itself sends it, never a screen.
/// </summary>
/// <param name="Records">The records.</param>
public sealed record RecoverRecords(UnsentRecords Records) : ICommand<RecoveredRecords>;

/// <summary>What was added.</summary>
/// <param name="Documents">How many sales and returns.</param>
/// <param name="MovedDocuments">How many of them now belong to the open day, because their own day was already closed.</param>
/// <param name="TwiceNumbered">The invoices that both computers sent to the tax authority, so that it has them twice.</param>
/// <param name="LostClosings">How many closings of a day do not count, because the new computer already worked on that day or closed it.</param>
/// <param name="KeptOrders">How many open orders stayed as the new computer has them, because someone changed them there.</param>
public sealed record RecoveredRecords(int Documents, int MovedDocuments, IReadOnlyList<string> TwiceNumbered, int LostClosings, int KeptOrders);
