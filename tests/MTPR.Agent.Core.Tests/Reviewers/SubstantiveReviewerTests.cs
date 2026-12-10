using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Reviewers;

namespace MTPR.Agent.Core.Tests.Reviewers;

public sealed class SubstantiveReviewerTests
{
    [Fact]
    public async Task ReviewAsync_UsesFreshContextAndReturnsFindings()
    {
        var model = Substitute.For<ILanguageModel>();
        model.CompleteAsync(Arg.Any<LanguageModelRequest>(), Arg.Any<CancellationToken>())
            .Returns(new LanguageModelResponse("""{"complete":true,"issues":[{"severity":"Error","category":"PotentialRegression","description":"Breaks caller","location":"src/A.cs:4"}]}""", FinishReason.Stop, null));
        var changes = new ReviewChangeInput("staged", "working", [new UntrackedReviewFile("new.cs", "Y2xhc3MgTmV3IHt9")], "committed");
        var reviewer = new SubstantiveReviewer(model, new AgentOptions("model"));

        var issues = await reviewer.ReviewAsync("requirements", changes, "tests passed", TestContext.Current.CancellationToken);

        issues.Should().ContainSingle().Which.Description.Should().Be("Breaks caller");
        await model.Received(1).CompleteAsync(Arg.Is<LanguageModelRequest>(request =>
            request.Messages.Count == 2 && request.Messages[0].Role == ChatRole.System
            && request.Messages[1].Role == ChatRole.User && request.Messages[1].Content.Contains("requirements")
            && request.Messages[1].Content.Contains("staged") && request.Messages[1].Content.Contains("tests passed")
            && request.Messages[1].Content.Contains("class New")), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ReviewAsync_TellsTheReviewerHowToJudgeWhatARefusedCallLeftUndone()
    {
        // A run with a real model showed it: the reviewer called the part of a task that the permissions forbid an unmet requirement,
        // and an error of the review cannot be resolved by an agent that is not allowed to do what is missing.
        var model = Substitute.For<ILanguageModel>();
        model.CompleteAsync(Arg.Any<LanguageModelRequest>(), Arg.Any<CancellationToken>())
            .Returns(new LanguageModelResponse("""{"complete":true,"issues":[]}""", FinishReason.Stop, null));
        var reviewer = new SubstantiveReviewer(model, new AgentOptions("model"));

        await reviewer.ReviewAsync("requirements", new ReviewChangeInput("", "working", []), "Calls that the host refused: none.", TestContext.Current.CancellationToken);

        await model.Received(1).CompleteAsync(Arg.Is<LanguageModelRequest>(request =>
            request.Messages[0].Content.Contains("The verification evidence names the calls that the host of the agent refused, by its permissions or by a decision of the user.")
            && request.Messages[0].Content.Contains("A requirement that only a refused call could have met is not a defect of the changes: report it with the severity Warning and name the refused call.")
            && request.Messages[1].Content.Contains("Calls that the host refused: none.")), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("GIT binary patch", "YQ==")]
    [InlineData("", "AA==")]
    [InlineData("", "/w==")]
    public async Task ReviewAsync_RejectsBinaryChanges(string diff, string content)
    {
        var model = Substitute.For<ILanguageModel>();
        var reviewer = new SubstantiveReviewer(model, new AgentOptions("model"));

        var action = () => reviewer.ReviewAsync("requirements", new ReviewChangeInput(diff, "", [new UntrackedReviewFile("file", content)]), "tests", TestContext.Current.CancellationToken);

        await action.Should().ThrowAsync<Exception>();
        await model.DidNotReceive().CompleteAsync(Arg.Any<LanguageModelRequest>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(FinishReason.Length, "{\"complete\":true,\"issues\":[]}")]
    [InlineData(FinishReason.Stop, "{\"complete\":false,\"issues\":[]}")]
    [InlineData(FinishReason.Stop, "{\"complete\":true,\"issues\":[{}]}")]
    [InlineData(FinishReason.Stop, "[]")]
    [InlineData(FinishReason.Stop, "{}")]
    [InlineData(FinishReason.Stop, "{\"complete\":true}")]
    [InlineData(FinishReason.Stop, "{\"complete\":true,\"issues\":{}}")]
    [InlineData(FinishReason.Stop, "{\"complete\":true,\"issues\":[null]}")]
    [InlineData(FinishReason.Stop, "{\"complete\":true,\"issues\":[{\"severity\":\"Severe\"}]}")]
    [InlineData(FinishReason.Stop, "{\"complete\":true,\"issues\":[{\"severity\":\"Error\",\"category\":\"Bad\"}]}")]
    [InlineData(FinishReason.Stop, "{\"complete\":true,\"issues\":[{\"severity\":\"Error\",\"category\":\"CodeQuality\",\"description\":\"\",\"location\":\"file\"}]}")]
    [InlineData(FinishReason.Stop, "{\"complete\":true,\"issues\":[{\"severity\":\"Error\",\"category\":\"CodeQuality\",\"description\":\"defect\"}]}")]
    public async Task ReviewAsync_RejectsIncompleteOrInvalidResults(FinishReason reason, string content)
    {
        var model = Substitute.For<ILanguageModel>();
        model.CompleteAsync(Arg.Any<LanguageModelRequest>(), Arg.Any<CancellationToken>())
            .Returns(new LanguageModelResponse(content, reason, null));
        var reviewer = new SubstantiveReviewer(model, new AgentOptions("model"));

        var action = () => reviewer.ReviewAsync("requirements", new ReviewChangeInput("", "", []), "tests passed", TestContext.Current.CancellationToken);

        await action.Should().ThrowAsync<InvalidOperationException>();
    }
}
