using MTPR.Agent.Core.Analyzers;
using MTPR.Agent.Core.Models.Repositories;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Analyzers;

public sealed class CodeQualityAnalyzerTests : UnitTest
{
    [Fact]
    public async Task AnalyzeAsync_WithLongMethod_ReportsIssue()
    {
        var code = @"
using System;
namespace Test
{
    public class MyClass
    {
        public void LongMethod()
        {
" + string.Join("\n", Enumerable.Range(1, 110).Select(i => $"            Console.WriteLine(\"{i}\");")) + @"
        }
    }
}";
        var tempFile = Path.GetTempFileName() + ".cs";
        try
        {
            await File.WriteAllTextAsync(tempFile, code, TestContext.Current.CancellationToken);

            var sut = new CodeQualityAnalyzer();

            var issues = await sut.AnalyzeAsync(Path.GetTempPath(), new[] { tempFile }, CancellationToken.None);

            issues.Should().Contain(i => 
                i.Description.Contains("long", StringComparison.OrdinalIgnoreCase) && 
                i.Description.Contains("method", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task AnalyzeAsync_WithTooManyParameters_ReportsIssue()
    {
        var code = @"
using System;
namespace Test
{
    public class MyClass
    {
        public void MethodWithManyParams(int a, int b, int c, int d, int e, int f, int g)
        {
        }
    }
}";
        var tempFile = Path.GetTempFileName() + ".cs";
        try
        {
            await File.WriteAllTextAsync(tempFile, code, TestContext.Current.CancellationToken);

            var sut = new CodeQualityAnalyzer();

            var issues = await sut.AnalyzeAsync(Path.GetTempPath(), new[] { tempFile }, CancellationToken.None);

            issues.Should().Contain(i => 
                i.Description.Contains("parameter", StringComparison.OrdinalIgnoreCase) &&
                i.Severity == CodeQualitySeverity.Warning);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task AnalyzeAsync_WithHighComplexity_ReportsIssue()
    {
        var code = @"
using System;
namespace Test
{
    public class MyClass
    {
        public void ComplexMethod(int x)
        {
            if (x > 0) { if (x > 1) { if (x > 2) { if (x > 3) { if (x > 4) { 
            if (x > 5) { if (x > 6) { if (x > 7) { if (x > 8) { if (x > 9) {
            if (x > 10) { if (x > 11) { Console.WriteLine(""complex""); }}}}}}}}}}}}
        }
    }
}";
        var tempFile = Path.GetTempFileName() + ".cs";
        try
        {
            await File.WriteAllTextAsync(tempFile, code, TestContext.Current.CancellationToken);

            var sut = new CodeQualityAnalyzer();

            var issues = await sut.AnalyzeAsync(Path.GetTempPath(), new[] { tempFile }, CancellationToken.None);

            issues.Should().Contain(i => 
                i.Description.Contains("complexity", StringComparison.OrdinalIgnoreCase) &&
                i.Severity == CodeQualitySeverity.Warning);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task AnalyzeAsync_WithLargeClass_ReportsIssue()
    {
        var methods = string.Join("\n", Enumerable.Range(1, 25).Select(i => 
            $"        public void Method{i}() {{ }}"));
        
        var code = $@"
using System;
namespace Test
{{
    public class LargeClass
    {{
{methods}
    }}
}}";
        var tempFile = Path.GetTempFileName() + ".cs";
        try
        {
            await File.WriteAllTextAsync(tempFile, code, TestContext.Current.CancellationToken);

            var sut = new CodeQualityAnalyzer();

            var issues = await sut.AnalyzeAsync(Path.GetTempPath(), new[] { tempFile }, CancellationToken.None);

            issues.Should().Contain(i => 
                i.Description.Contains("class", StringComparison.OrdinalIgnoreCase) &&
                i.Description.Contains("method", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task AnalyzeAsync_WithEmptyCatchBlock_ReportsIssue()
    {
        var code = @"
using System;
namespace Test
{
    public class MyClass
    {
        public void MethodWithEmptyCatch()
        {
            try
            {
                Console.WriteLine(""test"");
            }
            catch (Exception)
            {
            }
        }
    }
}";
        var tempFile = Path.GetTempFileName() + ".cs";
        try
        {
            await File.WriteAllTextAsync(tempFile, code, TestContext.Current.CancellationToken);

            var sut = new CodeQualityAnalyzer();

            var issues = await sut.AnalyzeAsync(Path.GetTempPath(), new[] { tempFile }, CancellationToken.None);

            issues.Should().Contain(i => 
                i.Description.Contains("empty", StringComparison.OrdinalIgnoreCase) &&
                i.Description.Contains("catch", StringComparison.OrdinalIgnoreCase) &&
                i.Severity == CodeQualitySeverity.Error);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task AnalyzeAsync_WithMagicNumbers_ReportsIssue()
    {
        var code = @"
using System;
namespace Test
{
    public class MyClass
    {
        public void MethodWithMagicNumber()
        {
            int result = 42 * 123;
        }
    }
}";
        var tempFile = Path.GetTempFileName() + ".cs";
        try
        {
            await File.WriteAllTextAsync(tempFile, code, TestContext.Current.CancellationToken);

            var sut = new CodeQualityAnalyzer();

            var issues = await sut.AnalyzeAsync(Path.GetTempPath(), new[] { tempFile }, CancellationToken.None);

            issues.Should().Contain(i => 
                i.Description.Contains("magic number", StringComparison.OrdinalIgnoreCase) &&
                i.Severity == CodeQualitySeverity.Info);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task AnalyzeAsync_WithConstField_DoesNotReportMagicNumber()
    {
        var code = @"
using System;
namespace Test
{
    public class MyClass
    {
        private const int MaxValue = 42;
        
        public void Method()
        {
            int result = MaxValue * 2;
        }
    }
}";
        var tempFile = Path.GetTempFileName() + ".cs";
        try
        {
            await File.WriteAllTextAsync(tempFile, code, TestContext.Current.CancellationToken);

            var sut = new CodeQualityAnalyzer();

            var issues = await sut.AnalyzeAsync(Path.GetTempPath(), new[] { tempFile }, CancellationToken.None);

            issues.Should().NotContain(i => 
                i.Description.Contains("42") &&
                i.Description.Contains("magic number", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task AnalyzeAsync_WithCommonNumbers_DoesNotReportMagicNumber()
    {
        var code = @"
using System;
namespace Test
{
    public class MyClass
    {
        public void Method()
        {
            int a = 0;
            int b = 1;
            int c = -1;
        }
    }
}";
        var tempFile = Path.GetTempFileName() + ".cs";
        try
        {
            await File.WriteAllTextAsync(tempFile, code, TestContext.Current.CancellationToken);

            var sut = new CodeQualityAnalyzer();

            var issues = await sut.AnalyzeAsync(Path.GetTempPath(), new[] { tempFile }, CancellationToken.None);

            issues.Should().NotContain(i => 
                i.Description.Contains("magic number", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task AnalyzeAsync_WithNonExistentFile_ReturnsEmptyList()
    {
        var sut = new CodeQualityAnalyzer();

        var issues = await sut.AnalyzeAsync(Path.GetTempPath(), new[] { Path.Combine("nonexistent", Guid.NewGuid() + ".cs") }, CancellationToken.None);

        issues.Should().BeEmpty();
    }

    [Fact]
    public async Task AnalyzeAsync_WithInvalidCode_ReturnsEmptyList()
    {
        var code = "invalid c# code {{{";
        var tempFile = Path.GetTempFileName() + ".cs";
        try
        {
            await File.WriteAllTextAsync(tempFile, code, TestContext.Current.CancellationToken);

            var sut = new CodeQualityAnalyzer();

            var issues = await sut.AnalyzeAsync(Path.GetTempPath(), new[] { tempFile }, CancellationToken.None);

            issues.Should().BeEmpty();
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task AnalyzeAsync_WithMultipleFiles_ReturnsIssuesFromAll()
    {
        var code1 = @"
using System;
namespace Test
{
    public class Class1
    {
        public void Method(int a, int b, int c, int d, int e, int f, int g) { }
    }
}";
        var code2 = @"
using System;
namespace Test
{
    public class Class2
    {
        public void Method()
        {
            try { } catch { }
        }
    }
}";
        var tempFile1 = Path.GetTempFileName() + ".cs";
        var tempFile2 = Path.GetTempFileName() + ".cs";
        try
        {
            await File.WriteAllTextAsync(tempFile1, code1, TestContext.Current.CancellationToken);
            await File.WriteAllTextAsync(tempFile2, code2, TestContext.Current.CancellationToken);

            var sut = new CodeQualityAnalyzer();

            var issues = await sut.AnalyzeAsync(Path.GetTempPath(), new[] { tempFile1, tempFile2 }, CancellationToken.None);

            issues.Count.Should().BeGreaterThanOrEqualTo(2);
            issues.Should().Contain(i => i.FilePath == tempFile1);
            issues.Should().Contain(i => i.FilePath == tempFile2);
        }
        finally
        {
            File.Delete(tempFile1);
            File.Delete(tempFile2);
        }
    }

    [Fact]
    public async Task AnalyzeAsync_WithEmptyFileList_ReturnsEmptyList()
    {
        var sut = new CodeQualityAnalyzer();

        var issues = await sut.AnalyzeAsync(Path.GetTempPath(), Array.Empty<string>(), CancellationToken.None);

        issues.Should().BeEmpty();
    }

    [Fact]
    public async Task AnalyzeAsync_WithCancellation_ThrowsOperationCanceledException()
    {
        var code = "using System; namespace Test { }";
        var tempFile = Path.GetTempFileName() + ".cs";
        try
        {
            await File.WriteAllTextAsync(tempFile, code, TestContext.Current.CancellationToken);

            var sut = new CodeQualityAnalyzer();
            var cts = new CancellationTokenSource();
            cts.Cancel();

            var act = async () => await sut.AnalyzeAsync(Path.GetTempPath(), new[] { tempFile }, cts.Token);

            await act.Should().ThrowAsync<OperationCanceledException>();
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task AnalyzeAsync_WithWellWrittenCode_ReturnsNoIssues()
    {
        var code = @"
using System;
namespace Test
{
    public class WellWrittenClass
    {
        private const int MaxRetries = 3;
        
        public void ShortMethod()
        {
            Console.WriteLine(MaxRetries);
        }
    }
}";
        var tempFile = Path.GetTempFileName() + ".cs";
        try
        {
            await File.WriteAllTextAsync(tempFile, code, TestContext.Current.CancellationToken);

            var sut = new CodeQualityAnalyzer();

            var issues = await sut.AnalyzeAsync(Path.GetTempPath(), new[] { tempFile }, CancellationToken.None);

            issues.Should().BeEmpty();
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task AnalyzeAsync_WithMagicNumberInArrayInitializer_ReportsIssue()
    {
        var code = @"
using System;
namespace Test
{
    public class MyClass
    {
        private int[] values = { 42, 100, 200 };
    }
}";
        var tempFile = Path.GetTempFileName() + ".cs";
        try
        {
            await File.WriteAllTextAsync(tempFile, code, TestContext.Current.CancellationToken);

            var sut = new CodeQualityAnalyzer();

            var issues = await sut.AnalyzeAsync(Path.GetTempPath(), new[] { tempFile }, CancellationToken.None);

            issues.Should().Contain(i => 
                i.Description.Contains("magic number", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task AnalyzeAsync_WithMagicNumberInAttributeArgument_ReportsIssue()
    {
        var code = @"
using System;
using System.ComponentModel.DataAnnotations;

namespace Test
{
    public class MyClass
    {
        [Range(1, 100)]
        public int Value { get; set; }
    }
}";
        var tempFile = Path.GetTempFileName() + ".cs";
        try
        {
            await File.WriteAllTextAsync(tempFile, code, TestContext.Current.CancellationToken);

            var sut = new CodeQualityAnalyzer();

            var issues = await sut.AnalyzeAsync(Path.GetTempPath(), new[] { tempFile }, CancellationToken.None);

            issues.Should().Contain(i => 
                i.Description.Contains("magic number", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task AnalyzeAsync_WithMagicNumberInReturnStatement_ReportsIssue()
    {
        var code = @"
using System;
namespace Test
{
    public class MyClass
    {
        public int GetValue()
        {
            return 42;
        }
    }
}";
        var tempFile = Path.GetTempFileName() + ".cs";
        try
        {
            await File.WriteAllTextAsync(tempFile, code, TestContext.Current.CancellationToken);

            var sut = new CodeQualityAnalyzer();

            var issues = await sut.AnalyzeAsync(Path.GetTempPath(), new[] { tempFile }, CancellationToken.None);

            issues.Should().Contain(i => 
                i.Description.Contains("magic number", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task AnalyzeAsync_WithMagicNumberInEnumMember_DoesNotReportMagicNumber()
    {
        var code = @"
using System;
namespace Test
{
    public enum Status
    {
        Active = 1,
        Inactive = 2,
        Pending = 3
    }
}";
        var tempFile = Path.GetTempFileName() + ".cs";
        try
        {
            await File.WriteAllTextAsync(tempFile, code, TestContext.Current.CancellationToken);

            var sut = new CodeQualityAnalyzer();

            var issues = await sut.AnalyzeAsync(Path.GetTempPath(), new[] { tempFile }, CancellationToken.None);

            issues.Should().NotContain(i => 
                i.Description.Contains("magic number", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            File.Delete(tempFile);
        }
    }
}
