using System.Xml.Linq;

using FluentAssertions;

namespace TranslatePccs.Tests;

public sealed class ProjectPackagingTests
{
    [Fact]
    public void AppProjectUsesWindowsGuiSubsystem()
    {
        var project = XDocument.Load(ProjectPath("src", "TranslatePccs.App", "TranslatePccs.App.csproj"));

        project.Descendants("OutputType").Single().Value.Should().Be("WinExe");
    }

    [Fact]
    public void PortablePublishProfileBuildsSelfContainedWindowsAppHost()
    {
        var profile = XDocument.Load(ProjectPath(
            "src",
            "TranslatePccs.App",
            "Properties",
            "PublishProfiles",
            "PortableWinX64.pubxml"));

        profile.Descendants("RuntimeIdentifier").Single().Value.Should().Be("win-x64");
        profile.Descendants("Configuration").Single().Value.Should().Be("Release");
        profile.Descendants("TargetFramework").Single().Value.Should().Be("net8.0-windows");
        profile.Descendants("SelfContained").Single().Value.Should().Be("true");
        profile.Descendants("UseAppHost").Single().Value.Should().Be("true");
        profile.Descendants("PublishSingleFile").Single().Value.Should().Be("false");
        profile.Descendants("PublishDir").Single().Value.Should().Contain("dist");
        profile.Descendants("PublishDir").Single().Value.Should().Contain("TranslatePccs-win-x64-portable");
    }

    [Fact]
    public void StartupBatchLaunchesWindowsExeInsteadOfDotnetConsoleHost()
    {
        var batch = File.ReadAllText(ProjectPath("start-translatepccs.bat"));

        batch.Should().Contain("APP_EXE");
        batch.Should().Contain("%APP_EXE%");
        batch.Should().NotContain("APP_DLL");
        batch.Should().NotContain("\"%DOTNET%\" \"%APP_DLL%\"");
    }

    [Fact]
    public void HiddenStartupScriptLaunchesExeWithoutConsoleHost()
    {
        var script = File.ReadAllText(ProjectPath("start-translatepccs.vbs"));

        script.Should().Contain("TranslatePccs.App.exe");
        script.Should().NotContain("cmd.exe");
        script.Should().NotContain("dotnet.exe");
        script.Should().NotContain("app.dll");
    }

    [Fact]
    public void PortablePublishBatchUsesCheckedInPublishProfile()
    {
        var batch = File.ReadAllText(ProjectPath("publish-portable.bat"));

        batch.Should().Contain(@"src\TranslatePccs.App\TranslatePccs.App.csproj");
        batch.Should().Contain("/p:PublishProfile=PortableWinX64");
        batch.Should().Contain(@"dist\TranslatePccs-win-x64-portable\TranslatePccs.App.exe");
        batch.Should().NotContain("TranslatePccs.App.dll");
    }

    [Theory]
    [InlineData("/.tools/")]
    [InlineData("/.tools8/")]
    [InlineData("/artifacts/")]
    [InlineData("/youtube-playwright-state.png")]
    [InlineData(".env")]
    [InlineData(".env.*")]
    [InlineData("*.key")]
    [InlineData("*.pem")]
    [InlineData("*.pfx")]
    public void RepositoryIgnoresSensitiveLocalPaths(string expectedRule)
    {
        var rules = File.ReadAllLines(ProjectPath(".gitignore"))
            .Select(line => line.Trim())
            .Where(line => line.Length > 0 && !line.StartsWith('#'));

        rules.Should().Contain(expectedRule);
    }

    [Theory]
    [InlineData("README.md")]
    [InlineData("docs/user-guide.md")]
    [InlineData("docs/configuration.md")]
    public void RepositoryContainsOperatorDocumentation(string relativePath)
    {
        File.Exists(ProjectPath(relativePath.Split('/'))).Should().BeTrue();
    }

    [Theory]
    [InlineData("docs/development.md")]
    [InlineData("docs/architecture.md")]
    [InlineData("docs/security-and-privacy.md")]
    [InlineData("docs/manual-test-checklist.md")]
    public void RepositoryContainsDeveloperAndSecurityDocumentation(string relativePath)
    {
        File.Exists(ProjectPath(relativePath.Split('/'))).Should().BeTrue();
    }

    private static string ProjectPath(params string[] parts) =>
        Path.Combine([FindRepositoryRoot(), .. parts]);

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "TranslatePccs.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Could not find repository root from test output directory.");
    }
}
