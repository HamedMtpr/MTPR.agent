using System.Text.Json;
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

    [Fact]
    public async Task ReviewAsync_SendsTheChangesAsTheyAreWritten()
    {
        // A run with a real model showed it: the diff reached the reviewer with a code of six characters for every plus sign,
        // angle bracket and quotation mark.
        const string diff = "--- a/src/A.cs\n+++ b/src/A.cs\n@@ -1 +1,2 @@\n+    /// <summary>It's \"new\" & shiny.</summary>\n";
        LanguageModelRequest? sent = null;
        var model = Substitute.For<ILanguageModel>();
        model.CompleteAsync(Arg.Do<LanguageModelRequest>(request => sent = request), Arg.Any<CancellationToken>())
            .Returns(new LanguageModelResponse("""{"complete":true,"issues":[]}""", FinishReason.Stop, null));
        var reviewer = new SubstantiveReviewer(model, new AgentOptions("model"));

        await reviewer.ReviewAsync("Add the summary of `A`.", new ReviewChangeInput("", diff, []), "tests passed", TestContext.Current.CancellationToken);

        var request = sent!.Messages[1].Content;

        request.Should().Contain("+++ b/src/A.cs\\n@@ -1 +1,2 @@\\n+    /// <summary>It's \\\"new\\\" & shiny.</summary>");
        request.Should().Contain("Add the summary of `A`.").And.NotContain("\\u00");

        // The request is still JSON, and a reader of JSON gets the change back as it was.
        JsonElement.Parse(request).GetProperty("changes").GetProperty("WorkingTreeDiff").GetString().Should().Be(diff);
    }

    [Theory]
    [InlineData("```json\n{\"complete\":true,\"issues\":[{\"severity\":\"Warning\",\"category\":\"CodeQuality\",\"description\":\"Long method\",\"location\":\"src/A.cs:4\"}]}\n```")]
    [InlineData("```\n{\"complete\":true,\"issues\":[{\"severity\":\"Warning\",\"category\":\"CodeQuality\",\"description\":\"Long method\",\"location\":\"src/A.cs:4\"}]}\n```\n")]
    [InlineData("Here is the review.\n\n{\"complete\":true,\"issues\":[{\"severity\":\"Warning\",\"category\":\"CodeQuality\",\"description\":\"Long method\",\"location\":\"src/A.cs:4\"}]}\n\nNothing blocks the completion.")]
    public async Task ReviewAsync_ReadsAReview_ThatComesInACodeFenceOrWithASentence(string content)
    {
        // A model often answers like this, whatever its instructions say, and a review that cannot be read never completes.
        var model = Substitute.For<ILanguageModel>();
        model.CompleteAsync(Arg.Any<LanguageModelRequest>(), Arg.Any<CancellationToken>())
            .Returns(new LanguageModelResponse(content, FinishReason.Stop, null));
        var reviewer = new SubstantiveReviewer(model, new AgentOptions("model"));

        var issues = await reviewer.ReviewAsync("requirements", new ReviewChangeInput("", "working", []), "tests passed", TestContext.Current.CancellationToken);

        issues.Should().Equal(new ReviewIssue(ReviewSeverity.Warning, ReviewCategory.CodeQuality, "Long method", "src/A.cs:4"));
    }

    [Theory]
    [InlineData("The changes look fine.")]
    [InlineData("{")]
    [InlineData("} {")]
    [InlineData("```json\n{\"complete\":true,\n```")]
    public async Task ReviewAsync_SaysThatTheAnswerIsNoJson_When_NoObjectCanBeRead(string content)
    {
        var model = Substitute.For<ILanguageModel>();
        model.CompleteAsync(Arg.Any<LanguageModelRequest>(), Arg.Any<CancellationToken>())
            .Returns(new LanguageModelResponse(content, FinishReason.Stop, null));
        var reviewer = new SubstantiveReviewer(model, new AgentOptions("model"));

        var action = () => reviewer.ReviewAsync("requirements", new ReviewChangeInput("", "working", []), "tests passed", TestContext.Current.CancellationToken);

        (await action.Should().ThrowAsync<InvalidOperationException>()).WithMessage("The independent reviewer did not answer with JSON.");
    }

    [Fact]
    public async Task ReviewAsync_TellsTheReviewerThatTheEvidenceHoldsWhatTheAuthorLookedUp()
    {
        // A run with a real model showed it: a task named documentation outside of the repository, and the reviewer found no sign in its
        // input that the author had read it.
        var model = Substitute.For<ILanguageModel>();
        model.CompleteAsync(Arg.Any<LanguageModelRequest>(), Arg.Any<CancellationToken>())
            .Returns(new LanguageModelResponse("""{"complete":true,"issues":[]}""", FinishReason.Stop, null));
        var reviewer = new SubstantiveReviewer(model, new AgentOptions("model"));

        await reviewer.ReviewAsync("requirements", new ReviewChangeInput("", "working", []), "Documentation that the author looked up: none", TestContext.Current.CancellationToken);

        await model.Received(1).CompleteAsync(Arg.Is<LanguageModelRequest>(request =>
            request.Messages[0].Content.Contains("The verification evidence also holds what the author looked up in documentation that is no part of the changes: every search with what it returned.")
            && request.Messages[0].Content.Contains("Judge a requirement that refers to such documentation by what the searches returned.")
            && request.Messages[0].Content.Contains("Set complete to false if the input is insufficient, and say in an issue what is missing.")
            && request.Messages[1].Content.Contains("Documentation that the author looked up: none")), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(
        "{\"complete\":false,\"issues\":[{\"severity\":\"Error\",\"category\":\"CodeQuality\",\"description\":\"The required documentation lookup\\nis not evidenced.\",\"location\":\"src/A.cs:13\"}]}",
        "The reviewer found its input insufficient. It said: The required documentation lookup is not evidenced.")]
    [InlineData(
        "{\"complete\":false,\"issues\":[null,{\"description\":5},{\"description\":\"   \"},{\"severity\":\"Error\"},{\"description\":\"The diff of the tests is missing.\"},{\"description\":\"The task names no target.\"}]}",
        "The reviewer found its input insufficient. It said: The diff of the tests is missing. The task names no target.")]
    [InlineData(
        "{\"complete\":false,\"issues\":[{\"description\":\"One.\"},{\"description\":\"Two.\"},{\"description\":\"Three.\"},{\"description\":\"Four.\"},{\"description\":\"Five.\"}]}",
        "The reviewer found its input insufficient. It said: One. Two. Three. (2 more)")]
    public async Task ReviewAsync_SaysWhatTheReviewerFoundMissing_When_TheReviewerCallsItsInputInsufficient(string content, string expected)
    {
        // A run with a real model showed it: the reviewer said what it lacked, the author was told only that the review was not complete,
        // and could not act on that.
        var model = Substitute.For<ILanguageModel>();
        model.CompleteAsync(Arg.Any<LanguageModelRequest>(), Arg.Any<CancellationToken>())
            .Returns(new LanguageModelResponse(content, FinishReason.Stop, null));
        var reviewer = new SubstantiveReviewer(model, new AgentOptions("model"));

        var action = () => reviewer.ReviewAsync("requirements", new ReviewChangeInput("", "working", []), "tests passed", TestContext.Current.CancellationToken);

        (await action.Should().ThrowAsync<InvalidOperationException>()).WithMessage(expected);
    }

    [Fact]
    public async Task ReviewAsync_KeepsWhatTheReviewerFoundMissingWithinALimit()
    {
        var content = JsonSerializer.Serialize(new { complete = false, issues = new[] { new { description = new string('x', 700) } } });
        var model = Substitute.For<ILanguageModel>();
        model.CompleteAsync(Arg.Any<LanguageModelRequest>(), Arg.Any<CancellationToken>())
            .Returns(new LanguageModelResponse(content, FinishReason.Stop, null));
        var reviewer = new SubstantiveReviewer(model, new AgentOptions("model"));

        var action = () => reviewer.ReviewAsync("requirements", new ReviewChangeInput("", "working", []), "tests passed", TestContext.Current.CancellationToken);

        (await action.Should().ThrowAsync<InvalidOperationException>())
            .WithMessage($"The reviewer found its input insufficient. It said: {new string('x', 600)} [...]");
    }

    [Theory]
    [InlineData("{\"complete\":false}")]
    [InlineData("{\"complete\":false,\"issues\":{}}")]
    [InlineData("{\"complete\":false,\"issues\":[]}")]
    [InlineData("{\"complete\":false,\"issues\":[{\"severity\":\"Error\"}]}")]
    [InlineData("{\"complete\":\"yes\",\"issues\":[]}")]
    [InlineData("{\"complete\":null,\"issues\":[]}")]
    public async Task ReviewAsync_SaysThatTheReviewIsNotComplete_When_TheReviewerNamesNothingThatIsMissing(string content)
    {
        var model = Substitute.For<ILanguageModel>();
        model.CompleteAsync(Arg.Any<LanguageModelRequest>(), Arg.Any<CancellationToken>())
            .Returns(new LanguageModelResponse(content, FinishReason.Stop, null));
        var reviewer = new SubstantiveReviewer(model, new AgentOptions("model"));

        var action = () => reviewer.ReviewAsync("requirements", new ReviewChangeInput("", "working", []), "tests passed", TestContext.Current.CancellationToken);

        (await action.Should().ThrowAsync<InvalidOperationException>()).WithMessage("The independent reviewer did not provide a complete review.");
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
