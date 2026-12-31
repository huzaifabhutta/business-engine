namespace App.Desk.Dialogs;

/// <summary>What an owner somewhere else can be asked instead of somebody here.</summary>
/// <param name="SubjectId">The order, or the sale if there is no order.</param>
/// <param name="Amount">The most that the customer need not pay.</param>
/// <param name="Place">Where the customer is, as the staff call it.</param>
/// <param name="WhenApproved">Goes on after an owner allowed it.</param>
internal sealed record OwnerRequest(Guid SubjectId, decimal Amount, string? Place, Func<Task> WhenApproved);
