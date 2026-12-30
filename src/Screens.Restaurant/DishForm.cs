using App.Desk;
using App.Desk.Parts;
using Modules.Restaurant.Menu;

namespace Screens.Restaurant;

/// <summary>Asks for the size, the extras, a wish and how many.</summary>
internal sealed class DishForm
{
    private readonly Desk _desk;
    private readonly DeskForm _form;
    private readonly Action<DishChoice> _add;
    private readonly ListPart _sizes;
    private readonly ListPart _extras;
    private readonly CountPart _count;
    private readonly TextPart _note;
    private readonly IReadOnlyList<Extra> _all;
    private readonly HashSet<Guid> _chosen = [];

    public DishForm(Desk desk, MenuDish dish, IReadOnlyList<DishSize> sizes, IReadOnlyList<Extra> extras, Action<DishChoice> add)
    {
        (_desk, _add, _all) = (desk, add, extras);
        var words = desk.Words;
        _sizes = new ListPart(words["size"]) { Shape = ListShape.Tabs };
        _sizes.Fill(sizes.Select(s => new Row(s.Name ?? dish.Name) { Value = words.Rupees(s.Price), Subject = s }));
        _extras = new ListPart(words["extras"], SwitchAsync) { OpensWith = DeskKey.Space };
        _count = new CountPart(words["quantity"]);
        _note = new TextPart(words["note"]) { Hint = words["note-example"] };
        Part[] parts = [.. dish.Sizes.Count > 1 ? [_sizes] : Array.Empty<Part>(), _extras, _count, _note];
        _form = new DeskForm(dish.Name, parts) { Do = [new(words["add"], DeskKey.Enter, AddAsync, () => _count.Value is not null) { IsMain = true }] };
        _sizes.Moved = Render;
        _count.Typed = Render;
        Render();
    }

    public void Open() => _desk.Open(_form);

    private DishChoice Choice => new((DishSize)_sizes.Chosen!.Subject!, [.. _all.Where(e => _chosen.Contains(e.ExtraId))], _count.Value ?? 0, _note.Trimmed);

    private void Render()
    {
        var words = _desk.Words;
        _extras.Fill(_all.Select(e => new Row(e.Name) { Subject = e.ExtraId, IsOn = _chosen.Contains(e.ExtraId), Value = e.Price > 0 ? words.Rupees(e.Price, "+ ") : null }));
        _form.Say(new Fact(string.Empty, words.Rupees((Choice.Size.Price + Choice.Extras.Sum(e => e.Price)) * Choice.Quantity), FactKind.Large));
        _form.Update();
    }

    private Task SwitchAsync(Row row)
    {
        var id = (Guid)row.Subject!;
        if (!_chosen.Remove(id)) _chosen.Add(id);
        Render();
        return Task.CompletedTask;
    }

    private Task AddAsync()
    {
        _desk.Close(_form);
        _add(Choice);
        return Task.CompletedTask;
    }
}
