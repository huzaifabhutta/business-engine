using App.Desk.Parts;
using Engine.Contracts.Customers;

namespace App.Desk.Customers;

/// <summary>A field that finds customers while someone types, with the list of those it found.</summary>
internal sealed class ContactSearch
{
    private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(200);
    private const int Shortest = 3;
    private readonly Desk _desk;
    private readonly string? _newWord;

    /// <param name="desk">The app.</param>
    /// <param name="label">What the field is called.</param>
    /// <param name="choose">Gets the customer, or null for a new one.</param>
    /// <param name="newWord">What a new customer is called where one can be added. There, every character finds somebody.</param>
    public ContactSearch(Desk desk, string label, Func<ContactInfo?, Task> choose, string? newWord = null)
    {
        (_desk, _newWord) = (desk, newWord);
        Found = new ListPart(newWord is null ? desk.Words["customers"] : label, row => choose(row.Subject as ContactInfo)) { WhenEmpty = newWord is null ? desk.Words["customers.find-hint"] : null };
        Field = new TextPart(label) { Longest = 60, List = Found, Typed = Find };
    }

    /// <summary>Runs after each letter.</summary>
    public Action? Typed { get; set; }

    public TextPart Field { get; }

    public ListPart Found { get; }

    private void Find()
    {
        Typed?.Invoke();
        _desk.Run(new DeskStep(new object(), FindAsync));
    }

    private async Task FindAsync()
    {
        // People type a whole number at once, and only the last of it matters.
        var text = Field.Text;
        await Task.Delay(Pause, _desk.Session).ConfigureAwait(true);
        if (text != Field.Text) return;
        var length = text.Trim().Length;
        var isEnough = length >= (_newWord is null ? Shortest : 1);
        var contacts = isEnough ? await _desk.Client.AskAsync(new FindContacts(text), _desk.Session).ConfigureAwait(true) : [];
        if (text != Field.Text) return;
        if (_newWord is null) Found.WhenEmpty = _desk.Words[isEnough ? "customers.not-found" : "customers.find-hint"];
        Found.Fill(
        [
            .. contacts.Select(c => new Row(c.Name) { Detail = c.Phone, Subject = c }),
            .. _newWord is not null && length >= Shortest ? new[] { new Row(_newWord) } : [],
        ]);
    }
}
