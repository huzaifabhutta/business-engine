namespace Architecture.Tests;

public sealed class ArchitectureRuleTests
{
    private static readonly AssemblyFacts Broken = AssemblyFacts.ReadAll("Engine.BrokenSample.dll").Single();

    public static TheoryData<string> EngineLibraries => Libraries("Engine.*.dll");

    public static TheoryData<string> OurLibraries => [.. Libraries("Engine.*.dll"), .. Libraries("Modules.*.dll")];

    public static TheoryData<string> PureLibraries => ["Engine.Core.dll", "Engine.Contracts.dll"];

    [Theory]
    [MemberData(nameof(OurLibraries))]
    [Trait("Requirement", "ARC-2")]
    [Trait("Requirement", "ARC-3")]
    public void Libraries_only_refer_to_what_they_may(string file) =>
        Assert.Empty(ArchitectureRules.ForbiddenReferences(Read(file)));

    [Theory]
    [MemberData(nameof(EngineLibraries))]
    [Trait("Requirement", "ARC-1")]
    public void Engine_libraries_are_given_the_time_and_new_ids(string file) =>
        Assert.Empty(ArchitectureRules.UsesOfClockOrRandom(Read(file)));

    [Theory]
    [MemberData(nameof(PureLibraries))]
    [Trait("Requirement", "ARC-1")]
    public void Rules_do_not_touch_the_outside_world(string file)
    {
        var library = Read(file);
        Assert.Empty(ArchitectureRules.UsesOfOutsideWorld(library));
        Assert.DoesNotContain(library.References, r => r.StartsWith("Engine.", StringComparison.Ordinal));
    }

    [Theory]
    [MemberData(nameof(PureLibraries))]
    [Trait("Requirement", "DAT-1")]
    public void Rules_never_use_approximate_numbers(string file) =>
        Assert.Empty(ArchitectureRules.ApproximateNumbers(Read(file)));

    [Theory]
    [MemberData(nameof(EngineLibraries))]
    [Trait("Requirement", "ARC-4")]
    public void Engine_has_no_word_that_belongs_to_one_business_type(string file) =>
        Assert.Empty(ArchitectureRules.DomainWordsIn(Read(file)));

    [Fact]
    public void Every_engine_and_module_project_is_checked()
    {
        var projects = Repository.Files("src", "*.csproj").Select(Path.GetFileNameWithoutExtension)
            .Where(p => p!.StartsWith("Engine.", StringComparison.Ordinal) || p.StartsWith("Modules.", StringComparison.Ordinal));
        Assert.Equal(projects.Order(), OurLibraries.Select(l => Path.GetFileNameWithoutExtension(l.Data)).Order());
    }

    [Fact]
    public void Broken_sample_is_caught_by_every_rule()
    {
        Assert.Equal(["Modules.BrokenSample"], ArchitectureRules.ForbiddenReferences(Broken));
        Assert.Equal(["System.DateTimeOffset.get_UtcNow", "System.Guid.NewGuid"], ArchitectureRules.UsesOfClockOrRandom(Broken).Order());
        Assert.Contains("System.IO.File", ArchitectureRules.UsesOfOutsideWorld(Broken));
        Assert.Equal(["Double"], ArchitectureRules.ApproximateNumbers(Broken));
        Assert.Equal(["kitchen", "waiter"], ArchitectureRules.DomainWordsIn(Broken).Order());
    }

    [Theory]
    [InlineData("KitchenTicket", "kitchen")]
    [InlineData("sent to kitchens", "kitchens")]
    [InlineData("_dishName", "dish")]
    [InlineData("OverriderList", null)]
    [InlineData("Publisher", null)]
    public void Domain_words_are_found_inside_names_but_not_inside_other_words(string text, string? expected) =>
        Assert.Equal(expected is null ? [] : [expected], ArchitectureRules.WordsIn([text]));

    private static AssemblyFacts Read(string file) => AssemblyFacts.Read(Path.Combine(AppContext.BaseDirectory, file));

    private static TheoryData<string> Libraries(string pattern) =>
        [.. Directory.EnumerateFiles(AppContext.BaseDirectory, pattern).Select(f => Path.GetFileName(f)).Where(f => !f.Contains("Sample", StringComparison.Ordinal))];
}
