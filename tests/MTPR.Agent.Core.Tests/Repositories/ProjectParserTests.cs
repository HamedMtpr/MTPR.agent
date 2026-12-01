using MTPR.Agent.Core.Parsers;

namespace MTPR.Agent.Core.Tests.Repositories;

public sealed class ProjectParserTests : RepositoryTestBase
{
    [Fact]
    public async Task ParseAsync_Should_IgnoreConditionalCompileRemoves()
    {
        WriteFile("Conditional.csproj", """
            <Project>
              <ItemGroup Condition="'$(Configuration)' == 'Release'">
                <Compile Remove="Release.cs" />
              </ItemGroup>
              <ItemGroup>
                <Compile Remove="Conditional.cs" Condition="'$(Configuration)' == 'Release'" />
                <Compile Remove="Always.cs" />
              </ItemGroup>
            </Project>
            """);

        var actual = await new ProjectParser().ParseAsync(Root, "Conditional.csproj", TestContext.Current.CancellationToken);

        actual.CompileRemoves.Should().Equal("Always.cs");
    }

    [Fact]
    public async Task ParseAsync_Should_ReadMetadataAndReferences()
    {
        WriteFile(
            "src/A/A.csproj",
            """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFrameworks>net10.0; net8.0</TargetFrameworks>
                <OutputType>Exe</OutputType>
              </PropertyGroup>
              <ItemGroup>
                <PackageReference Include="Serilog" Version="4.0.0" />
                <PackageReference Include="Central" />
                <ProjectReference Include="..\B\B.csproj" />
              </ItemGroup>
            </Project>
            """);

        var actual = await new ProjectParser().ParseAsync(
            Root,
            "src/A/A.csproj",
            TestContext.Current.CancellationToken);

        actual.Name.Should().Be("A");
        actual.TargetFrameworks.Should().Equal("net10.0", "net8.0");
        actual.OutputType.Should().Be("Exe");
        actual.IsTestProject.Should().BeFalse();
        actual.PackageReferences.Select(package => package.Version).Should().Equal("4.0.0", null);
        actual.ProjectReferences.Should().Equal("src/B/B.csproj");
    }

    [Fact]
    public async Task ParseAsync_Should_ReadCompileRemovePatterns()
    {
        WriteFile(
            "A.csproj",
            """
            <Project Sdk="Microsoft.NET.Sdk">
              <ItemGroup>
                <Compile Remove="Generated\**;Old.cs" />
                <Compile Include="Extra.cs" />
              </ItemGroup>
            </Project>
            """);

        var actual = await new ProjectParser().ParseAsync(Root, "A.csproj", TestContext.Current.CancellationToken);

        actual.CompileRemoves.Should().Equal("Generated/**", "Old.cs");
    }

    [Fact]
    public async Task ParseAsync_Should_UseDefaults_When_PropertiesAreMissing()
    {
        WriteFile("A.csproj", "<Project />");

        var actual = await new ProjectParser().ParseAsync(Root, "A.csproj", TestContext.Current.CancellationToken);

        actual.TargetFrameworks.Should().BeEmpty();
        actual.OutputType.Should().Be("Library");
    }

    [Fact]
    public async Task ParseAsync_Should_UseSingleTargetFramework_When_PluralIsMissing()
    {
        WriteFile("S.csproj", "<Project><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>");

        var actual = await new ProjectParser().ParseAsync(Root, "S.csproj", TestContext.Current.CancellationToken);

        actual.TargetFrameworks.Should().Equal("net10.0");
    }

    [Theory]
    [InlineData("<PropertyGroup><IsTestProject>true</IsTestProject></PropertyGroup>")]
    [InlineData("<ItemGroup><PackageReference Include=\"xunit.v3\" /></ItemGroup>")]
    public async Task ParseAsync_Should_DetectTestProject(string body)
    {
        WriteFile("T.csproj", $"<Project>{body}</Project>");

        var actual = await new ProjectParser().ParseAsync(Root, "T.csproj", TestContext.Current.CancellationToken);

        actual.IsTestProject.Should().BeTrue();
    }
}
