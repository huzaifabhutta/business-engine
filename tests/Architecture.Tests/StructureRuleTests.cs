namespace Architecture.Tests;

public sealed class StructureRuleTests
{
    private const string Broken =
        """
        CREATE TABLE good (business_id {id} NOT NULL, amount BIGINT);
        --@ protect good
        CREATE TABLE waiter_tips (amount BIGINT);
        """;

    public static TheoryData<string> Files => [.. Repository.Files("src", "*.sql").Select(f => Path.GetRelativePath(Repository.Root, f)).Order()];

    [Theory]
    [MemberData(nameof(Files))]
    public void Every_table_belongs_to_a_business_and_has_a_protection_mark(string file)
    {
        var sql = Repository.Read(file);
        Assert.Empty(StructureRules.TablesWithoutBusiness(sql));
        Assert.Empty(StructureRules.TablesWithoutMark(sql));
    }

    [Theory]
    [MemberData(nameof(Files))]
    public void Engine_tables_have_no_word_that_belongs_to_one_business_type(string file)
    {
        if (file.Contains("Engine.", StringComparison.Ordinal)) Assert.Empty(ArchitectureRules.WordsIn([Repository.Read(file)]));
    }

    [Fact]
    public void A_broken_structure_file_is_caught_by_every_rule()
    {
        Assert.Equal(["waiter_tips"], StructureRules.TablesWithoutBusiness(Broken));
        Assert.Equal(["waiter_tips"], StructureRules.TablesWithoutMark(Broken));
        Assert.Equal(["waiter"], ArchitectureRules.WordsIn([Broken]));
    }
}
