using System.Text;
using App.Desk.Connection;
using App.Desk.Parts;
using App.Screens.Tests;
using App.Site.Tests;
using Engine.Contracts.Devices;
using Engine.Contracts.Modules;
using Engine.Contracts.Security;
using Modules.Restaurant;
using Screens.Restaurant;

namespace App.Desk.Tests;

/// <summary>Someone who sits in front of the app and has only a keyboard.</summary>
internal sealed class Cashier : IAsyncDisposable
{
    public const string StaffPin = "73164208";
    public const string OwnerPin = "48291537";

    /// <summary>A little more than the app itself waits for the sandbox, which is a program of its own.</summary>
    private const int LongestWork = 35;
    private readonly WindowThread _window = new();
    private readonly List<Exception> _faults = [];
    private readonly List<string> _unknown = [];
    private Desk _desk = null!;

    public MemoryStore Store { get; private init; } = new();

    /// <summary>The addresses that were opened in the browser.</summary>
    public List<Uri> Pages { get; } = [];

    public static async Task<Cashier> StartAsync(Uri address, MemoryStore? store = null, BadLine? line = null, Func<DeskOptions, DeskOptions>? change = null)
    {
        var cashier = new Cashier { Store = store ?? new MemoryStore() };
        var options = new DeskOptions(address, cashier.Store)
        {
            OpenPage = cashier.Pages.Add,
            Failed = cashier._faults.Add,
            Businesses = [new RestaurantScreens()],
            CreateNetwork = () => line ?? new BadLine(),
            Times = new ClientTimes
            {
                Pause = TimeSpan.FromMilliseconds(20),
                Again = TimeSpan.FromMilliseconds(50),
                Look = TimeSpan.FromMilliseconds(50),
                Care = TimeSpan.FromMilliseconds(100),
            },
        };
        cashier._desk = await cashier._window.DoAsync(() =>
        {
            var desk = new Desk(change is null ? options : change(options));
            desk.Start();
            return desk;
        });
        return cashier;
    }

    /// <summary>A small restaurant where everyone has a PIN.</summary>
    public static async Task<TestNode> OpenRestaurantAsync(Uri? taxService = null)
    {
        var node = await OpenNodeAsync(taxService, new RestaurantModule());
        await SmallRestaurant.FillAsync(node.Counter);
        return node;
    }

    /// <summary>A site where everyone has a PIN.</summary>
    public static async Task<TestNode> OpenNodeAsync(Uri? taxService = null, params IModule[] modules)
    {
        var node = await TestNode.OpenAsync(taxService, modules);
        await node.Counter.SendAsync(new SetPin(node.Staff[StaffRole.Operator], new SecretText(StaffPin)));
        await node.Counter.SendAsync(new SetPin(node.Staff[StaffRole.Manager], new SecretText(StaffPin)));
        return node;
    }

    /// <summary>An approved computer where someone signed in. With the code of a station, it takes payments.</summary>
    public static async Task<Cashier> SignInAsync(TestNode node, string person, string pin = StaffPin, string? station = null, BadLine? line = null, MemoryStore? store = null, Func<DeskOptions, DeskOptions>? change = null)
    {
        var cashier = await StartAsync(node.Node.Address, store, line, change);
        await cashier.SeesAsync("Device name");
        await cashier.TypeAsync("Counter PC");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("Waiting for approval");
        await ApproveAsync(node, station);
        await cashier.SignInAsync(person, pin);
        return cashier;
    }

    public static async Task ApproveAsync(TestNode node, string? station = null)
    {
        foreach (var device in (await node.Counter.AskAsync(new ListDevices())).Where(d => d.State == DeviceState.Waiting))
            await node.Counter.SendAsync(new ApproveDevice(device.DeviceId, station));
    }

    public async Task SignInAsync(string person, string pin)
    {
        await SeesAsync("Select your account");
        await ChooseAsync(person);
        await PressAsync(DeskKey.Enter);
        await TypeAsync(pin);
        await PressAsync(DeskKey.Enter);
        await SeesAsync($"· {person}");
    }

    /// <summary>After the set-up, the owner writes down what opens the backups on another computer.</summary>
    public async Task WriteDownKeyAsync()
    {
        await SeesAsync("== Recovery key ==");
        await PressAsync(DeskKey.Enter);
    }

    /// <summary>Presses keys, one after the other, and waits each time until everything is done.</summary>
    public async Task PressAsync(params DeskKey[] keys)
    {
        foreach (var key in keys)
        {
            await _window.DoAsync(() => _desk.Press(key));
            await WaitAsync(() => !_desk.IsBusy, () => $"{key} never ends.", LongestWork);
        }
    }

    /// <summary>Presses a key and goes on at once.</summary>
    public Task PressWithoutWaitingAsync(DeskKey key) => _window.DoAsync(() => _desk.Press(key));

    /// <summary>Touches a row, or clicks it.</summary>
    public async Task ClickAsync(string list, string title, string? choice = null)
    {
        await _window.DoAsync(() =>
        {
            var part = Top.Parts.OfType<ListPart>().Single(p => p.Label == list);
            var row = part.Rows.First(r => r.Title == title);
            if (choice is null) _desk.Click(part, row);
            else _desk.Click(part, row, row.Choices.Single(c => c.Label == choice));
            return true;
        });
        await WaitAsync(() => !_desk.IsBusy, () => $"The click on {title} never ends.", LongestWork);
    }

    /// <summary>
    /// Touches a button of the screen or of the line with the pages. Nobody can touch what a window does not show, so the list under the name is opened first
    /// for what stands in it.
    /// </summary>
    public async Task ClickActionAsync(string label)
    {
        if (await _window.DoAsync(() => _desk.Dialog is null && _desk.Screen.Actions.All(a => !a.Label.StartsWith(label, StringComparison.Ordinal)) && _desk.Navigation.Any(a => a.Label == label && a.IsUnderName)))
        {
            await PressAsync(DeskKey.ControlM);
            await ClickAsync("More", label);
            return;
        }

        await _window.DoAsync(() =>
        {
            var button = Top.Actions.FirstOrDefault(a => a.Label.StartsWith(label, StringComparison.Ordinal) && a is { IsEnabled: true, IsKeyOnly: false });
            if (button is not null) _desk.Click(button);
            else _desk.Press(_desk.Navigation.FirstOrDefault(a => a.Label == label && _desk.Dialog is null)?.Key ?? throw new InvalidOperationException($"No button says '{label}'.\n{Draw()}"));
            return true;
        });
        await WaitAsync(() => !_desk.IsBusy, () => $"The click on {label} never ends.", LongestWork);
    }

    /// <summary>Touches the large digits that a window shows for an amount or a PIN.</summary>
    public Task ClickDigitsAsync(string digits) => _window.DoAsync(() =>
    {
        var field = Top.Parts.OfType<TextPart>().Single(p => p is { IsShown: true } and ({ HasPad: true } or { IsSecret: true }));
        _desk.Activate(field);
        foreach (var digit in digits) _desk.Type($"{digit}");
        return true;
    });

    /// <summary>Touches the button beside a number that makes it larger.</summary>
    public Task ClickPlusAsync(string label, int times) => _window.DoAsync(() =>
    {
        var field = Top.Parts.Single(p => p.Label == label && p is CountPart or PiecesPart);
        _desk.Activate(field);
        for (var i = 0; i < times; i++) _desk.Press(DeskKey.Plus);
        return true;
    });

    /// <summary>Opens a table by its number.</summary>
    public async Task OpenTableAsync(string number)
    {
        await PressAsync(DeskKey.F1);
        await TypeAsync(number);
        await PressAsync(DeskKey.Enter);
        await SeesAsync($"== Table {number} ==");
    }

    /// <summary>Types a part of the name of a dish and adds it.</summary>
    public async Task AddAsync(string dish)
    {
        await GoToAsync("Search the menu");
        await TypeAsync(dish);
        await PressAsync(DeskKey.Enter);
    }

    /// <summary>The rows of a list, such as the order.</summary>
    public Task<string[]> RowsAsync(string label) => _window.DoAsync(() => Top.Parts.OfType<ListPart>().Single(p => p.Label == label).Rows.Select(Text).ToArray());

    /// <summary>Presses a key that means nothing here.</summary>
    public async Task PressInVainAsync(DeskKey key) => Assert.False(await _window.DoAsync(() => _desk.Press(key)), $"{key} does something.");

    public Task TypeAsync(string text) => _window.DoAsync(() =>
    {
        foreach (var letter in text) _desk.Type($"{letter}");
        return 0;
    });

    /// <summary>Clears the active field first.</summary>
    public async Task ReplaceAsync(string text)
    {
        await _window.DoAsync(() => (((Top.Active as TextPart) ?? throw new InvalidOperationException("No field is active.")).Text = string.Empty).Length);
        await TypeAsync(text);
    }

    /// <summary>Moves with the arrows until the row with these words is chosen.</summary>
    public async Task ChooseAsync(string words)
    {
        await SeesAsync(words);
        for (var i = 0; i < 400; i++)
        {
            var (chosen, index, target) = await _window.DoAsync(() =>
            {
                var list = Top.Active as ListPart ?? (Top.Active as TextPart)?.List ?? throw new InvalidOperationException($"No list is active.\n{Draw()}");
                var rows = list.Rows.ToList();
                return (list.Chosen, rows.IndexOf(list.Chosen!), rows.FindIndex(r => r.Title == words) is >= 0 and var exact
                    ? exact
                    : rows.FindIndex(r => $"{r.Title} {r.Detail}".Contains(words, StringComparison.Ordinal)));
            });
            Assert.True(target >= 0, $"'{words}' is not in the active list.\n{await ReadAsync()}");
            if (index == target) return;
            await PressAsync(index < target ? DeskKey.Down : DeskKey.Up);
        }

        Assert.Fail($"'{words}' cannot be reached with the arrows.");
    }

    /// <summary>Goes to a field or list with the Tab key.</summary>
    public async Task GoToAsync(string label)
    {
        for (var i = 0; i < 20; i++)
        {
            if (await _window.DoAsync(() => Top.Active?.Label) == label) return;
            await PressWithoutWaitingAsync(DeskKey.Tab);
        }

        Assert.Fail($"'{label}' cannot be reached with Tab.\n{await ReadAsync()}");
    }

    public Task SeesAsync(string words) => WaitAsync(() => Draw().Contains(words, StringComparison.Ordinal), () => $"'{words}' is missing.\n{Draw()}");

    /// <summary>Presses a key and waits for the screen that comes. The one before may already have the same words.</summary>
    public async Task PressForNewScreenAsync(DeskKey key)
    {
        var before = await LookAsync(d => d.Screen);
        await PressAsync(key);
        await WaitAsync(() => !ReferenceEquals(_desk.Screen, before), () => $"{key} shows no other screen.\n{Draw()}");
    }

    public Task DoesNotSeeAsync(string words) => WaitAsync(() => !Draw().Contains(words, StringComparison.Ordinal), () => $"'{words}' is still there.\n{Draw()}");

    /// <summary>Closes the window.</summary>
    public Task LeaveAsync(Action end) => _window.DoAsync(() =>
    {
        _desk.Leave(end);
        return true;
    });

    /// <summary>Everything that the window would show.</summary>
    public Task<string> ReadAsync() => _window.DoAsync(Draw);

    public Task<T> LookAsync<T>(Func<Desk, T> read) => _window.DoAsync(() => read(_desk));

    public async ValueTask DisposeAsync()
    {
        await _window.DoAsync(async () =>
        {
            await _desk.DisposeAsync();
            return 0;
        });
        _window.Dispose();
        Assert.True(_faults.Count == 0, string.Join('\n', _faults));
        Assert.True(_unknown.Count == 0, string.Join('\n', _unknown));
    }

    private static string Text(Row row) => string.Join(" · ", new[] { row.Count, row.Title, row.SecondTitle, row.Detail, row.Middle, row.Value, row.Badge, row.IsOn ? "✓" : null }.OfType<string>());

    private DeskScreen Top => _desk.Dialog ?? _desk.Screen;

    private async Task WaitAsync(Func<bool> isTrue, Func<string> otherwise, int seconds = 8)
    {
        var until = DateTime.UtcNow.AddSeconds(seconds);
        while (!await _window.DoAsync(isTrue))
        {
            if (DateTime.UtcNow > until) Assert.Fail(await _window.DoAsync(otherwise));
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }
    }

    private string Draw()
    {
        var text = new StringBuilder().AppendLine(_desk.Heading);
        if (!_desk.IsConnected) text.AppendLine("(no connection)");
        foreach (var warning in _desk.Warnings) text.AppendLine((string)$"⚠ {warning.Label} {warning.Value}");
        if (_desk.Environment is { } environment)
            text.AppendLine((string)$"{environment.Notice} {(environment.HasChoice ? $"ControlT {(environment.IsSandbox ? environment.Live : environment.Sandbox)}" : string.Empty)}");
        if (_desk.Guests is { } guests) text.AppendLine((string)$"[{guests.Key} {guests.Label}]");
        Draw(_desk.Screen);
        if (_desk.Dialog is { } dialog) Draw(dialog);
        if (_desk.Message is { } message) text.AppendLine((string)$"{(message.IsBad ? "!" : "*")} {message.Text}");
        return text.AppendJoin(" | ", _desk.Navigation.Select(a => $"{a.Key} {a.Label}").Concat(_desk.More is { } more ? [$"{more.Key} {more.Label}"] : Array.Empty<string>())).ToString();

        void Draw(DeskScreen screen)
        {
            CheckKeys(screen);
            text.AppendLine((string)$"== {screen.Title} ==");
            foreach (var fact in screen.Facts) text.AppendLine((string)$"{fact.Label} {fact.Value}".Trim());
            foreach (var part in screen.Parts.Where(p => p.IsShown))
            {
                text.AppendLine((string)$"{(ReferenceEquals(part, screen.Active) ? ">" : " ")} {part.Label}{(part is TextPart field ? $": [{(field.IsSecret ? new string('*', field.Text.Length) : field.Text)}] {field.Hint}" : string.Empty)}");
                if (part is TablePart table) DrawTable(table);
                if (part is not ListPart list) continue;
                foreach (var row in list.Rows)
                    text.AppendLine((string)$"   {(ReferenceEquals(row, list.Chosen) ? "*" : "-")} {string.Join(" · ", new[] { row.Group, Text(row) }.OfType<string>())}");
                if (list.Rows.Count == 0) text.AppendLine((string)$"   {list.WhenEmpty}");
            }

            text.AppendJoin(" | ", screen.Actions.Select(a => $"{(a.IsEnabled ? string.Empty : "(")}{a.Key} {a.Label}{(a.IsEnabled ? string.Empty : ")")}")).AppendLine();
        }

        void DrawTable(TablePart table)
        {
            text.AppendLine((string)$"   {string.Join(" · ", table.Columns.Select(c => c.Title))}");
            foreach (var row in table.Rows) text.AppendLine((string)$"   {(ReferenceEquals(row, table.Rows[table.Index]) ? "*" : "-")} {string.Join(" · ", row)}");
            if (table.Totals.Count > 0) text.AppendLine((string)$"   = {string.Join(" · ", table.Totals)}");
        }
    }

    /// <summary>Two buttons with the same key would leave one of them for the mouse only.</summary>
    private void CheckKeys(DeskScreen screen)
    {
        var all = screen.Actions.Concat(_desk.Navigation.Where(_ => ReferenceEquals(screen, _desk.Screen)));
        if (ReferenceEquals(screen, _desk.Screen) && _desk.More is { } more) all = all.Append(more);
        foreach (var twice in all.GroupBy(a => a.Key).Where(g => g.Count() > 1))
            _unknown.Add($"{screen.GetType().Name}: {twice.Key} is used for {string.Join(" and ", twice.Select(a => a.Label))}");

        // What has no button of its own needs a row that does the same, or nobody without a keyboard gets there.
        var rows = screen.Parts.Where(p => p.IsShown).OfType<ListPart>().SelectMany(p => p.Rows).Select(r => r.Key).ToHashSet();
        foreach (var hidden in screen.Actions.Where(a => a is { IsKeyOnly: true, IsEnabled: true } && !rows.Contains(a.Key)))
            _unknown.Add($"{screen.GetType().Name}: {hidden.Key} {hidden.Label} cannot be reached without a keyboard");
    }
}
