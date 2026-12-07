using MTPR.Agent.Core.Validators;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Extensions;

public sealed class ExtensionNameValidatorTests : UnitTest
{
    [Theory]
    [InlineData("sample")]
    [InlineData("a")]
    [InlineData("a1")]
    [InlineData("code_generation_2")]
    public void IsValidId_Should_Accept_LowerCaseWordsSeparatedBySingleUnderscores(string id)
    {
        ExtensionNameValidator.IsValidId(id).Should().BeTrue();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Sample")]
    [InlineData("1sample")]
    [InlineData("_sample")]
    [InlineData("sample_")]
    [InlineData("sam__ple")]
    [InlineData("sam-ple")]
    [InlineData("sam.ple")]
    [InlineData("sam ple")]
    [InlineData("sample\n")]
    public void IsValidId_Should_Reject_EverythingElse(string? id)
    {
        ExtensionNameValidator.IsValidId(id).Should().BeFalse();
    }

    [Theory]
    [InlineData("sample", "sample__greet")]
    [InlineData("sample", "sample__read_file_2")]
    [InlineData("code_gen", "code_gen__run")]
    public void IsValidToolName_Should_Accept_NameInNamespaceOfExtension(string extensionId, string name)
    {
        ExtensionNameValidator.IsValidToolName(extensionId, name).Should().BeTrue();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("greet")]
    [InlineData("sample_greet")]
    [InlineData("sample__")]
    [InlineData("sample__Greet")]
    [InlineData("sample__1greet")]
    [InlineData("sample__greet_")]
    [InlineData("sample__greet__more")]
    [InlineData("other__greet")]
    [InlineData("Sample__greet")]
    [InlineData("sample__greet\n")]
    public void IsValidToolName_Should_Reject_EverythingElse(string? name)
    {
        ExtensionNameValidator.IsValidToolName("sample", name).Should().BeFalse();
    }

    [Fact]
    public void IsValidId_Should_Accept_IdentifierUpToTheLengthLimit()
    {
        var longest = new string('a', ExtensionNameValidator.MaxIdLength);

        ExtensionNameValidator.IsValidId(longest).Should().BeTrue();
        ExtensionNameValidator.IsValidId(longest + "a").Should().BeFalse();
    }

    [Fact]
    public void IsValidToolName_Should_Accept_NameUpToTheLengthLimit()
    {
        var longest = "sample__" + new string('a', ExtensionNameValidator.MaxToolNameLength - "sample__".Length);

        ExtensionNameValidator.IsValidToolName("sample", longest).Should().BeTrue();
        ExtensionNameValidator.IsValidToolName("sample", longest + "a").Should().BeFalse();
    }

    [Fact]
    public void IsValidToolName_Should_Throw_When_ExtensionIdIsNull()
    {
        var act = () => ExtensionNameValidator.IsValidToolName(null!, "sample__greet");

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void ToolNamespaceSeparator_Should_NotBeUsedByIdentifiers()
    {
        // An identifier cannot contain the separator, so the namespace of a tool name is unambiguous.
        ExtensionNameValidator.IsValidId($"a{ExtensionNameValidator.ToolNamespaceSeparator}b").Should().BeFalse();
    }
}
