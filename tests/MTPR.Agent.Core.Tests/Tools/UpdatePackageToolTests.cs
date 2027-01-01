using System.Text;
using System.Text.Json;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Scanners;
using MTPR.Agent.Core.Tests.Repositories;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tools;

namespace MTPR.Agent.Core.Tests.Tools;

public sealed class UpdatePackageToolTests : RepositoryTestBase
{
    private readonly CodingSession session = new();
    private readonly RecordingApprovalService approval = new();

    [Fact]
    public async Task ExecuteAsync_Should_ChangeTheVersion_AndRecordTheUpgrade()
    {
        WriteFile("src/App/App.csproj", project("""<PackageReference Include="Serilog" Version="3.1.1" />""", """<PackageReference Include="Polly" Version="8.2.0" />"""));

        var actual = await execute("""{ "name": "Serilog", "version": "4.0.0" }""");

        actual.Status.Should().Be(ToolStatus.Succeeded);
        actual.Content.Should().Be(
            "Changed package 'Serilog' from 3.1.1 to 4.0.0 in src/App/App.csproj."
            + " Build and run the tests to see whether the code works with the new version.");
        read("src/App/App.csproj").Should().Be(
            project("""<PackageReference Include="Serilog" Version="4.0.0" />""", """<PackageReference Include="Polly" Version="8.2.0" />"""));
        session.PackageUpgrades.Should().Equal(new PackageUpgrade("Serilog", "3.1.1", "4.0.0"));
        approval.Requests.Should().Equal(("update_package", "Change package 'Serilog' from 3.1.1 to 4.0.0 in src/App/App.csproj."));
    }

    [Fact]
    public async Task ExecuteAsync_Should_KeepTheFormOfTheFile()
    {
        var content = project("""<PackageReference Include="Serilog" Version="3.1.1" />""").ReplaceLineEndings("\r\n");
        File.WriteAllBytes(PathOf("App.csproj"), [.. Encoding.UTF8.Preamble, .. Encoding.UTF8.GetBytes(content)]);

        await execute("""{ "name": "Serilog", "version": "4.0.0" }""");

        File.ReadAllBytes(PathOf("App.csproj")).Should().Equal(
            [.. Encoding.UTF8.Preamble, .. Encoding.UTF8.GetBytes(content.Replace("3.1.1", "4.0.0", StringComparison.Ordinal))]);
    }

    [Fact]
    public async Task ExecuteAsync_Should_ChangeEveryPlaceThatDefinesTheVersion()
    {
        WriteFile("Directory.Packages.props", project("""<PackageVersion Include="Serilog" Version="3.1.1" />"""));
        WriteFile(
            "src/App/App.csproj",
            project(
                """<PackageReference Include="Serilog" />""",
                """<PackageReference Include="serilog" VersionOverride="3.0.0" Condition="'$(Old)' == 'true'" />""",
                """<PackageReference Include="Serilog"><Version>3.1.1</Version></PackageReference>"""));
        WriteFile("src/Lib/Lib.csproj", project("""<PackageReference Include="Serilog" Version="4.0.0" />"""));

        var actual = await execute("""{ "name": "SERILOG", "version": " 4.0.0 " }""");

        actual.Content.Should().StartWith("Changed package 'Serilog' from 3.1.1, 3.0.0 to 4.0.0 in Directory.Packages.props, src/App/App.csproj.");
        read("Directory.Packages.props").Should().Be(project("""<PackageVersion Include="Serilog" Version="4.0.0" />"""));
        read("src/App/App.csproj").Should().Be(
            project(
                """<PackageReference Include="Serilog" />""",
                """<PackageReference Include="serilog" VersionOverride="4.0.0" Condition="'$(Old)' == 'true'" />""",
                """<PackageReference Include="Serilog"><Version>4.0.0</Version></PackageReference>"""));
        session.PackageUpgrades.Should().Equal(new PackageUpgrade("Serilog", "3.1.1", "4.0.0"), new PackageUpgrade("Serilog", "3.0.0", "4.0.0"));
        approval.Requests.Should().ContainSingle();
    }

    [Fact]
    public async Task ExecuteAsync_Should_ShowTheDifferenceOfEveryFile()
    {
        var before = project("""<PackageReference Include="Serilog" Version="3.1.1" />""");
        var after = project("""<PackageReference Include="Serilog" Version="4.0.0" />""");
        WriteFile("src/App/App.csproj", before);
        WriteFile("src/Lib/Lib.csproj", before);

        var actual = await execute("""{ "name": "Serilog", "version": "4.0.0" }""");

        actual.Changes.Should().Equal(
            FileChanges.Modified("src/App/App.csproj", before, after),
            FileChanges.Modified("src/Lib/Lib.csproj", before, after));
        approval.Changes.Should().ContainSingle().Which.Should().Equal(actual.Changes);
    }

    [Fact]
    public async Task ExecuteAsync_Should_ChangeNoFile_When_OneOfThemChangedWhileTheUserWasAsked()
    {
        var before = project("""<PackageReference Include="Serilog" Version="3.1.1" />""");
        WriteFile("src/App/App.csproj", before);
        WriteFile("src/Lib/Lib.csproj", before);
        approval.WhileWaiting = () => WriteFile("src/Lib/Lib.csproj", before + "<!-- mine -->");

        var actual = await execute("""{ "name": "Serilog", "version": "4.0.0" }""");

        actual.Should().BeEquivalentTo(FileChanges.Outdated(CreateCall("update_package", "{}"), "src/Lib/Lib.csproj"));
        read("src/App/App.csproj").Should().Be(before);
        read("src/Lib/Lib.csproj").Should().Be(before + "<!-- mine -->");
        session.PackageUpgrades.Should().BeEmpty();
    }

    [Theory]
    [InlineData("src/Lib")]
    [InlineData("src/Lib/")]
    [InlineData("./src//Lib")]
    public async Task ExecuteAsync_Should_ChangeOnlyTheFilesBelowThePath(string path)
    {
        WriteFile("src/App/App.csproj", project("""<PackageReference Include="Serilog" Version="3.1.1" />"""));
        WriteFile("src/Lib/Lib.csproj", project("""<PackageReference Include="Serilog" Version="3.1.1" />"""));

        var actual = await execute(JsonSerializer.Serialize(new { name = "Serilog", version = "4.0.0", path }));

        actual.Status.Should().Be(ToolStatus.Succeeded);
        read("src/App/App.csproj").Should().Contain("3.1.1");
        read("src/Lib/Lib.csproj").Should().Contain("4.0.0");
    }

    [Fact]
    public async Task ExecuteAsync_Should_FollowTheFileSystem_When_ThePathIsWrittenInAnotherCase()
    {
        const string otherCase = "SRC/lib";
        WriteFile("src/Lib/Lib.csproj", project("""<PackageReference Include="Serilog" Version="3.1.1" />"""));

        var actual = await execute(JsonSerializer.Serialize(new { name = "Serilog", version = "4.0.0", path = otherCase }));

        // Where the file system finds the directory by both names, the files below it are meant. Where it does not, no directory is.
        var isFound = Directory.Exists(PathOf(otherCase));
        actual.Status.Should().Be(isFound ? ToolStatus.Succeeded : ToolStatus.Failed);
        read("src/Lib/Lib.csproj").Should().Contain(isFound ? "4.0.0" : "3.1.1");
    }

    [Fact]
    public async Task ExecuteAsync_Should_ChangeTheProperty_When_ItHoldsTheVersion()
    {
        const string central =
            """
            <Project>
              <PropertyGroup>
                <SerilogVersion Condition="'$(SerilogVersion)' == ''">3.1.1</SerilogVersion>
              </PropertyGroup>
              <ItemGroup>
                <PackageVersion Include="Serilog" Version="$(SerilogVersion)" />
              </ItemGroup>
            </Project>
            """;
        WriteFile("Directory.Packages.props", central);
        WriteFile("src/App/App.csproj", project("""<PackageReference Include="Serilog" />"""));

        var actual = await execute("""{ "name": "Serilog", "version": "4.0.0" }""");

        actual.Status.Should().Be(ToolStatus.Succeeded);
        actual.Content.Should().Be(
            "Changed package 'Serilog' from 3.1.1 to 4.0.0 in Directory.Packages.props."
            + " Build and run the tests to see whether the code works with the new version.");
        read("Directory.Packages.props").Should().Be(central.Replace("3.1.1", "4.0.0", StringComparison.Ordinal));
        session.PackageUpgrades.Should().Equal(new PackageUpgrade("Serilog", "3.1.1", "4.0.0"));
        approval.Requests.Should().Equal(("update_package", "Change package 'Serilog' from 3.1.1 to 4.0.0 in Directory.Packages.props."));
    }

    [Fact]
    public async Task ExecuteAsync_Should_NameAndRecordEveryPackageThatSharesTheProperty()
    {
        WriteFile("Directory.Build.props", properties("<LoggingVersion>3.1.1</LoggingVersion>", "<PollyVersion>3.1.1</PollyVersion>"));
        WriteFile(
            "src/App/App.csproj",
            project(
                """<PackageReference Include="Serilog.Sinks.Console" Version="$(LoggingVersion)" />""",
                """<PackageReference Include="Serilog" Version="$(LoggingVersion)" />""",
                """<PackageReference Include="Polly" Version="$(PollyVersion)" />"""));
        WriteFile(
            "src/Lib/Lib.csproj",
            project(
                """<PackageReference Include="serilog" Version="$(loggingVersion)" />""",
                """<PackageReference Include="serilog.sinks.console" Version="$(LoggingVersion)" />""",
                """<PackageReference Include="Serilog.Sinks.File" Version="$(LoggingVersion)" />""",
                """<PackageReference Include="Moq" Version="3.1.1" />"""));

        var actual = await execute("""{ "name": "serilog", "version": "4.0.0" }""");

        const string summary =
            "package 'Serilog' from 3.1.1 to 4.0.0 in Directory.Build.props."
            + " The same property also holds the version of Serilog.Sinks.Console, Serilog.Sinks.File.";
        actual.Content.Should().StartWith($"Changed {summary} Build and run the tests");
        approval.Requests.Should().Equal(("update_package", $"Change {summary}"));
        actual.Changes.Should().ContainSingle();
        read("Directory.Build.props").Should().Be(properties("<LoggingVersion>4.0.0</LoggingVersion>", "<PollyVersion>3.1.1</PollyVersion>"));
        session.PackageUpgrades.Should().Equal(
            new PackageUpgrade("Serilog", "3.1.1", "4.0.0"),
            new PackageUpgrade("Serilog.Sinks.Console", "3.1.1", "4.0.0"),
            new PackageUpgrade("Serilog.Sinks.File", "3.1.1", "4.0.0"));
    }

    [Fact]
    public async Task ExecuteAsync_Should_ChangeThePropertyAndTheVersionsOfTheSameFile()
    {
        static string app(string held, string written) =>
            $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <ItemGroup>
                <PackageReference Include="Serilog" Version="{written}" Condition="'$(Old)' == 'true'" />
                <PackageReference Include="Serilog" Version="$(SerilogVersion)" Condition="'$(Old)' != 'true'" />
              </ItemGroup>
              <PropertyGroup>
                <SerilogVersion>{held}</SerilogVersion>
              </PropertyGroup>
            </Project>
            """;
        WriteFile("App.csproj", app("3.1.1", "2.12.0"));

        var actual = await execute("""{ "name": "Serilog", "version": "4.0.0-beta.1" }""");

        actual.Content.Should().StartWith("Changed package 'Serilog' from 2.12.0, 3.1.1 to 4.0.0-beta.1 in App.csproj. Build");
        read("App.csproj").Should().Be(app("4.0.0-beta.1", "4.0.0-beta.1"));
        session.PackageUpgrades.Should().Equal(
            new PackageUpgrade("Serilog", "2.12.0", "4.0.0-beta.1"),
            new PackageUpgrade("Serilog", "3.1.1", "4.0.0-beta.1"));
    }

    [Fact]
    public async Task ExecuteAsync_Should_ChangeTheProperty_When_ThePathIsTheFileThatSetsIt()
    {
        WriteFile("Directory.Build.props", properties("<SerilogVersion>3.1.1</SerilogVersion>"));
        WriteFile("src/App/App.csproj", project("""<PackageReference Include="Serilog" Version="$(SerilogVersion)" />"""));
        WriteFile("src/Lib/Lib.csproj", project("""<PackageReference Include="Serilog" Version="3.1.1" />"""));

        var actual = await execute("""{ "name": "Serilog", "version": "4.0.0", "path": "Directory.Build.props" }""");

        actual.Status.Should().Be(ToolStatus.Succeeded);
        read("Directory.Build.props").Should().Be(properties("<SerilogVersion>4.0.0</SerilogVersion>"));
        read("src/Lib/Lib.csproj").Should().Contain("3.1.1");
    }

    [Fact]
    public async Task ExecuteAsync_Should_ChangeTheProperty_When_ItHasTheNameOfAnItem()
    {
        // PackageVersion is also the version that a project gives to its own package. Packages that are released together share it.
        WriteFile("Directory.Build.props", properties("<PackageVersion>3.1.1</PackageVersion>"));
        WriteFile("src/App/App.csproj", project("""<PackageReference Include="Serilog" Version="$(PackageVersion)" />"""));

        var actual = await execute("""{ "name": "Serilog", "version": "4.0.0" }""");

        actual.Content.Should().StartWith("Changed package 'Serilog' from 3.1.1 to 4.0.0 in Directory.Build.props. Build");
        read("Directory.Build.props").Should().Be(properties("<PackageVersion>4.0.0</PackageVersion>"));
        session.PackageUpgrades.Should().Equal(new PackageUpgrade("Serilog", "3.1.1", "4.0.0"));
    }

    [Fact]
    public async Task ExecuteAsync_Should_ChangeOnlyThePropertyBelowThePath()
    {
        WriteFile("Directory.Build.props", properties("<SerilogVersion>3.1.1</SerilogVersion>"));
        WriteFile("src/Lib/Directory.Build.props", properties("<SerilogVersion>3.0.0</SerilogVersion>"));
        WriteFile("src/Lib/Lib.csproj", project("""<PackageReference Include="Serilog" Version="$(SerilogVersion)" />"""));

        var actual = await execute("""{ "name": "Serilog", "version": "4.0.0", "path": "src/Lib" }""");

        actual.Content.Should().StartWith("Changed package 'Serilog' from 3.0.0 to 4.0.0 in src/Lib/Directory.Build.props. Build");
        read("Directory.Build.props").Should().Contain("3.1.1");
        session.PackageUpgrades.Should().Equal(new PackageUpgrade("Serilog", "3.0.0", "4.0.0"));
    }

    [Fact]
    public async Task ExecuteAsync_Should_Fail_When_ThePathLeavesOutTheFileThatSetsTheProperty()
    {
        WriteFile("Directory.Build.props", properties("<SerilogVersion>3.1.1</SerilogVersion>"));
        WriteFile("src/App/App.csproj", project("""<PackageReference Include="Serilog" Version="$(SerilogVersion)" />"""));

        var actual = await execute("""{ "name": "serilog", "version": "4.0.0", "path": "src/App" }""");

        actual.Status.Should().Be(ToolStatus.Failed);
        actual.Content.Should().Be(
            "The version of 'Serilog' is the value of an MSBuild property: $(SerilogVersion) in src/App/App.csproj."
            + " It is set in Directory.Build.props, which the path leaves out. Repeat the call without the path.");
        read("Directory.Build.props").Should().Contain("3.1.1");
        approval.Requests.Should().BeEmpty();
        session.PackageUpgrades.Should().BeEmpty();
    }

    [Fact]
    public async Task ExecuteAsync_Should_Fail_When_ThePropertyAlreadyHasTheVersion()
    {
        WriteFile("App.csproj", project("""<PackageReference Include="Serilog" Version="$(SerilogVersion)" />"""));
        WriteFile("Directory.Build.props", properties("<SerilogVersion>4.0.0</SerilogVersion>"));

        var actual = await execute("""{ "name": "Serilog", "version": "4.0.0" }""");

        actual.Status.Should().Be(ToolStatus.Failed);
        actual.Content.Should().Be("Package 'Serilog' already has version 4.0.0.");
    }

    [Fact]
    public async Task ExecuteAsync_Should_LeaveAVersion_When_NoFileSetsItsProperty_AndSayIt()
    {
        WriteFile("src/App/App.csproj", project("""<PackageReference Include="Serilog" Version="$(SerilogVersion)" />"""));
        WriteFile("src/Lib/Lib.csproj", project("""<PackageReference Include="Serilog" Version="3.1.1" />"""));

        var actual = await execute("""{ "name": "Serilog", "version": "4.0.0" }""");

        actual.Status.Should().Be(ToolStatus.Succeeded);
        actual.Content.Should().Be(
            "Changed package 'Serilog' from 3.1.1 to 4.0.0 in src/Lib/Lib.csproj."
            + " The version in src/App/App.csproj is the value of an MSBuild property and was not changed."
            + " Build and run the tests to see whether the code works with the new version.");
        read("src/App/App.csproj").Should().Contain("$(SerilogVersion)");
    }

    [Fact]
    public async Task ExecuteAsync_Should_ChangeNothing_When_TheUserDenies()
    {
        WriteFile("App.csproj", project("""<PackageReference Include="Serilog" Version="3.1.1" />"""));
        var tool = new UpdatePackageTool(new RepositoryScanner(), PathPolicy, new StubApprovalService(false), session, Root);

        var actual = await tool.ExecuteAsync(CreateCall("update_package", """{ "name": "serilog", "version": "4.0.0" }"""), TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Denied);
        actual.Content.Should().Be("The user denied changing the version of 'Serilog'.");
        read("App.csproj").Should().Contain("3.1.1");
        session.PackageUpgrades.Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("Seri log")]
    [InlineData("-Serilog")]
    [InlineData("Serilog\" />")]
    public async Task ExecuteAsync_Should_Fail_When_TheNameIsNotAPackageIdentifier(string name)
    {
        var actual = await execute(JsonSerializer.Serialize(new { name, version = "4.0.0" }));

        actual.Status.Should().Be(ToolStatus.Failed);
        actual.Content.Should().Be($"'{name}' is not a package identifier.");
        approval.Requests.Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("latest")]
    [InlineData("$(SerilogVersion)")]
    [InlineData("4.0.0\" />")]
    [InlineData("1.2.3.4.5.6.7.8.9.10.11.12.13.14.15.16.17.18.19.20.21.22.23.24.25.26")]
    public async Task ExecuteAsync_Should_Fail_When_TheVersionIsNotAVersion(string version)
    {
        WriteFile("App.csproj", project("""<PackageReference Include="Serilog" Version="3.1.1" />"""));

        var actual = await execute(JsonSerializer.Serialize(new { name = "Serilog", version }));

        actual.Status.Should().Be(ToolStatus.Failed);
        actual.Content.Should().StartWith($"'{version}' is not a package version.");
        read("App.csproj").Should().Contain("3.1.1");
    }

    [Theory]
    [InlineData("4.0.0-beta.1+build")]
    [InlineData("[4.0,5.0)")]
    [InlineData("4.*")]
    [InlineData("*")]
    public async Task ExecuteAsync_Should_AcceptVersionsAndVersionRanges(string version)
    {
        WriteFile("App.csproj", project("""<PackageReference Include="Serilog" Version="3.1.1" />"""));

        var actual = await execute(JsonSerializer.Serialize(new { name = "Serilog", version }));

        actual.Status.Should().Be(ToolStatus.Succeeded);
        read("App.csproj").Should().Contain($"Version=\"{version}\"");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Fail_When_NoFileDefinesAVersionOfThePackage()
    {
        WriteFile("App.csproj", project("""<PackageReference Include="Serilog" />""", """<PackageReference Include="Polly" Version="8.2.0" />"""));

        var actual = await execute("""{ "name": "Serilog", "version": "4.0.0" }""");

        actual.Status.Should().Be(ToolStatus.Failed);
        actual.Content.Should().Be(
            "No file defines a version of package 'Serilog' here. list_packages shows the packages and the files that define their versions.");
        approval.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task ExecuteAsync_Should_NameTheFilesThatCannotBeRead_When_NoFileDefinesAVersionOfThePackage()
    {
        WriteFile("Directory.Packages.props", "<Project><ItemGroup></Project>");

        var actual = await execute("""{ "name": "Serilog", "version": "4.0.0" }""");

        actual.Status.Should().Be(ToolStatus.Failed);
        actual.Content.Should().EndWith("define their versions. 1 file(s) could not be read: Directory.Packages.props.");
    }

    [Fact]
    public async Task ExecuteAsync_Should_NameOnlyTheUnreadableFilesBelowThePath()
    {
        WriteFile("Directory.Packages.props", "<Project><ItemGroup></Project>");
        WriteFile("src/Lib/Lib.csproj", "<Project><PropertyGroup></Project>");

        var actual = await execute("""{ "name": "Serilog", "version": "4.0.0", "path": "src" }""");

        actual.Content.Should().EndWith("define their versions. 1 file(s) could not be read: src/Lib/Lib.csproj.");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Fail_When_NoFileSetsThePropertyThatHoldsTheVersion()
    {
        WriteFile("App.csproj", project("""<PackageReference Include="Serilog" Version="$(SerilogVersion)" />"""));

        var actual = await execute("""{ "name": "Serilog", "version": "4.0.0" }""");

        actual.Status.Should().Be(ToolStatus.Failed);
        actual.Content.Should().Be(
            "The version of 'Serilog' is the value of an MSBuild property: $(SerilogVersion) in App.csproj. Change the value of the property with edit_file."
            + " When the task has to record the upgrade, write the present version there in plain text instead and repeat the call.");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Fail_When_ThePackageAlreadyHasTheVersion()
    {
        WriteFile("App.csproj", project("""<PackageReference Include="Serilog" Version="4.0.0" />"""));

        var actual = await execute("""{ "name": "Serilog", "version": "4.0.0" }""");

        actual.Status.Should().Be(ToolStatus.Failed);
        actual.Content.Should().Be("Package 'Serilog' already has version 4.0.0.");
        session.PackageUpgrades.Should().BeEmpty();
    }

    [Fact]
    public async Task ExecuteAsync_Should_ChangeNoFile_When_APlaceCannotBeChangedInPlace()
    {
        WriteFile("A.csproj", project("""<PackageReference Include="Serilog" Version="3.1.1" />"""));
        WriteFile(
            "B.csproj",
            project(
                """<PackageReference Include="Serilog" Version="3.1.1" Condition="'$(A)' == ''" />""",
                """<PackageReference Include="Serilog"><Version><![CDATA[3.1.1]]></Version></PackageReference>"""));

        var actual = await execute("""{ "name": "Serilog", "version": "4.0.0" }""");

        actual.Status.Should().Be(ToolStatus.Failed);
        actual.Content.Should().Be(
            "The version of 'Serilog' in 'B.csproj' is written in a form that cannot be changed in place. Change it with edit_file. No file was changed.");
        read("A.csproj").Should().Contain("3.1.1").And.NotContain("4.0.0");
        read("B.csproj").Should().NotContain("4.0.0");
        approval.Requests.Should().BeEmpty();
        session.PackageUpgrades.Should().BeEmpty();
    }

    [Fact]
    public async Task ExecuteAsync_Should_Throw_When_PathIsOutsideTheWorkspace()
    {
        var act = () => execute("""{ "name": "Serilog", "version": "4.0.0", "path": "../elsewhere" }""");

        await act.Should().ThrowAsync<PolicyViolationException>();
    }

    [Fact]
    public void Definition_Should_RequireTheNameAndTheVersion()
    {
        var definition = new UpdatePackageTool(new RepositoryScanner(), PathPolicy, approval, session, Root).Definition;

        definition.Name.Should().Be("update_package");
        definition.ParametersSchema.GetProperty("required").EnumerateArray().Select(name => name.GetString()).Should().Equal("name", "version");
    }

    private Task<ToolResult> execute(string arguments) =>
        new UpdatePackageTool(new RepositoryScanner(), PathPolicy, approval, session, Root)
            .ExecuteAsync(CreateCall("update_package", arguments), TestContext.Current.CancellationToken);

    private string read(string relative) => File.ReadAllText(PathOf(relative));

    private static string properties(params string[] elements) =>
        $"<Project>\n  <PropertyGroup>\n{string.Concat(elements.Select(element => $"    {element}\n"))}  </PropertyGroup>\n</Project>\n";

    private static string project(params string[] items) =>
        $"<Project Sdk=\"Microsoft.NET.Sdk\">\n  <ItemGroup>\n{string.Concat(items.Select(item => $"    {item}\n"))}  </ItemGroup>\n</Project>\n";
}
