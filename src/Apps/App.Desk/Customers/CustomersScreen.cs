using App.Desk.Parts;

namespace App.Desk.Customers;

/// <summary>Finds the customer who is at the counter.</summary>
internal sealed class CustomersScreen : DeskScreen
{
    private readonly Desk _desk;
    private readonly ContactSearch _search;

    /// <param name="desk">The app.</param>
    public CustomersScreen(Desk desk)
    {
        _desk = desk;
        _search = new ContactSearch(desk, desk.Words["customers.find"], contact => desk.GoAsync(new CustomerScreen(desk, contact!.ContactId, () => desk.GoAsync(this))));
    }

    public override string Title => _desk.Words["customers"];

    public override IReadOnlyList<Part> Parts => [_search.Field, _search.Found];
}
