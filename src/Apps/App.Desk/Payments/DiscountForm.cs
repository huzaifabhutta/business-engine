using App.Desk.Dialogs;
using App.Desk.Parts;
using App.Desk.Words;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;

namespace App.Desk.Payments;

/// <summary>
/// A discount in percent or rupees. The engine knows how much someone may give alone. Above that, a manager approves it with their PIN
/// before the guest hears the total.
/// </summary>
internal sealed class DiscountForm
{
    private readonly Desk _desk;
    private readonly IReadOnlyList<StaffInfo> _staff;
    private readonly StaffInfo _person;
    private readonly PriceSale _sale;
    private readonly string? _place;
    private readonly decimal _subtotal;
    private readonly decimal _paid;
    private readonly Func<DiscountChoice, Task> _use;
    private readonly ListPart _kinds;
    private readonly TextPart _value;
    private readonly DeskForm _form;

    /// <param name="desk">The app.</param>
    /// <param name="staff">Who works here.</param>
    /// <param name="person">Who gives the discount.</param>
    /// <param name="sale">What is sold, and its order.</param>
    /// <param name="place">Where the customer is, as the staff call it.</param>
    /// <param name="paid">What was paid before. The bill cannot be less.</param>
    /// <param name="use">Gets the discount that counts from now on.</param>
    public DiscountForm(Desk desk, IReadOnlyList<StaffInfo> staff, StaffInfo person, PriceSale sale, string? place, decimal paid, Func<DiscountChoice, Task> use)
    {
        (_desk, _staff, _person, _sale, _place, _paid, _use) = (desk, staff, person, sale, place, paid, use);
        _subtotal = LineTotals.TotalOf(sale.Lines);
        _value = new TextPart(desk.Words["discount.value"]) { IsLeftToRight = true, Longest = 12 };
        _kinds = new ListPart(desk.Words["discount"]) { Shape = ListShape.Tabs };
        _kinds.Fill([new Row(desk.Words["discount.percent"]) { Subject = true }, new Row(desk.Words["discount.amount"]) { Subject = false }]);
        _form = new DeskForm(desk.Words["discount"], _value, _kinds);
        _form.Do = [new(desk.Words["discount.apply"], DeskKey.Enter, ApplyAsync, () => _value.Trimmed.Length > 0) { IsMain = true }];
        _value.Typed = _form.Update;
    }

    public void Open() => _desk.Open(_form);

    private async Task ApplyAsync()
    {
        var choice = Amounts.Read(_value.Text) is { } value ? new DiscountChoice((bool)_kinds.Chosen!.Subject!, value) : null;
        var price = choice?.AmountOf(_subtotal) is { } amount
            ? await _desk.Client.AskAsync(_sale with { BillDiscount = amount }, _desk.Session).ConfigureAwait(true)
            : null;
        if (price is null || price.Cash.Total < _paid || price.Digital.Total < _paid)
        {
            _form.Activate(_value);
            _desk.Say(_desk.Words["discount.invalid"], isBad: true);
            return;
        }

        _desk.Close(_form);
        if (price.ApprovalNeeded is not { } needed)
        {
            await _use(choice!).ConfigureAwait(true);
            return;
        }

        var site = await _desk.Client.ReadSiteAsync(_desk.Words.Language, _desk.Session).ConfigureAwait(true);
        var afar = site.CanAskOwners ? new OwnerRequest(_sale.SubjectId!.Value, needed, _place, () => _use(choice!)) : null;
        new ApprovalForm(_desk, _staff, _person) { IsDanger = false, Afar = afar }.Ask("discount.approval", EnginePermissions.LargeDiscount, async (helper, reason) =>
        {
            await _desk.Client.SendAsync(new ApproveDiscount(_sale.SubjectId!.Value, needed, reason), _desk.Session, helper).ConfigureAwait(true);
            await _use(choice!).ConfigureAwait(true);
        });
    }
}
