using System.Globalization;
using App.Desk.Parts;
using App.Desk.Words;

namespace App.Desk.Closing;

/// <summary>How many of each note are in a drawer, or only the total.</summary>
internal sealed class CountForm
{
    private static readonly decimal[] Notes = [5_000, 1_000, 500, 100, 50, 20, 10, 5, 2, 1];
    private readonly Desk _desk;
    private readonly DeskForm _form;
    private readonly TextPart[] _pieces;
    private readonly TextPart _total;

    public CountForm(Desk desk, string name, decimal? before, Action<decimal> done)
    {
        _desk = desk;
        var words = desk.Words;
        _pieces = [.. Notes.Select(n => new TextPart($"{words.Rupees(n)} ×") { IsLeftToRight = true, Longest = 5, Typed = Add })];
        _total = new TextPart(words["cash.counted-total"], before is { } counted ? Amounts.Write(counted) : string.Empty) { IsLeftToRight = true, Longest = 15 };
        _form = new DeskForm($"{words["cash.count"]}: {name}", [.. _pieces, _total]);
        _form.Say(new Fact(string.Empty, words["cash.count-hint"], FactKind.Hint));
        _total.Typed = _form.Update;
        _form.Do = [new(words["cash.count-done"], DeskKey.Enter, FinishAsync, () => Amounts.Read(_total.Text) is not null) { IsMain = true }];

        Task FinishAsync()
        {
            desk.Close(_form);
            done(Amounts.Read(_total.Text)!.Value);
            return Task.CompletedTask;
        }
    }

    public void Open() => _desk.Open(_form);

    /// <summary>Something that is no number makes no total, so that nobody takes a wrong one for right.</summary>
    private void Add()
    {
        decimal sum = 0;
        for (var i = 0; i < Notes.Length; i++)
        {
            if (_pieces[i].Trimmed.Length == 0) continue;
            if (!int.TryParse(_pieces[i].Trimmed, NumberStyles.None, CultureInfo.InvariantCulture, out var count))
            {
                _total.Text = string.Empty;
                return;
            }

            sum += count * Notes[i];
        }

        _total.Text = Amounts.Write(sum);
    }
}
