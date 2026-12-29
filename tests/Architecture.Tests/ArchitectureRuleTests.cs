namespace Architecture.Tests;

public sealed class ArchitectureRuleTests
{
    private static readonly AssemblyFacts Broken = AssemblyFacts.ReadAll("Engine.BrokenSample.dll").Single();

    public static TheoryData<string> EngineLibraries => Libraries("Engine.*.dll");

    public static TheoryData<string> OurLibraries => [.. Libraries("Engine.*.dll"), .. Libraries("Modules.*.dll"), .. Libraries("Connectors.*.dll")];

    public static TheoryData<string> PureLibraries => ["Engine.Core.dll", "Engine.Contracts.dll", "Engine.Runtime.dll"];

    [Theory]
    [MemberData(nameof(OurLibraries))]
    public void Libraries_only_refer_to_what_they_may(string file) =>
        Assert.Empty(ArchitectureRules.ForbiddenReferences(Read(file)));

    [Theory]
    [MemberData(nameof(EngineLibraries))]
    public void Engine_libraries_are_given_the_time_and_new_ids(string file) =>
        Assert.Empty(ArchitectureRules.UsesOfClockOrRandom(Read(file)));

    [Theory]
    [MemberData(nameof(PureLibraries))]
    public void Rules_do_not_touch_the_outside_world(string file)
    {
        var library = Read(file);
        Assert.Empty(ArchitectureRules.UsesOfOutsideWorld(library));
        Assert.Empty(ArchitectureRules.CreatesIds(library));
        var others = library.References.Where(r => r.StartsWith("Engine.", StringComparison.Ordinal));
        Assert.Equal(file == "Engine.Runtime.dll" ? ["Engine.Contracts", "Engine.Core"] : [], others.Order());
    }

    [Theory]
    [MemberData(nameof(PureLibraries))]
    public void Rules_never_use_approximate_numbers(string file) =>
        Assert.Empty(ArchitectureRules.ApproximateNumbers(Read(file)));

    [Theory]
    [MemberData(nameof(EngineLibraries))]
    public void Engine_has_no_word_that_belongs_to_one_business_type(string file) =>
        Assert.Empty(ArchitectureRules.DomainWordsIn(Read(file)));

    [Theory]
    [MemberData(nameof(OurLibraries))]
    public void No_module_is_loaded_from_a_file(string file) => Assert.Empty(ArchitectureRules.LoadsCode(Read(file)));

    [Fact]
    public void Every_engine_module_and_connector_project_is_checked()
    {
        var projects = Repository.Files("src", "*.csproj").Select(Path.GetFileNameWithoutExtension)
            .Where(p => p!.StartsWith("Engine.", StringComparison.Ordinal) || p.StartsWith("Modules.", StringComparison.Ordinal) || p.StartsWith("Connectors.", StringComparison.Ordinal));
        Assert.Equal(projects.Order(), OurLibraries.Select(l => Path.GetFileNameWithoutExtension(l.Data)).Order());
    }

    [Fact]
    public void Broken_sample_is_caught_by_every_rule()
    {
        Assert.Equal(["Modules.BrokenSample"], ArchitectureRules.ForbiddenReferences(Broken));
        Assert.Equal(["System.DateTimeOffset.get_UtcNow", "System.Guid.NewGuid"], ArchitectureRules.UsesOfClockOrRandom(Broken).Order());
        Assert.Equal(["System.Reflection.Assembly.LoadFrom"], ArchitectureRules.LoadsCode(Broken));
        Assert.Contains("System.IO.File", ArchitectureRules.UsesOfOutsideWorld(Broken));
        Assert.Equal(["Double"], ArchitectureRules.ApproximateNumbers(Broken));
        Assert.Equal(["kitchen", "waiter"], ArchitectureRules.DomainWordsIn(Broken).Order());
    }

    [Theory]
    [InlineData("KitchenList", "kitchen")]
    [InlineData("sent to kitchens", "kitchens")]
    [InlineData("_dishName", "dish")]
    [InlineData("ListWaitingTickets", "tickets")]
    [InlineData("OverriderList", null)]
    [InlineData("Publisher", null)]
    public void Domain_words_are_found_inside_names_but_not_inside_other_words(string text, string? expected) =>
        Assert.Equal(expected is null ? [] : [expected], ArchitectureRules.WordsIn([text]));

    private static AssemblyFacts Read(string file) => AssemblyFacts.Read(Path.Combine(AppContext.BaseDirectory, file));

    private static TheoryData<string> Libraries(string pattern) =>
        [.. Directory.EnumerateFiles(AppContext.BaseDirectory, pattern).Select(f => Path.GetFileName(f)).Where(f => !f.Contains("Sample", StringComparison.Ordinal))];
}
