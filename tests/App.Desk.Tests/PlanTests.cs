using App.Desk.Parts;

namespace App.Desk.Tests;

/// <summary>A list whose rows stand where they are in a drawing.</summary>
public sealed class PlanTests
{
    // Hall:  1   2      3
    //          4
    //        5          6
    private static readonly (string Title, double X, double Y)[] Hall = [("1", 60, 80), ("2", 220, 80), ("3", 600, 80), ("4", 140, 250), ("5", 60, 430), ("6", 600, 430)];

    [Fact]
    public async Task Arrows_go_to_what_stands_nearest_in_that_direction()
    {
        var list = CreatePlan();
        Assert.Equal("2 3 6 5 4", await WalkAsync(list, "1", DeskKey.Right, DeskKey.Right, DeskKey.Down, DeskKey.Left, DeskKey.Up));
        Assert.Equal("4 5", await WalkAsync(list, "1", DeskKey.Down, DeskKey.Down));
        Assert.Equal("1", await WalkAsync(list, "2", DeskKey.Left));
    }

    [Fact]
    public async Task At_the_edge_of_the_drawing_an_arrow_stays_where_it_is()
    {
        var list = CreatePlan();
        Assert.Equal("1 1", await WalkAsync(list, "1", DeskKey.Left, DeskKey.Up));
        Assert.Equal("6 6", await WalkAsync(list, "6", DeskKey.Right, DeskKey.Down));
    }

    [Fact]
    public async Task Page_keys_and_a_press_on_its_name_open_another_drawing()
    {
        var list = CreatePlan();
        Assert.Equal("Hall", list.Page!.Name);
        Assert.Equal("7", await WalkAsync(list, "4", DeskKey.PageDown));
        Assert.Equal("Roof", list.Page!.Name);
        Assert.Equal("1", await WalkAsync(list, "7", DeskKey.PageUp));
        list.Show(list.Pages[1]);
        Assert.Equal(("Roof", "7"), (list.Page!.Name, list.Chosen!.Title));
        list.Show(list.Pages[1]);
        Assert.Equal("7", list.Chosen!.Title);
    }

    [Fact]
    public async Task What_found_no_place_in_the_drawing_stands_below_it_and_is_reached_with_the_arrows()
    {
        var list = CreatePlan(new Row("8") { Group = "Hall", Subject = "8" }, new Row("9") { Group = "Hall", Subject = "9" });
        list.Columns = 4;
        Assert.Equal("8 9 9 5", await WalkAsync(list, "5", DeskKey.Down, DeskKey.Right, DeskKey.Down, DeskKey.Up));
    }

    [Fact]
    public void Boxes_and_lines_are_written_the_same_way_in_every_language()
    {
        var before = Thread.CurrentThread.CurrentCulture;
        Thread.CurrentThread.CurrentCulture = new("de-DE");
        try
        {
            Assert.Equal("M10.5 20H40.5V32H10.5Z", PlanPath.Box(10.5, 20, 30, 12));
            Assert.Equal("M15 20H35A5 5 0 0 1 40 25V27A5 5 0 0 1 35 32H15A5 5 0 0 1 10 27V25A5 5 0 0 1 15 20Z", PlanPath.Box(10, 20, 30, 12, 5));
            Assert.Equal("M1.5 2L3 4", PlanPath.Line(1.5, 2, 3, 4));
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = before;
        }
    }

    [Fact]
    public void A_field_that_waits_quietly_appears_when_somebody_types()
    {
        var number = new TextPart("Table number") { IsQuiet = true };
        Assert.False(number.IsShown);
        number.IsActive = true;
        Assert.True(number.IsShown);
        number.Type("7");
        number.IsActive = false;
        Assert.True(number.IsShown);
        number.Text = string.Empty;
        Assert.False(number.IsShown);
    }

    private static ListPart CreatePlan(params Row[] others)
    {
        var list = new ListPart("Tables") { Shape = ListShape.Plan };
        list.Fill(
            [
                .. Hall.Select(t => new Row(t.Title) { Group = "Hall", Subject = t.Title, Spot = new RowSpot(t.X, t.Y, 96, 76) }),
                .. others,
                new Row("7") { Group = "Roof", Subject = "7", Spot = new RowSpot(60, 80, 96, 76) },
            ],
            [new PlanPage("Hall", 960, 590, []), new PlanPage("Roof", 960, 590, [])]);
        return list;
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
}
