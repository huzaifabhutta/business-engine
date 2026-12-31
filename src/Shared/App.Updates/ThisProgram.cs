namespace App.Updates;

/// <summary>
/// The names of this program. Each edition has its own, so that two of them can be on one computer. The build writes the other part of this class
/// from the folder of the edition (Editions.props).
/// </summary>
public static partial class ThisProgram
{
    /// <summary>The name of the first edition. Packages from before there were others do not name theirs.</summary>
    public const string First = "BusinessEngine";

    /// <summary>What people read, and the name of the service.</summary>
    public static string Product => EditionProduct;

    /// <summary>The name of files and folders.</summary>
    public static string Name => EditionProgram;

    /// <summary>The port for this computer. The others follow from it (App.Site: SharedAddress).</summary>
    public static int Port => EditionPort;

    /// <summary>Where the records are, unless somebody names another folder.</summary>
    public static string DataFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), Name);
}
