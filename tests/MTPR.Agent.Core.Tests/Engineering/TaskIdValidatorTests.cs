using MTPR.Agent.Core.Validators;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Engineering;

public sealed class TaskIdValidatorTests : UnitTest
{
    [Theory]
    [InlineData("a")]
    [InlineData("7")]
    [InlineData("fix-rounding_2")]
    [InlineData("0f8fad5bd9cb469fa16570867728950e")]
    [InlineData("a123456789a123456789a123456789a123456789a123456789a123456789a123")]
    public void IsValid_Should_AcceptLettersDigitsHyphensAndUnderscores(string id)
    {
        TaskIdValidator.IsValid(id).Should().BeTrue();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("-leading")]
    [InlineData("_leading")]
    [InlineData("with space")]
    [InlineData("with.dot")]
    [InlineData("../escape")]
    [InlineData("dir/task")]
    [InlineData("dir\\task")]
    [InlineData("task\n")]
    [InlineData("a123456789a123456789a123456789a123456789a123456789a123456789a1234")]
    public void IsValid_Should_RejectWhatCannotNameAFile(string? id)
    {
        TaskIdValidator.IsValid(id).Should().BeFalse();
    }
}
