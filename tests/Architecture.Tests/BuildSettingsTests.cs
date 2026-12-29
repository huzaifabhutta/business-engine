using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Architecture.Tests;

public sealed class BuildSettingsTests
{
    private static readonly XDocument Settings = XDocument.Parse(Repository.Read("Directory.Build.props"));

    private static readonly string[] Projects =
        [.. Repository.Files("src", "*.csproj"), .. Repository.Files("tests", "*.csproj")];

    [Fact]
    public void Every_project_targets_dotnet_10()
    {
        Assert.Equal("net10.0", Setting("TargetFramework"));
        Assert.NotEmpty(Projects);
        Assert.All(Projects.Where(p => !IsWindowsApp(p)), p => Assert.DoesNotContain("<TargetFramework", File.ReadAllText(p)));
    }

    [Fact]
    public void Engine_projects_have_one_build_for_every_platform()
    {
        var engine = Projects.Where(p => Path.GetFileName(p).StartsWith("Engine.", StringComparison.Ordinal));
        Assert.All(engine, p => Assert.DoesNotMatch("Condition=|RuntimeIdentifier|DefineConstants|UseWPF", File.ReadAllText(p)));

        var sources = Repository.Files("src", "*.cs").Where(p => p.Contains($"{Path.DirectorySeparatorChar}Engine.", StringComparison.Ordinal));
        Assert.All(sources, p => Assert.DoesNotMatch(@"^\s*#if", File.ReadAllText(p)));
    }

    [Fact]
    public void Only_the_windows_app_uses_features_of_windows()
    {
        var others = Repository.Files("src", "*.cs").Where(p => !p.Contains($"{Path.DirectorySeparatorChar}App.Windows{Path.DirectorySeparatorChar}", StringComparison.Ordinal)).ToArray();
        Assert.NotEmpty(others);
        Assert.All(others, p => Assert.DoesNotMatch("ProtectedData|Microsoft\\.Win32|System\\.Windows|DllImport|LibraryImport", File.ReadAllText(p)));
        Assert.All(Projects.Where(p => !IsWindowsApp(p)), p => Assert.DoesNotContain("App.Windows.csproj", File.ReadAllText(p), StringComparison.Ordinal));
    }

    [Fact]
    public void Package_versions_are_exact_and_in_one_file()
    {
        var versions = XDocument.Parse(Repository.Read("Directory.Packages.props")).Descendants("PackageVersion").ToArray();
        Assert.NotEmpty(versions);
        Assert.All(versions, v => Assert.Matches(new Regex(@"^\[\d+\.\d+\.\d+\]$"), v.Attribute("Version")!.Value));
        Assert.All(Projects, p => Assert.DoesNotMatch("PackageReference[^>]*Version", File.ReadAllText(p)));
    }

    [Fact]
    public void Warnings_are_errors_and_null_checking_is_on()
    {
        Assert.Equal("true", Setting("TreatWarningsAsErrors"));
        Assert.Equal("enable", Setting("Nullable"));
        Assert.Equal("NU1900", Setting("WarningsNotAsErrors"));
        Assert.All(Projects, p => Assert.DoesNotMatch("NoWarn|TreatWarningsAsErrors|<Nullable>", File.ReadAllText(p)));
    }

    [Fact]
    public void Packages_are_checked_for_known_security_problems()
    {
        Assert.Equal("true", Setting("NuGetAudit"));
        Assert.Equal("all", Setting("NuGetAuditMode"));
        Assert.Equal("low", Setting("NuGetAuditLevel"));
    }

    private static string? Setting(string name) => Settings.Descendants(name).Single().Value;

    private static bool IsWindowsApp(string project) => Path.GetFileName(project) == "App.Windows.csproj";
}
