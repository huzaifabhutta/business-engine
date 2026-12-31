namespace App.Updates.Tests;

public sealed class ThisProgramTests
{
    [Fact]
    public void The_program_with_all_kinds_has_the_names_that_are_already_installed_so_that_nothing_moves()
    {
        Assert.Equal(("Business Engine", "BusinessEngine", 5080), (ThisProgram.Product, ThisProgram.Name, ThisProgram.Port));
        Assert.Equal(ThisProgram.First, ThisProgram.Name);
        Assert.Equal("BusinessEngine", Path.GetFileName(ThisProgram.DataFolder));
        var folder = new Programs.ProgramFolder("programs");
        Assert.Equal(["Business Engine", "BusinessEngine"], new[] { folder.Launcher, folder.ProgramOf("1.0.0") }.Select(Path.GetFileNameWithoutExtension));
    }
}
