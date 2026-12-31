using Engine.Contracts.Modules;

namespace App.Shipped;

/// <summary>The build writes the other part of this class from the folders of the kinds (Editions.props).</summary>
internal static partial class KindList
{
    /// <summary>The kinds of business in this program.</summary>
    public static IReadOnlyList<Kind> Read()
    {
        var kinds = new List<Kind>();
        AddKinds(kinds);
        return kinds;
    }

    /// <summary>The parts that several kinds of business can have.</summary>
    public static IReadOnlyList<IModule> ReadFeatures()
    {
        var features = new List<IModule>();
        AddFeatures(features);
        return features;
    }

    static partial void AddKinds(List<Kind> kinds);

    static partial void AddFeatures(List<IModule> features);
}
