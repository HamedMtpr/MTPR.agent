using MTPR.Agent.Core.Validators;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Validators;

public sealed class CommitMessageValidatorTests : UnitTest
{
    [Theory]
    [InlineData("feat: add tool")]
    [InlineData("fix(git): handle empty diff")]
    [InlineData("docs(m6): describe validation\n\nLonger body")]
    [InlineData("chore(ci): update pipeline\r\n\r\nBody")]
    public void IsValid_Should_ReturnTrue_When_SubjectFollowsFormat(string message)
    {
        var actual = CommitMessageValidator.IsValid(message);

        actual.Should().BeTrue();
    }

    [Theory]
    [InlineData("Add feature")]
    [InlineData("feature: add tool")]
    [InlineData("feat:add tool")]
    [InlineData("feat(): add tool")]
    [InlineData("feat: ")]
    [InlineData("")]
    [InlineData("body first\nfeat: add tool")]
    public void IsValid_Should_ReturnFalse_When_SubjectBreaksFormat(string message)
    {
        var actual = CommitMessageValidator.IsValid(message);

        actual.Should().BeFalse();
    }
}
