using App.Updates.Programs;

namespace App.Updates.Tests;

public sealed class ProgramFolderTests
{
    [Fact]
    public void A_running_version_finds_out_that_another_one_is_used_by_now()
    {
        using var computer = new InstalledPrograms();
        computer.Install("1.0.0", "run");
        var own = ProgramFolder.Around(computer.Programs.FolderOf("1.0.0") + Path.DirectorySeparatorChar)!;
        Assert.Equal(Path.GetFullPath(computer.Programs.Path), own.Path);
        Assert.False(own.IsOutdated("1.0.0"));
        computer.Install("1.1.0", "run");
        computer.Programs.Write(new ProgramState("1.1.0"));
        Assert.True(own.IsOutdated("1.0.0"));
        Assert.False(own.IsOutdated("1.1.0"));
    }

    [Fact]
    public void A_program_that_was_not_installed_belongs_to_no_folder()
    {
        Assert.Null(ProgramFolder.Around(AppContext.BaseDirectory));
        Assert.Null(ProgramFolder.Around(Path.GetPathRoot(AppContext.BaseDirectory)!));
        Assert.False(new ProgramFolder(Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}")).IsOutdated("1.0.0"));
    }
}
