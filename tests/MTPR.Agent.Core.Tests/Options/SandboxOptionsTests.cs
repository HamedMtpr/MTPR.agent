using MTPR.Agent.Core.Models.Security;
using MTPR.Agent.Core.Options;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Options;

public sealed class SandboxOptionsTests : UnitTest
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "sandbox-workspace");

    [Fact]
    public void Constructor_Should_UseTheDefaults_When_OnlyTheWorkspaceIsGiven()
    {
        var actual = new SandboxOptions(root);

        actual.WorkspaceRoot.Should().Be(Path.GetFullPath(root));
        actual.AllowedExecutables.Should().Equal("dotnet", "git");
        actual.InheritedVariables.Should().Equal(SandboxOptions.DefaultInheritedVariables);
        actual.Variables.Should().BeEmpty();
        actual.Timeout.Should().Be(TimeSpan.FromMinutes(5));
        actual.MaxOutputCharacters.Should().Be(SandboxOptions.DefaultMaxOutputCharacters);
        actual.Launcher.Should().BeNull();
    }

    [Fact]
    public void Constructor_Should_KeepTheGivenValues()
    {
        var launcher = new SandboxLauncher("wrap", ["--dir", SandboxLauncher.WorkspacePlaceholder]);
        var variables = new Dictionary<string, string> { ["DOTNET_NOLOGO"] = "1" };

        var actual = new SandboxOptions(root, ["dotnet"], ["PATH"], variables, TimeSpan.FromSeconds(30), 1_000, launcher);

        actual.AllowedExecutables.Should().Equal("dotnet");
        actual.InheritedVariables.Should().Equal("PATH");
        actual.Variables.Should().BeSameAs(variables);
        actual.Timeout.Should().Be(TimeSpan.FromSeconds(30));
        actual.MaxOutputCharacters.Should().Be(1_000);
        actual.Launcher.Should().BeSameAs(launcher);
    }

    [Fact]
    public void Constructor_Should_Throw_When_AValueIsNotUsable()
    {
        var blankRoot = () => new SandboxOptions(" ");
        var blankExecutable = () => new SandboxOptions(root, allowedExecutables: ["dotnet", " "]);
        var blankVariable = () => new SandboxOptions(root, inheritedVariables: [""]);
        var noTime = () => new SandboxOptions(root, timeout: TimeSpan.Zero);
        var endlessTime = () => new SandboxOptions(root, timeout: TimeSpan.FromDays(60));
        var noOutput = () => new SandboxOptions(root, maxOutputCharacters: 0);

        blankRoot.Should().Throw<ArgumentException>();
        blankExecutable.Should().Throw<ArgumentException>();
        blankVariable.Should().Throw<ArgumentException>();
        noTime.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("timeout");
        endlessTime.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("timeout");
        noOutput.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData("dotnet", true)]
    [InlineData("DOTNET", true)]
    [InlineData("git", true)]
    [InlineData("powershell", false)]
    [InlineData("dotnet.exe", false)]
    public void AllowsExecutable_Should_CompareTheNameWithTheList(string fileName, bool expected)
    {
        new SandboxOptions(root).AllowsExecutable(fileName).Should().Be(expected);
    }

    [Fact]
    public void AllowsDirectory_Should_AcceptTheWorkspaceAndWhatLiesBelowIt()
    {
        var options = new SandboxOptions(root);

        options.AllowsDirectory(root).Should().BeTrue();
        options.AllowsDirectory(Path.Combine(root, "src", "App")).Should().BeTrue();
        options.AllowsDirectory(Path.GetTempPath()).Should().BeFalse();
        options.AllowsDirectory(root + "-other").Should().BeFalse();
    }

    [Theory]
    [InlineData("PATH", true)]
    [InlineData("Path", true)]
    [InlineData("DOTNET_ROOT", true)]
    [InlineData("dotnet_cli_home", true)]
    [InlineData("LC_ALL", true)]
    [InlineData("ProgramFiles(x86)", true)]
    [InlineData("MSBuildSDKsPath", true)]
    [InlineData("GITHUB_TOKEN", false)]
    [InlineData("OPENAI_API_KEY", false)]
    [InlineData("PATHS", false)]
    [InlineData("MY_DOTNET_SECRET", false)]
    public void Inherits_Should_CompareTheNameWithTheList(string name, bool expected)
    {
        new SandboxOptions(root).Inherits(name).Should().Be(expected);
    }

    [Fact]
    public void Members_Should_Throw_When_TheArgumentIsNull()
    {
        var options = new SandboxOptions(root);
        var executable = () => options.AllowsExecutable(null!);
        var directory = () => options.AllowsDirectory(null!);
        var variable = () => options.Inherits(null!);

        executable.Should().Throw<ArgumentNullException>();
        directory.Should().Throw<ArgumentNullException>();
        variable.Should().Throw<ArgumentNullException>();
    }
}
