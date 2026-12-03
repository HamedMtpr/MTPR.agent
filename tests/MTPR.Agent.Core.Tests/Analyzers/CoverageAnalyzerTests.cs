using MTPR.Agent.Core.Analyzers;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Analyzers;

public sealed class CoverageAnalyzerTests : UnitTest
{
    [Fact]
    public async Task AnalyzeAsync_HandlesMissingNamesClassesAndInvalidNumbers()
    {
        var tempFile = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(tempFile,
                "<coverage line-rate=\"invalid\" lines-valid=\"invalid\"><packages><package /><package><classes><class /></classes></package></packages></coverage>",
                TestContext.Current.CancellationToken);

            var result = await new CoverageAnalyzer().AnalyzeAsync(tempFile, TestContext.Current.CancellationToken);

            result.Should().NotBeNull();
            result!.LineRate.Should().Be(0);
            result.LinesValid.Should().Be(0);
            result.Packages.Should().HaveCount(2);
            result.Packages[0].Classes.Should().BeEmpty();
            result.Packages[1].Classes.Should().ContainSingle();
            result.Packages[1].Classes[0].Filename.Should().BeEmpty();
        }
        finally
        {
            File.Delete(tempFile);
        }
    }
    [Fact]
    public async Task AnalyzeAsync_ParsesRatesIndependentlyOfCurrentCulture()
    {
        var tempFile = Path.GetTempFileName();
        var originalCulture = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            await File.WriteAllTextAsync(tempFile, "<coverage line-rate=\"0.85\" branch-rate=\"0.75\" />", TestContext.Current.CancellationToken);
            System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("fr-FR");

            var result = await new CoverageAnalyzer().AnalyzeAsync(tempFile, TestContext.Current.CancellationToken);

            result.Should().NotBeNull();
            result!.LineRate.Should().Be(0.85);
            result.BranchRate.Should().Be(0.75);
            result.Packages.Should().BeEmpty();
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = originalCulture;
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task AnalyzeAsync_WithWrongRoot_ReturnsNull()
    {
        var tempFile = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(tempFile, "<report />", TestContext.Current.CancellationToken);
            var result = await new CoverageAnalyzer().AnalyzeAsync(tempFile, TestContext.Current.CancellationToken);
            result.Should().BeNull();
        }
        finally
        {
            File.Delete(tempFile);
        }
    }
    [Fact]
    public async Task AnalyzeAsync_WithValidCoberturaReport_ParsesCoverageInfo()
    {
        var xml = @"<?xml version=""1.0""?>
<coverage line-rate=""0.85"" branch-rate=""0.75"" lines-covered=""170"" lines-valid=""200"" branches-covered=""30"" branches-valid=""40"">
  <packages>
    <package name=""MTPR.Agent.Core"" line-rate=""0.90"" branch-rate=""0.80"">
      <classes>
        <class name=""CodeReviewer"" filename=""src/CodeReviewer.cs"" line-rate=""1.0"" branch-rate=""1.0"">
        </class>
      </classes>
    </package>
  </packages>
</coverage>";

        var tempFile = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(tempFile, xml, TestContext.Current.CancellationToken);

            var sut = new CoverageAnalyzer();

            var coverage = await sut.AnalyzeAsync(tempFile, CancellationToken.None);

            coverage.Should().NotBeNull();
            coverage!.LineRate.Should().BeApproximately(0.85, 0.01);
            coverage.BranchRate.Should().BeApproximately(0.75, 0.01);
            coverage.LinesCovered.Should().Be(170);
            coverage.LinesValid.Should().Be(200);
            coverage.BranchesCovered.Should().Be(30);
            coverage.BranchesValid.Should().Be(40);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task AnalyzeAsync_ParsesPackageInformation()
    {
        var xml = @"<?xml version=""1.0""?>
<coverage line-rate=""0.85"" branch-rate=""0.75"" lines-covered=""170"" lines-valid=""200"" branches-covered=""30"" branches-valid=""40"">
  <packages>
    <package name=""MTPR.Agent.Core"" line-rate=""0.90"" branch-rate=""0.80"">
      <classes>
      </classes>
    </package>
    <package name=""MTPR.Agent.Tests"" line-rate=""1.0"" branch-rate=""1.0"">
      <classes>
      </classes>
    </package>
  </packages>
</coverage>";

        var tempFile = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(tempFile, xml, TestContext.Current.CancellationToken);

            var sut = new CoverageAnalyzer();

            var coverage = await sut.AnalyzeAsync(tempFile, CancellationToken.None);

            coverage.Should().NotBeNull();
            coverage!.Packages.Should().HaveCount(2);
            coverage.Packages[0].Name.Should().Be("MTPR.Agent.Core");
            coverage.Packages[0].LineRate.Should().BeApproximately(0.90, 0.01);
            coverage.Packages[1].Name.Should().Be("MTPR.Agent.Tests");
            coverage.Packages[1].LineRate.Should().BeApproximately(1.0, 0.01);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task AnalyzeAsync_ParsesClassInformation()
    {
        var xml = @"<?xml version=""1.0""?>
<coverage line-rate=""0.85"" branch-rate=""0.75"" lines-covered=""170"" lines-valid=""200"" branches-covered=""30"" branches-valid=""40"">
  <packages>
    <package name=""MTPR.Agent.Core"" line-rate=""0.90"" branch-rate=""0.80"">
      <classes>
        <class name=""CodeReviewer"" filename=""src/CodeReviewer.cs"" line-rate=""1.0"" branch-rate=""1.0"">
        </class>
        <class name=""CodingSession"" filename=""src/CodingSession.cs"" line-rate=""0.95"" branch-rate=""0.90"">
        </class>
      </classes>
    </package>
  </packages>
</coverage>";

        var tempFile = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(tempFile, xml, TestContext.Current.CancellationToken);

            var sut = new CoverageAnalyzer();

            var coverage = await sut.AnalyzeAsync(tempFile, CancellationToken.None);

            coverage.Should().NotBeNull();
            coverage!.Packages[0].Classes.Should().HaveCount(2);
            coverage.Packages[0].Classes[0].Name.Should().Be("CodeReviewer");
            coverage.Packages[0].Classes[0].Filename.Should().Be("src/CodeReviewer.cs");
            coverage.Packages[0].Classes[0].LineRate.Should().BeApproximately(1.0, 0.01);
            coverage.Packages[0].Classes[1].Name.Should().Be("CodingSession");
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task AnalyzeAsync_WithNonExistentFile_ReturnsNull()
    {
        var sut = new CoverageAnalyzer();

        var coverage = await sut.AnalyzeAsync("/nonexistent/file.xml", CancellationToken.None);

        coverage.Should().BeNull();
    }

    [Fact]
    public async Task AnalyzeAsync_WithInvalidXml_ReturnsNull()
    {
        var tempFile = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(tempFile, "invalid xml content", TestContext.Current.CancellationToken);

            var sut = new CoverageAnalyzer();

            var coverage = await sut.AnalyzeAsync(tempFile, CancellationToken.None);

            coverage.Should().BeNull();
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task AnalyzeAsync_WithMissingAttributes_UsesDefaultValues()
    {
        var xml = @"<?xml version=""1.0""?>
<coverage>
  <packages>
    <package name=""TestPackage"">
      <classes>
        <class name=""TestClass"" filename=""test.cs"">
        </class>
      </classes>
    </package>
  </packages>
</coverage>";

        var tempFile = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(tempFile, xml, TestContext.Current.CancellationToken);

            var sut = new CoverageAnalyzer();

            var coverage = await sut.AnalyzeAsync(tempFile, CancellationToken.None);

            coverage.Should().NotBeNull();
            coverage!.LineRate.Should().Be(0);
            coverage.BranchRate.Should().Be(0);
            coverage.Packages[0].LineRate.Should().Be(0);
            coverage.Packages[0].Classes[0].LineRate.Should().Be(0);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task AnalyzeAsync_WithEmptyCoverage_ReturnsEmptyPackages()
    {
        var xml = @"<?xml version=""1.0""?>
<coverage line-rate=""0"" branch-rate=""0"" lines-covered=""0"" lines-valid=""0"" branches-covered=""0"" branches-valid=""0"">
  <packages>
  </packages>
</coverage>";

        var tempFile = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(tempFile, xml, TestContext.Current.CancellationToken);

            var sut = new CoverageAnalyzer();

            var coverage = await sut.AnalyzeAsync(tempFile, CancellationToken.None);

            coverage.Should().NotBeNull();
            coverage!.Packages.Should().BeEmpty();
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task AnalyzeAsync_WithComplexReport_ParsesAllData()
    {
        var xml = @"<?xml version=""1.0""?>
<coverage line-rate=""0.85"" branch-rate=""0.75"" lines-covered=""170"" lines-valid=""200"" branches-covered=""30"" branches-valid=""40"">
  <packages>
    <package name=""Package1"" line-rate=""0.80"" branch-rate=""0.70"">
      <classes>
        <class name=""Class1"" filename=""src/Class1.cs"" line-rate=""0.75"" branch-rate=""0.65"">
        </class>
        <class name=""Class2"" filename=""src/Class2.cs"" line-rate=""0.85"" branch-rate=""0.75"">
        </class>
      </classes>
    </package>
    <package name=""Package2"" line-rate=""0.90"" branch-rate=""0.85"">
      <classes>
        <class name=""Class3"" filename=""src/Class3.cs"" line-rate=""1.0"" branch-rate=""1.0"">
        </class>
      </classes>
    </package>
  </packages>
</coverage>";

        var tempFile = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(tempFile, xml, TestContext.Current.CancellationToken);

            var sut = new CoverageAnalyzer();

            var coverage = await sut.AnalyzeAsync(tempFile, CancellationToken.None);

            coverage.Should().NotBeNull();
            coverage!.Packages.Should().HaveCount(2);
            coverage.Packages[0].Classes.Should().HaveCount(2);
            coverage.Packages[1].Classes.Should().HaveCount(1);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task AnalyzeAsync_WithCancellation_ThrowsOperationCanceledException()
    {
        var xml = @"<?xml version=""1.0""?>
<coverage line-rate=""0.85"" branch-rate=""0.75"" lines-covered=""170"" lines-valid=""200"" branches-covered=""30"" branches-valid=""40"">
  <packages>
  </packages>
</coverage>";

        var tempFile = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(tempFile, xml, TestContext.Current.CancellationToken);

            var sut = new CoverageAnalyzer();
            var cts = new CancellationTokenSource();
            cts.Cancel();

            var act = async () => await sut.AnalyzeAsync(tempFile, cts.Token);

            await act.Should().ThrowAsync<OperationCanceledException>();
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task AnalyzeAsync_WithFileAccessException_ReturnsNull()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(tempDir);
        try
        {
            var sut = new CoverageAnalyzer();

            var coverage = await sut.AnalyzeAsync(tempDir, CancellationToken.None);

            coverage.Should().BeNull();
        }
        finally
        {
            Directory.Delete(tempDir);
        }
    }
}
