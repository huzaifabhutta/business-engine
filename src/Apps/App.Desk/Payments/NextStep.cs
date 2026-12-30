namespace App.Desk.Payments;

/// <summary>Where to go after a receipt.</summary>
/// <param name="Title">What it is called.</param>
/// <param name="GoAsync">Goes there.</param>
internal sealed record NextStep(string Title, Func<Task> GoAsync);
