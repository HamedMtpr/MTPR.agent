using System.Xml;
using MTPR.Agent.Core.Engineering;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Engineering;

public sealed class PackageCatalogTests : UnitTest
{
    private const string file = "src/App/App.csproj";

    [Theory]
    [InlineData("src/App/App.csproj", true)]
    [InlineData("src/App/App.FSPROJ", true)]
    [InlineData("src/App/App.vbproj", true)]
    [InlineData("Directory.Packages.props", true)]
    [InlineData("build/Common.Targets", true)]
    [InlineData("src/App/packages.config", false)]
    [InlineData("src/App/App.csproj.user", false)]
    [InlineData("props", false)]
    public void IsPackageFile_Should_RecognizeProjectsAndTheFilesThatTheyImport(string path, bool expected)
    {
        PackageCatalog.IsPackageFile(path).Should().Be(expected);
    }

    [Fact]
    public void Read_Should_ListThePackagesOfAProject_InTheOrderOfTheFile()
    {
        const string text =
            """
            <Project Sdk="Microsoft.NET.Sdk">
              <ItemGroup>
                <PackageReference Include="Serilog" Version="3.1.1" />
                <PackageReference Include=" Polly " Version=" 8.2.0 " PrivateAssets="all" />
                <PackageReference Include="Central.Package" />
                <PackageReference Include="Overridden" VersionOverride="2.0.0" />
                <PackageReference Update="Updated" Version="[1.0,2.0)" />
                <PackageReference Include="Older">
                  <PrivateAssets>all</PrivateAssets>
                  <Version>4.5.6</Version>
                </PackageReference>
                <PackageReference Include="ByProperty" Version="$(ByPropertyVersion)" />
              </ItemGroup>
            </Project>
            """;

        var actual = PackageCatalog.Read(file, text);

        actual.Select(declaration => $"{declaration.Name} {declaration.Version}").Should().Equal(
            "Serilog 3.1.1",
            "Polly 8.2.0",
            "Central.Package ",
            "Overridden 2.0.0",
            "Updated [1.0,2.0)",
            "Older 4.5.6",
            "ByProperty $(ByPropertyVersion)");
        actual.Should().OnlyContain(declaration => declaration.File == file && declaration.Element == "PackageReference");
        actual.Select(declaration => declaration.HasVersion).Should().Equal(true, true, false, true, true, true, true);
        actual.Select(declaration => declaration.UsesProperty).Should().Equal(false, false, false, false, false, false, true);
    }

    [Fact]
    public void Read_Should_ListCentralVersionsAndGlobalReferences()
    {
        const string text =
            """
            <Project>
              <ItemGroup>
                <PackageVersion Include="Serilog" Version="3.1.1" />
                <GlobalPackageReference Include="Analyzers" Version="1.2.3" />
              </ItemGroup>
            </Project>
            """;

        var actual = PackageCatalog.Read("Directory.Packages.props", text);

        actual.Select(declaration => $"{declaration.Element} {declaration.Name} {declaration.Version}").Should().Equal(
            "PackageVersion Serilog 3.1.1",
            "GlobalPackageReference Analyzers 1.2.3");
    }

    [Fact]
    public void Read_Should_ReadAProjectWithANamespace()
    {
        const string text =
            """
            <Project ToolsVersion="15.0" xmlns="http://schemas.microsoft.com/developer/msbuild/2003">
              <ItemGroup>
                <PackageReference Include="Serilog"><Version>3.1.1</Version></PackageReference>
              </ItemGroup>
            </Project>
            """;

        var actual = PackageCatalog.Read(file, text);

        actual.Select(declaration => $"{declaration.Name} {declaration.Version}").Should().Equal("Serilog 3.1.1");
    }

    [Fact]
    public void Read_Should_LeaveOutAReferenceWithoutAName_AndWhatIsNoReference()
    {
        const string text =
            """
            <Project>
              <ItemGroup>
                <PackageReference Version="1.0.0" />
                <PackageReference Include=" " Version="1.0.0" />
                <PackageReference Remove="Removed" />
                <ProjectReference Include="..\Lib\Lib.csproj" />
                <!-- <PackageReference Include="Commented" Version="1.0.0" /> -->
              </ItemGroup>
            </Project>
            """;

        PackageCatalog.Read(file, text).Should().BeEmpty();
    }

    [Fact]
    public void Read_Should_Throw_When_TheTextIsNotXml()
    {
        var act = () => PackageCatalog.Read(file, "<Project><ItemGroup></Project>");

        act.Should().Throw<XmlException>();
    }

    [Theory]
    [InlineData("""<PackageReference Include="Serilog" Version="3.1.1" />""", """<PackageReference Include="Serilog" Version="4.0.0" />""")]
    [InlineData("""<PackageReference Version="3.1.1" Include="Serilog" />""", """<PackageReference Version="4.0.0" Include="Serilog" />""")]
    [InlineData("""<PackageReference Include='Serilog' Version='3.1.1'/>""", """<PackageReference Include='Serilog' Version='4.0.0'/>""")]
    [InlineData("""<PackageReference Include="Serilog" Version = "3.1.1" />""", """<PackageReference Include="Serilog" Version = "4.0.0" />""")]
    [InlineData("""<PackageReference Include="Serilog" Version="" Condition="'$(A)' > '1'" />""", """<PackageReference Include="Serilog" Version="4.0.0" Condition="'$(A)' > '1'" />""")]
    [InlineData("""<PackageReference Include="Serilog" VersionOverride="3.1.1" />""", """<PackageReference Include="Serilog" VersionOverride="4.0.0" />""")]
    [InlineData("""<PackageVersion Include="Serilog" Version="3.1.1" />""", """<PackageVersion Include="Serilog" Version="4.0.0" />""")]
    [InlineData("""<PackageReference Include="Serilog"><Version>3.1.1</Version></PackageReference>""", """<PackageReference Include="Serilog"><Version>4.0.0</Version></PackageReference>""")]
    [InlineData("""<PackageReference Include="Serilog"><Version > 3.1.1 </Version></PackageReference>""", """<PackageReference Include="Serilog"><Version >4.0.0</Version></PackageReference>""")]
    public void SetVersion_Should_ChangeOnlyTheVersion(string element, string expected)
    {
        var text = $"<Project>\n  <ItemGroup>\n    <!-- Version=\"3.1.1\" -->\n    {element}\n  </ItemGroup>\n</Project>\n";
        var declaration = PackageCatalog.Read(file, text).Should().ContainSingle().Subject;

        var actual = PackageCatalog.SetVersion(text, declaration, "4.0.0");

        actual.Should().Be($"<Project>\n  <ItemGroup>\n    <!-- Version=\"3.1.1\" -->\n    {expected}\n  </ItemGroup>\n</Project>\n");
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    [InlineData("\r")]
    public void SetVersion_Should_FindThePlace_WithEveryKindOfLineEnding(string lineEnding)
    {
        var text = string.Join(
            lineEnding,
            "<Project>",
            "\t<ItemGroup>",
            "\t\t<PackageReference Include=\"Polly\" Version=\"8.2.0\" />",
            "\t\t<PackageReference",
            "\t\t\tInclude=\"Serilog\"",
            "\t\t\tVersion=\"3.1.1\" />",
            "\t\t<PackageReference Include=\"Older\">",
            "\t\t\t<Version>3.1.1</Version>",
            "\t\t</PackageReference>",
            "\t</ItemGroup>",
            "</Project>",
            string.Empty);
        var declarations = PackageCatalog.Read(file, text);

        var serilog = PackageCatalog.SetVersion(text, declarations[1], "4.0.0");
        var older = PackageCatalog.SetVersion(text, declarations[2], "4.0.0");

        serilog.Should().Be(text.Replace("Version=\"3.1.1\"", "Version=\"4.0.0\"", StringComparison.Ordinal));
        older.Should().Be(text.Replace("<Version>3.1.1</Version>", "<Version>4.0.0</Version>", StringComparison.Ordinal));
    }

    [Fact]
    public void SetVersion_Should_FindThePlace_AfterCharactersOutsideOfTheBasicPlane()
    {
        const string text = "<Project><!-- \U0001F600 نسخه --><ItemGroup><PackageReference Include=\"Serilog\" Version=\"3.1.1\" /></ItemGroup></Project>";
        var declaration = PackageCatalog.Read(file, text).Should().ContainSingle().Subject;

        var actual = PackageCatalog.SetVersion(text, declaration, "4.0.0");

        actual.Should().Be(text.Replace("3.1.1", "4.0.0", StringComparison.Ordinal));
    }

    [Fact]
    public void ReadProperties_Should_ListWhatTheFileSets_BeforeItsTargetsRun()
    {
        const string text =
            """
            <Project>
              <PropertyGroup>
                <SerilogVersion>3.1.1</SerilogVersion>
                <PollyVersion Condition="'$(PollyVersion)' == ''"> 8.2.0 </PollyVersion>
                <ClearedVersion />
              </PropertyGroup>
              <Choose>
                <When Condition="'$(UseNext)' == 'true'">
                  <PropertyGroup>
                    <SerilogVersion>$(NextVersion)</SerilogVersion>
                  </PropertyGroup>
                </When>
              </Choose>
              <ItemGroup>
                <PackageReference Include="Older"><Version>4.5.6</Version></PackageReference>
              </ItemGroup>
              <Target Name="Late">
                <PropertyGroup>
                  <SerilogVersion>9.9.9</SerilogVersion>
                </PropertyGroup>
              </Target>
            </Project>
            """;

        var actual = PackageCatalog.ReadProperties("Directory.Build.props", text);

        actual.Select(property => $"{property.Name}={property.Value}").Should().Equal(
            "SerilogVersion=3.1.1",
            "PollyVersion=8.2.0",
            "ClearedVersion=",
            "SerilogVersion=$(NextVersion)");
        actual.Should().OnlyContain(property => property.File == "Directory.Build.props");
        actual.Should().OnlyContain(property => text.Substring(property.Position, property.Name.Length) == property.Name);
    }

    [Fact]
    public void ReadProperties_Should_Throw_When_TheTextIsNotXml()
    {
        var act = () => PackageCatalog.ReadProperties(file, "<Project><PropertyGroup></Project>");

        act.Should().Throw<XmlException>();
    }

    [Theory]
    [InlineData("<SerilogVersion>3.1.1</SerilogVersion>", "<SerilogVersion>4.0.0</SerilogVersion>")]
    [InlineData("<SerilogVersion > 3.1.1 </SerilogVersion>", "<SerilogVersion >4.0.0</SerilogVersion>")]
    [InlineData("<Serilog-Version Condition=\"'$(A)' > '1'\">3.1.1</Serilog-Version>", "<Serilog-Version Condition=\"'$(A)' > '1'\">4.0.0</Serilog-Version>")]
    [InlineData("<SerilogVersion\n  Label='x'\n  Condition = \"$(A)\" >3.1.1</SerilogVersion>", "<SerilogVersion\n  Label='x'\n  Condition = \"$(A)\" >4.0.0</SerilogVersion>")]
    [InlineData("<Version Condition=\"'$(Version)' == ''\">3.1.1</Version>", "<Version Condition=\"'$(Version)' == ''\">4.0.0</Version>")]
    [InlineData("<PackageVersion>3.1.1</PackageVersion>", "<PackageVersion>4.0.0</PackageVersion>")]
    public void SetVersion_Should_ChangeOnlyTheValueOfAProperty(string element, string expected)
    {
        var text = $"<Project>\n  <PropertyGroup>\n    <!-- 3.1.1 -->\n    {element}\n  </PropertyGroup>\n</Project>\n";

        PackageCatalog.SetVersion(text, versionIn(text), "4.0.0").Should().Be(text.Replace(element, expected, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("<SerilogVersion><!-- pinned -->3.1.1</SerilogVersion>")]
    [InlineData("<SerilogVersion><![CDATA[3.1.1]]></SerilogVersion>")]
    public void SetVersion_Should_ReturnNull_When_TheValueOfAPropertyIsNotPlainText(string element)
    {
        var text = $"<Project><PropertyGroup>{element}</PropertyGroup></Project>";

        PackageCatalog.SetVersion(text, versionIn(text), "4.0.0").Should().BeNull();
    }

    [Theory]
    [InlineData("<Version><!-- pinned -->3.1.1</Version>")]
    [InlineData("<Version><![CDATA[3.1.1]]></Version>")]
    [InlineData("<Version Condition=\"'$(A)' == ''\">3.1.1</Version>")]
    public void SetVersion_Should_ReturnNull_When_TheVersionIsNotPlainText(string version)
    {
        var text = $"<Project><ItemGroup><PackageReference Include=\"Serilog\">{version}</PackageReference></ItemGroup></Project>";
        var declaration = PackageCatalog.Read(file, text).Should().ContainSingle().Subject;

        declaration.Version.Should().Be("3.1.1");
        PackageCatalog.SetVersion(text, declaration, "4.0.0").Should().BeNull();
    }

    // The one property of the text as the place of a version.
    private static PackageDeclaration versionIn(string text)
    {
        var property = PackageCatalog.ReadProperties(file, text).Should().ContainSingle().Subject;
        property.Value.Should().Be("3.1.1");

        return new(property.File, property.Name, "Serilog", property.Value, property.Position);
    }
}
