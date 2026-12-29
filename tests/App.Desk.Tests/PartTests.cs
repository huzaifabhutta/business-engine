using App.Desk.Parts;

namespace App.Desk.Tests;

/// <summary>What the keys do, whatever a screen is about.</summary>
public sealed class PartTests
{
    [Fact]
    public async Task Arrows_move_between_tiles_as_the_eye_expects_and_each_group_begins_on_its_own_line()
    {
        // Hall: 1 2 3 / 4 5   Roof: 6 7 8 / 9
        var list = new ListPart("Tables") { Shape = ListShape.Tiles, Columns = 3 };
        list.Fill(Enumerable.Range(1, 9).Select(i => new Row($"{i}") { Group = i <= 5 ? "Hall" : "Roof", Subject = i }));
        Assert.Equal("4 5 7 9", await WalkAsync(list, "1", DeskKey.Down, DeskKey.Right, DeskKey.Down, DeskKey.Down));
        Assert.Equal("5 7", await WalkAsync(list, "2", DeskKey.Down, DeskKey.Down));
        Assert.Equal("5 6", await WalkAsync(list, "3", DeskKey.Down, DeskKey.Right));
        Assert.Equal("5 2 2", await WalkAsync(list, "7", DeskKey.Up, DeskKey.Up, DeskKey.Up));
        Assert.Equal("1 1", await WalkAsync(list, "9", DeskKey.PageUp, DeskKey.Left));
        Assert.Equal("6 6 1 1", await WalkAsync(list, "2", DeskKey.PageDown, DeskKey.PageDown, DeskKey.PageUp, DeskKey.Left));
    }

    [Fact]
    public void The_same_row_stays_chosen_when_the_list_is_made_again()
    {
        var list = new ListPart("Orders");
        list.Fill([Row("a"), Row("b"), Row("c")]);
        list.Choose(r => r.Title == "b");
        list.Fill([Row("new"), Row("a"), Row("b"), Row("c")]);
        Assert.Equal("b", list.Chosen!.Title);
        list.Fill([Row("a"), Row("c")]);
        Assert.Equal("c", list.Chosen!.Title);
        list.Fill([]);
        Assert.Null(list.Chosen);
        Assert.Null(list.Press(DeskKey.Down));

        static Row Row(string title) => new(title) { Subject = title };
    }

    [Fact]
    public async Task A_click_on_a_row_that_moved_opens_that_row_and_one_that_is_gone_opens_nothing()
    {
        var opened = new List<string>();
        var list = new ListPart("Orders", row =>
        {
            opened.Add(row.Title);
            return Task.CompletedTask;
        });
        var (a, b) = (new Row("a") { Subject = 1 }, new Row("b") { Subject = 2 });
        list.Fill([a, b]);
        var (onA, onB) = (list.Click(a), list.Click(b));
        list.Fill([new Row("x") { Subject = 3 }, new Row("b, changed") { Subject = 2 }]);
        await onA.Run();
        await onB.Run();
        Assert.Equal(["b, changed"], opened);
    }

    [Fact]
    public void The_back_key_takes_the_last_letter_away_or_everything_that_is_marked()
    {
        var pin = new TextPart("PIN");
        pin.Type("12");
        pin.Erase();
        Assert.Equal("1", pin.Text);
        pin.Erase();
        pin.Erase();
        Assert.Equal(string.Empty, pin.Text);
        pin.Type("48");
        pin.Mark();
        pin.Erase();
        Assert.Equal(string.Empty, pin.Text);
    }

    [Fact]
    public void What_is_typed_first_takes_the_place_of_the_old_text_and_the_rest_is_added()
    {
        var name = new TextPart("Name", "old") { Longest = 5 };
        name.Mark();
        name.Type("n");
        name.Type("ew");
        Assert.Equal("new", name.Text);
        name.Type("est!");
        Assert.Equal("newes", name.Text);
    }

    [Fact]
    public async Task A_count_is_a_whole_number_of_at_least_one()
    {
        var count = new CountPart("Quantity", 2);
        await PressAsync(count, DeskKey.Minus, DeskKey.Down, DeskKey.Down);
        Assert.Equal(1, count.Value);
        await PressAsync(count, DeskKey.Up, DeskKey.Plus);
        Assert.Equal(3, count.Value);
        count.Type("7");
        Assert.Equal(7, count.Value);
        foreach (var wrong in new[] { "", "0", "1.5", "-2", "x", "1000", "1,5" })
        {
            count.Text = wrong;
            Assert.Null(count.Value);
        }

        Assert.Equal(0.5m, new CountPart("Quantity", 0.5m).Value);
    }

    [Fact]
    public async Task Tab_goes_through_what_is_shown_and_an_empty_field_leaves_enter_and_the_arrows_to_others()
    {
        var added = 0;
        var list = new ListPart("Dishes", _ => Task.FromResult(added++));
        list.Fill([new Row("a"), new Row("b")]);
        var (field, hidden, last) = (new TextPart("Find") { List = list }, new TextPart("Hidden"), new TextPart("Last"));
        hidden.Show(false);
        var saved = 0;
        var form = new DeskForm("Order", field, list, hidden, last) { Do = [new("Save", DeskKey.Enter, () => Task.FromResult(saved++), () => last.Text.Length > 0)] };

        Assert.Same(field, form.Active);
        Assert.Null(form.Press(DeskKey.Enter));
        field.Text = "b";
        await form.Press(DeskKey.Down)!.Run();
        await form.Press(DeskKey.Enter)!.Run();
        Assert.Equal((1, "b"), (added, list.Chosen!.Title));
        Assert.Same(field, form.Active);

        field.Text = string.Empty;
        await form.Press(DeskKey.Up)!.Run();
        Assert.Same(list, form.Active);
        await form.Press(DeskKey.Tab)!.Run();
        Assert.Same(last, form.Active);
        Assert.False(field.IsActive);
        Assert.Null(form.Press(DeskKey.Enter));
        last.Text = "x";
        await form.Press(DeskKey.Enter)!.Run();
        Assert.Equal(1, saved);
        await form.Press(DeskKey.Tab)!.Run();
        Assert.Same(field, form.Active);
        await form.Press(DeskKey.BackTab)!.Run();
        last.Type("y");
        Assert.Equal("y", last.Text);
        last.Show(false);
        Assert.Same(field, form.Active);
    }

    private static async Task<string> WalkAsync(ListPart list, string from, params DeskKey[] keys)
    {
        list.Choose(r => r.Title == from);
        var way = new List<string>();
        foreach (var key in keys)
        {
            await list.Press(key)!.Run();
            way.Add(list.Chosen!.Title);
        }

        return string.Join(' ', way);
    }

    private static async Task PressAsync(Part part, params DeskKey[] keys)
    {
        foreach (var key in keys) await part.Press(key)!.Run();
    }
}
