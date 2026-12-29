using App.Desk.Parts;
using App.Desk.Words;
using Engine.Contracts.Customers;
using Engine.Contracts.Orders;
using Modules.Restaurant.Orders;

namespace App.Desk.Restaurant;

/// <summary>Who is on the phone, and how the food gets to them.</summary>
internal sealed class PhoneOrderForm
{
    private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(200);
    private readonly RestaurantWork _work;
    private readonly DeskWords _words;
    private readonly DeskForm _form;
    private readonly TextPart _find;
    private readonly ListPart _found;
    private readonly TextPart _name;
    private readonly TextPart _phone;
    private readonly ListPart _method;
    private readonly TextPart _address;
    private ContactInfo? _known;

    public PhoneOrderForm(RestaurantWork work)
    {
        (_work, _words) = (work, work.Desk.Words);
        _found = new ListPart(_words["find-customer"], row => ChooseAsync(row.Subject as ContactInfo));
        _find = new TextPart(_words["find-customer"]) { Longest = 60, List = _found, Typed = Find };
        _name = new TextPart(_words["name"]) { Longest = 60 };
        _phone = new TextPart(_words["phone-number"]) { Longest = 20, IsLeftToRight = true };
        _method = new ListPart(_words["pickup"]) { Shape = ListShape.Tabs, Moved = ShowAddress };
        _method.Fill([new Row(_words["pickup"]) { Subject = FulfilmentMethod.Pickup }, new Row(_words["delivery"]) { Subject = FulfilmentMethod.Delivery }]);
        _address = new TextPart(_words["address"]);
        _form = new DeskForm(_words["new-phone"], _find, _found, _name, _phone, _method, _address)
        {
            Do = [new(_words["continue"], DeskKey.Enter, GoOnAsync, CanGoOn) { IsMain = true }],
        };
        foreach (var field in new[] { _name, _phone, _address })
        {
            field.Show(false);
            field.Typed = _form.Update;
        }
    }

    private bool IsDelivery => _method.Chosen?.Subject is FulfilmentMethod.Delivery;

    public void Open() => _work.Desk.Open(_form);

    private bool CanGoOn() => _name.IsShown ? _name.Trimmed.Length > 0 && (!IsDelivery || _address.Trimmed.Length > 0) : _find.Trimmed.Length > 0;

    private void Find()
    {
        _form.Update();
        _work.Desk.Run(new DeskStep(new object(), FindAsync));
    }

    private async Task FindAsync()
    {
        // People type a whole number at once, and only the last of it matters.
        var text = _find.Text;
        await Task.Delay(Pause, _work.Desk.Session).ConfigureAwait(true);
        if (text != _find.Text) return;
        var contacts = text.Trim().Length > 0 ? await _work.Desk.Client.AskAsync(new FindContacts(text), _work.Desk.Session).ConfigureAwait(true) : [];
        if (text != _find.Text) return;
        _found.Fill(
        [
            .. contacts.Select(c => new Row(c.Name) { Detail = c.Phone, Subject = c }),
            .. text.Trim().Length > 2 ? new[] { new Row(_words["new-customer"]) } : [],
        ]);
    }

    private Task ChooseAsync(ContactInfo? contact)
    {
        var (typed, isNumber) = (_find.Trimmed, _find.Text.Count(char.IsDigit) > 2);
        _known = contact;
        _name.Show(true);
        _phone.Show(true);
        _name.Text = contact?.Name ?? (isNumber ? string.Empty : typed);
        _phone.Text = contact is not null ? contact.Phone ?? string.Empty : isNumber ? typed : string.Empty;
        _found.Fill([]);
        _form.Activate(_name.Text.Length == 0 ? _name : _method);
        return Task.CompletedTask;
    }

    private void ShowAddress()
    {
        _address.Show(IsDelivery);
        _form.Update();
    }

    private async Task GoOnAsync()
    {
        if (!_name.IsShown)
        {
            await ChooseAsync(null).ConfigureAwait(true);
            return;
        }

        var contact = new ContactInfo(_known?.ContactId ?? _work.Desk.Client.CreateId(), _name.Trimmed, _phone.Trimmed.Length > 0 ? _phone.Trimmed : null);
        if (contact != _known)
        {
            await _work.Desk.Client.SendAsync(new SaveContact(contact.ContactId, contact.Name, contact.Phone), _work.Desk.Session).ConfigureAwait(true);
            _known = contact;
        }

        var customer = string.Join(", ", new[] { contact.Name, contact.Phone }.OfType<string>());
        await _work.OpenOrderAsync(_work.Drafts.Create(
            Channels.Phone, new() { [OrderAttributes.Customer] = customer },
            new Fulfilment(IsDelivery ? FulfilmentMethod.Delivery : FulfilmentMethod.Pickup, contact.ContactId, IsDelivery ? _address.Trimmed : null, null))).ConfigureAwait(true);
    }
}
