using Engine.Contracts.Catalog;
using Engine.Contracts.Commands;
using Engine.Contracts.Items;
using Engine.Contracts.Modules;

namespace Modules.Restaurant.Menu.Rows;

/// <summary>What an import would save. It compares the rows with the menu that is there.</summary>
internal sealed class MenuPlan
{
    /// <summary>More than any restaurant has, and little enough for the time that a module gets.</summary>
    public const int MostRows = 2_000;

    private readonly MenuCells _cells = new();
    private readonly MenuContent _menu;
    private readonly IReadOnlyList<ItemInfo> _items;
    private readonly IReadOnlyList<string> _taxCategories;
    private readonly ILookup<string, ItemInfo> _byName;
    private readonly Dictionary<string, ItemInfo> _byCode;
    private readonly Dictionary<Guid, Dish> _dishes;
    private readonly Dictionary<string, (MenuGroup Group, MenuRow Row, string? SecondName)> _named = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<MenuGroup> _groups = [];
    private readonly List<PlannedDish> _planned = [];
    private readonly Dictionary<Guid, MenuRow> _seen = [];
    private int _addedGroups;
    private int _lastCode;

    private MenuPlan(MenuContent menu, IReadOnlyList<ItemInfo> items, IReadOnlyList<string> taxCategories)
    {
        (_menu, _items, _taxCategories) = (menu, items, taxCategories);
        _byCode = items.ToDictionary(i => i.Code, StringComparer.Ordinal);
        _dishes = menu.Dishes.ToDictionary(d => d.ItemId);
        _byName = items.Where(i => _dishes.ContainsKey(i.ItemId)).ToLookup(i => i.Name, StringComparer.OrdinalIgnoreCase);
    }

    public MenuCheck Check => new(
        _cells.Problems, _planned.Count(d => d.IsNew), _planned.Count(d => !d.IsNew && d.IsChanged), _planned.Count(d => !d.IsChanged), _addedGroups);

    /// <summary>The parts of the menu that are new or change.</summary>
    public IReadOnlyList<MenuGroup> Groups => _groups;

    /// <summary>The dishes that are new or change.</summary>
    public IReadOnlyList<PlannedDish> Dishes => [.. _planned.Where(d => d.IsChanged)];

    public static async Task<MenuPlan> MakeAsync(IReadOnlyList<MenuRow> rows, ModuleContext context, CancellationToken cancel)
    {
        if (rows.Count == 0) throw new CommandRefusedException("restaurant.import-empty", "There is no row with an item.");
        if (rows.Count > MostRows) throw new CommandRefusedException("restaurant.import-too-long", $"A file can have at most {MostRows} rows.");
        var menu = new MenuContent(
            await MenuStore.ReadGroupsAsync(context.Tables, cancel).ConfigureAwait(false), await MenuStore.ReadDishesAsync(context.Tables, cancel).ConfigureAwait(false), []);
        var plan = new MenuPlan(menu, await context.Items.ReadAsync(cancel).ConfigureAwait(false), context.Items.TaxCategories);
        plan.Read(rows);
        return plan;
    }

    /// <summary>For the activity log: every price and name that changes, and how many dishes are new.</summary>
    public (object? Before, object Now) Describe()
    {
        var changed = _planned.Where(d => !d.IsNew && d.IsChanged).ToArray();
        var added = _planned.Count(d => d.IsNew);
        return (
            changed.Length == 0 ? null : new { prices = changed.SelectMany(d => PricesOf(d.ItemBefore ?? d.Item, d.DishBefore!)), items = changed.Select(d => Describe(d.ItemBefore ?? d.Item, d.DishBefore!)) },
            new { added, prices = changed.SelectMany(d => PricesOf(d.Item, d.Dish)), items = changed.Select(d => Describe(d.Item, d.Dish)) });
    }

    private static IEnumerable<object> PricesOf(ItemInfo item, Dish dish) =>
        dish.Sizes.Select(s => new { s.SizeId, name = s.Name is null ? item.Name : $"{item.Name}, {s.Name}", s.Price });

    private object Describe(ItemInfo item, Dish dish) => new
    {
        item.ItemId,
        item.Name,
        secondName = PlannedDish.SecondNameOf(item),
        group = _groups.Concat(_menu.Groups).First(g => g.GroupId == dish.GroupId).Name,
        dish.IsActive,
    };

    private void Read(IReadOnlyList<MenuRow> rows)
    {
        _lastCode = _items.Select(i => i.Code).Concat(rows.Select(r => r.Code?.Trim() ?? string.Empty)).Select(NumberOf).DefaultIfEmpty().Max();
        foreach (var dish in rows.GroupBy(KeyOf)) Read(dish.ToArray());
    }

    /// <summary>Rows with the same code are one dish, and without a code those with the same name. A row with neither stands for itself.</summary>
    private static (string?, string?, int) KeyOf(MenuRow row)
    {
        if (!MenuCells.IsEmpty(row, MenuColumn.Code)) return (row.Code!.Trim(), null, 0);
        return MenuCells.IsEmpty(row, MenuColumn.Name) ? (null, null, row.Number) : (null, row.Name!.Trim().ToUpperInvariant(), 0);
    }

    private void Read(MenuRow[] rows)
    {
        var first = rows[0];
        var code = _cells.Text(first, MenuColumn.Code);
        var name = _cells.Shared(rows, MenuColumn.Name);
        var before = Find(first, code, name);
        if (before is not null && !_seen.TryAdd(before.ItemId, first))
        {
            _cells.Add(first, MenuColumn.Name, MenuProblemKind.Repeated, _seen[before.ItemId]);
            return;
        }

        var dishBefore = before is null ? null : _dishes.GetValueOrDefault(before.ItemId);
        if (before is null && name is null && rows.All(r => MenuCells.IsEmpty(r, MenuColumn.Name))) _cells.Add(first, MenuColumn.Name, MenuProblemKind.Missing);
        var group = FindGroup(rows, dishBefore);
        var secondName = _cells.Shared(rows, MenuColumn.SecondName);
        var category = FindTaxCategory(rows, before);
        var includesTax = _cells.SharedAnswer(rows, MenuColumn.IncludesTax);
        var isActive = _cells.SharedAnswer(rows, MenuColumn.IsActive);
        var sizes = ReadSizes(rows, dishBefore?.Sizes ?? []);
        if (group is null || (before is null && (name is null || category is null))) return;

        var itemId = before?.ItemId ?? Guid.CreateVersion7();
        var item = before ?? new ItemInfo(itemId, code ?? NextCode(), name!, "piece", category!, 0, false, false, new Dictionary<string, string>());
        item = item with
        {

            // Whoever finds a dish by its name does not want to change that name.
            Name = code is null ? item.Name : name ?? item.Name,
            TaxCategory = category ?? item.TaxCategory,
            IncludesTax = includesTax ?? item.IncludesTax,
            Attributes = secondName is null ? item.Attributes : new Dictionary<string, string>(item.Attributes) { [ItemAttributes.SecondName] = secondName },

            // The engine treats a price below that of the item as a discount, so the item has the lowest of all sizes.
            Price = sizes.Min(s => s.Price),
        };
        var position = dishBefore is { } old && old.GroupId == group.GroupId ? old.Position : NextPosition(group.GroupId);
        _planned.Add(new PlannedDish(item, before, new Dish(itemId, group.GroupId, position, isActive ?? dishBefore?.IsActive ?? true, sizes), dishBefore));
    }

    private ItemInfo? Find(MenuRow row, string? code, string? name)
    {
        if (code is not null) return _byCode.GetValueOrDefault(code);
        if (name is null) return null;
        var found = _byName[name].ToArray();
        if (found.Length > 1) _cells.Add(row, MenuColumn.Code, MenuProblemKind.Ambiguous);
        return found.FirstOrDefault();
    }

    private MenuGroup? FindGroup(MenuRow[] rows, Dish? before)
    {
        var name = _cells.Shared(rows, MenuColumn.Category);
        var secondName = _cells.Shared(rows, MenuColumn.CategorySecondName);
        var current = before is null ? null : _menu.Groups.First(g => g.GroupId == before.GroupId);
        if (name is null)
        {
            if (current is null && rows.All(r => MenuCells.IsEmpty(r, MenuColumn.Category))) _cells.Add(rows[0], MenuColumn.Category, MenuProblemKind.Missing);
            return current;
        }

        if (_named.TryGetValue(name, out var known))
        {
            if (secondName is null || secondName == known.SecondName) return known.Group;
            if (known.SecondName is null) return Remember(name, known.Group, secondName, rows[0]);
            _cells.Add(rows[0], MenuColumn.CategorySecondName, MenuProblemKind.Differs, known.Row);
            return known.Group;
        }

        // A hidden one stays hidden. Its dishes come from there when the whole menu was exported.
        var same = _menu.Groups.Where(g => Names.AreSame(g.Name, name)).ToArray();
        var found = same.FirstOrDefault(g => g == current) ?? same.FirstOrDefault(g => g.IsActive) ?? same.FirstOrDefault();
        if (found is not null) return Remember(name, found, secondName, rows[0]);
        _addedGroups++;
        var position = _menu.Groups.Select(g => g.Position).DefaultIfEmpty().Max() + _addedGroups;
        var added = new MenuGroup(Guid.CreateVersion7(), name, position, true) { SecondName = secondName, Color = NextColor() };
        _groups.Add(added);
        return Remember(name, added, secondName, rows[0]);
    }

    /// <summary>All dishes of a part of the menu say the same about it.</summary>
    private MenuGroup Remember(string name, MenuGroup group, string? secondName, MenuRow row)
    {
        var next = secondName is null ? group : group with { SecondName = secondName };
        _named[name] = (next, row, secondName);
        if (next == group) return group;
        _groups.RemoveAll(g => g.GroupId == group.GroupId);
        _groups.Add(next);
        return next;
    }

    /// <summary>The colour that the fewest parts of the menu have, so that people tell them apart.</summary>
    private GroupColor NextColor()
    {
        var used = _menu.Groups.Concat(_groups).Where(g => g.IsActive).Select(g => g.Color).ToArray();
        return Enum.GetValues<GroupColor>().MinBy(color => used.Count(c => c == color));
    }

    private string? FindTaxCategory(MenuRow[] rows, ItemInfo? before)
    {
        if (_cells.Shared(rows, MenuColumn.TaxCategory) is not { } name)
        {
            if (before is null && _taxCategories.Count == 0) _cells.Add(rows[0], MenuColumn.TaxCategory, MenuProblemKind.Missing);
            return before is null && _taxCategories is [var usual, ..] ? usual : null;
        }

        var found = _taxCategories.FirstOrDefault(c => Names.AreSame(c, name));
        if (found is null) _cells.Add(rows.First(r => !MenuCells.IsEmpty(r, MenuColumn.TaxCategory)), MenuColumn.TaxCategory, MenuProblemKind.Unknown);
        return found;
    }

    /// <summary>The sizes of a dish with what the rows say about them. A size that no row names stays.</summary>
    private List<DishSize> ReadSizes(MenuRow[] rows, IReadOnlyList<DishSize> before)
    {
        var sizes = before.ToList();
        var seen = new Dictionary<string, MenuRow>(StringComparer.OrdinalIgnoreCase);
        var needsName = rows.Length > 1 || before.Any(s => s.Name is not null);
        foreach (var row in rows)
        {
            var name = _cells.Text(row, MenuColumn.Size);
            var price = _cells.Price(row);
            if (name is null && needsName && MenuCells.IsEmpty(row, MenuColumn.Size)) _cells.Add(row, MenuColumn.Size, MenuProblemKind.Missing);
            if (name is not null && !seen.TryAdd(name, row)) _cells.Add(row, MenuColumn.Size, MenuProblemKind.Repeated, seen[name]);
            var at = sizes.FindIndex(s => s.Name is null ? name is null : name is not null && Names.AreSame(s.Name, name));
            if (at < 0 && price is null && MenuCells.IsEmpty(row, MenuColumn.Price)) _cells.Add(row, MenuColumn.Price, MenuProblemKind.Missing);
            if (at >= 0) sizes[at] = sizes[at] with { Price = price ?? sizes[at].Price };
            else sizes.Add(new DishSize(Guid.CreateVersion7(), name, price ?? 0));
        }

        // A dish that gets sizes with names has none without one any more.
        if (sizes.Any(s => s.Name is not null)) sizes.RemoveAll(s => s.Name is null);
        return sizes;
    }

    private int NextPosition(Guid groupId) =>
        _menu.Dishes.Concat(_planned.Select(d => d.Dish)).Where(d => d.GroupId == groupId).Select(d => d.Position).DefaultIfEmpty().Max() + 1;

    private string NextCode() => $"{++_lastCode}";

    /// <summary>Codes such as "17" go on. Whatever else is a code, such as a barcode, does not count.</summary>
    private static int NumberOf(string code) => code.Length is > 0 and <= 6 && code.All(char.IsAsciiDigit) ? int.Parse(code, System.Globalization.CultureInfo.InvariantCulture) : 0;
}
