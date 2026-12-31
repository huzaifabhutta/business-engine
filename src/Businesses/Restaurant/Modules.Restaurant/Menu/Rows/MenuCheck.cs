namespace Modules.Restaurant.Menu.Rows;

/// <summary>What a menu file would change, or what is wrong with it.</summary>
/// <param name="Problems">Every wrong cell, in the order of the rows. As long as there is one, nothing can be imported.</param>
/// <param name="Added">How many dishes are new.</param>
/// <param name="Changed">How many dishes change.</param>
/// <param name="Unchanged">How many dishes are the same as before.</param>
/// <param name="AddedGroups">How many parts of the menu are new.</param>
public sealed record MenuCheck(IReadOnlyList<MenuProblem> Problems, int Added, int Changed, int Unchanged, int AddedGroups);
