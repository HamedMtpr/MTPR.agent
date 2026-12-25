using MTPR.Agent.Presentation.Chat;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Presentation.Tests.Chat;

public sealed class PermissionChoiceTests : UnitTest
{
    [Fact]
    public void For_Should_OfferTheManualAndTheAutomaticChoice()
    {
        var choices = PermissionChoice.For("default", "automatic", "default");

        choices.Select(choice => (choice.Name, choice.Title)).Should().Equal(("default", "Manual"), ("automatic", "Automatic"));
        choices.Should().OnlyContain(choice => choice.Description.StartsWith("The agent ", StringComparison.Ordinal));
    }

    [Fact]
    public void For_Should_OfferAnotherMode_OnlyWhenTheSettingsNameIt()
    {
        PermissionChoice.For("readOnly", "readOnly").Select(choice => choice.Title).Should().Equal("Manual", "Automatic", "Read only");
        PermissionChoice.For("autonomous", "acceptEdits").Select(choice => choice.Title).Should().Equal("Manual", "Automatic", "Autonomous", "Accept edits");

        // A mode that a later version of the service added.
        PermissionChoice.For("default", "askTwice")[^1].Should().Be(new PermissionChoice("askTwice", "Ask twice", "The settings choose this mode."));
    }
}
