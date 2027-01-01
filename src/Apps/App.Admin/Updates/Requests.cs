namespace App.Admin.Updates;

/// <summary>Offers a version.</summary>
/// <param name="Release">The version, with the name of its program in front if it is not the first one.</param>
/// <param name="ToEveryone">Whether all sites get it.</param>
/// <param name="Sites">The sites that get it before the others.</param>
internal sealed record NewOffer(string Release, bool ToEveryone, IReadOnlyList<Guid> Sites);

/// <summary>Names a version.</summary>
/// <param name="Release">The version.</param>
internal sealed record OneRelease(string Release);

/// <summary>A version that can be offered.</summary>
/// <param name="Release">What names it in a question.</param>
/// <param name="Program">The program.</param>
/// <param name="Version">Its version.</param>
/// <param name="ToEveryone">Whether all sites get it.</param>
/// <param name="Sites">The sites that get it before the others.</param>
internal sealed record UpdateAnswer(string Release, string Program, string Version, bool ToEveryone, IReadOnlyList<Guid> Sites);
