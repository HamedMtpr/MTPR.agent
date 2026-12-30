using System.Text.Json.Nodes;
using MTPR.Agent.Client;
using MTPR.Agent.Presentation.Chat;
using MTPR.Agent.Presentation.Tests.TestDoubles;

namespace MTPR.Agent.Presentation.Tests.Chat;

public sealed class SessionSettingsViewModelTests : PresentationTest
{
    private const string prices = """{ "pricing": { "models": { "scripted": { "inputPerMillionTokens": 1, "outputPerMillionTokens": 2 } } } }""";

    private string session = string.Empty;

    [Fact]
    public Task Load_Should_ShowWhatHoldsInTheSession() => Ui(async () =>
    {
        var settings = await settingsAsync();

        settings.Permissions.Should().BeEmpty();
        settings.Permission.Should().BeNull();

        await settings.LoadAsync();

        // The settings of the service name the read-only mode, so it is a choice beside the two that every session has.
        settings.Permissions.Select(choice => choice.Title).Should().Equal("Manual", "Automatic", "Read only");
        settings.Permission!.Title.Should().Be("Read only");
        settings.Limits.Select(limit => (limit.Title, limit.Unit, limit.Text, limit.Hint)).Should().Equal(
            ("Cost", "USD", "", "No limit"),
            ("Time", "minutes", "", "No limit"),
            ("Model calls", "", "", "No limit"),
            ("Tool calls", "", "", "No limit"),
            ("Tokens", "", "", "No limit"));
        settings.Summary.Should().Be("No limits");
        settings.SettingsProblem.Should().BeNull();
        settings.Problem.Should().BeNull();
        settings.IsOpen.Should().BeFalse();
    });

    [Fact]
    public Task Permission_Should_BeSentAtOnce_AndHoldOnlyInTheSession() => Ui(async () =>
    {
        var settings = await settingsAsync();
        List<string?> raised = [];

        await settings.LoadAsync();
        settings.PropertyChanged += (_, changed) => raised.Add(changed.PropertyName);

        // A list that is filled again shows no choice for a moment, and the same choice is none.
        settings.Permission = null;
        settings.Permission = settings.Permissions[2];

        settings.ChooseCommand.ExecutionTask.Should().BeNull();
        settings.Permission!.Name.Should().Be("readOnly");

        settings.Permission = settings.Permissions[1];
        await settings.ChooseCommand.ExecutionTask!;

        settings.Problem.Should().BeNull();
        settings.Permission.Title.Should().Be("Automatic");
        modeOf(await Other.GetSessionSettingsAsync(session, Token)).Should().Be("automatic");
        modeOf(await Other.GetSettingsAsync(Token)).Should().Be("readOnly");

        // The list is the same as before, so it is not filled again, which would lose the choice that it shows.
        raised.Should().Contain(nameof(settings.Permission)).And.NotContain(nameof(settings.Permissions));

        // A mode that only another client can choose is a choice from then on, as long as it is the one that holds.
        await Other.ChangeSessionSettingsAsync(session, JsonNode.Parse("""{ "permissions": { "mode": "acceptEdits" } }""")!.AsObject(), Token);
        await settings.LoadAsync();

        settings.Permissions.Select(choice => choice.Name).Should().Equal("default", "automatic", "readOnly", "acceptEdits");
        settings.Permission.Name.Should().Be("acceptEdits");
    });

    [Fact]
    public Task Permission_Should_GoBack_WhenTheServiceRefusesTheChoice() => Ui(async () =>
    {
        var invalid = Path.Combine(Root, "invalid.json");

        await File.WriteAllTextAsync(invalid, """{ "maxIterations": 0 }""", Token);

        var host = await StartAsync(OptionsOf("invalid") with { SettingsFiles = [SettingsFile, invalid] });
        var settings = await settingsAsync(ClientOf(host));

        await settings.LoadAsync();

        // Settings that cannot be used say so, and then nothing is known of the mode that they name.
        settings.SettingsProblem.Should().StartWith("The configuration of the agent is not valid.");
        settings.Permission!.Name.Should().Be("default");

        settings.Permission = settings.Permissions[1];
        await settings.ChooseCommand.ExecutionTask!;

        settings.Problem.Should().StartWith("The configuration of the agent is not valid.");
        settings.Permission.Name.Should().Be("default");
        Unreachable.Should().BeEmpty();
    });

    [Fact]
    public Task Limits_Should_HoldForTheMessagesOfTheSession() => Ui(async () =>
    {
        var settings = await settingsAsync();

        await settings.LoadAsync();
        settings.Limits[0].Text = "0.5";
        settings.Limits[1].Text = "30";
        await settings.ApplyCommand.ExecuteAsync(null);

        // Without the price of the model nobody knows the cost. What the user wrote stays.
        settings.Problem.Should().Contain("A cost limit needs the price of the model 'scripted'");
        settings.Notice.Should().BeNull();
        settings.Limits.Take(2).Select(limit => limit.Text).Should().Equal("0.5", "30");
        settings.Summary.Should().Be("No limits");

        await Other.ChangeSettingsAsync(JsonNode.Parse(prices)!.AsObject(), Token);
        await settings.ApplyCommand.ExecuteAsync(null);

        settings.Problem.Should().BeNull();
        settings.Notice.Should().Be("The limits are saved. They count from the next message on.");
        settings.Summary.Should().Be("0.5 USD, 30 minutes");
        (await Other.GetSessionSettingsAsync(session, Token)).Changes.ToJsonString().Should().Be("""{"limits":{"maxCost":0.5,"maxDurationSeconds":1800}}""");
        (await Other.GetSettingsAsync(Token)).Changes.ContainsKey("limits").Should().BeFalse();

        // An empty text leaves the limit to the settings of the service, which have none.
        settings.Limits[1].Text = " ";
        await settings.ApplyCommand.ExecuteAsync(null);

        settings.Summary.Should().Be("0.5 USD");
        settings.Limits[1].Text.Should().BeEmpty();
        (await Other.GetSessionSettingsAsync(session, Token)).Changes.ToJsonString().Should().Be("""{"limits":{"maxCost":0.5}}""");
    });

    [Fact]
    public Task Settings_Should_SayThatTheCostCannotBeLimited_WhenTheModelHasNoPriceAnyMore_AndTakeAnotherMode() => Ui(async () =>
    {
        const string problem = "A cost limit needs the price of the model 'another', because a cost that is not known cannot be limited.";

        var settings = await settingsAsync();

        await Other.ChangeSettingsAsync(JsonNode.Parse(prices)!.AsObject(), Token);
        await settings.LoadAsync();
        settings.Limits[0].Text = "0.5";
        await settings.ApplyCommand.ExecuteAsync(null);

        settings.SettingsProblem.Should().BeNull();

        // The settings of the service name a model whose price nobody entered.
        await Other.UpdateSettingsAsync(new() { ["model"] = "another" }, Token);
        await settings.LoadAsync();

        settings.SettingsProblem.Should().Be(problem);
        settings.Summary.Should().Be("0.5 USD");

        // The user reads that no message can be answered, and changes what has nothing to do with it all the same.
        settings.Permission = settings.Permissions[1];
        await settings.ChooseCommand.ExecutionTask!;

        settings.Problem.Should().BeNull();
        settings.Permission.Title.Should().Be("Automatic");
        settings.SettingsProblem.Should().Be(problem);

        settings.Limits[0].Text = "";
        await settings.ApplyCommand.ExecuteAsync(null);

        settings.Problem.Should().BeNull();
        settings.SettingsProblem.Should().BeNull();
        settings.Summary.Should().Be("No limits");
    });

    [Fact]
    public Task Limits_Should_ShowThoseOfTheService_WhileTheSessionHasNoneOfItsOwn() => Ui(async () =>
    {
        var settings = await settingsAsync();

        await Other.ChangeSettingsAsync(
            JsonNode.Parse("""{ "pricing": { "currency": "EUR" }, "limits": { "maxModelCalls": 40, "maxDurationSeconds": 60 } }""")!.AsObject(),
            Token);
        await settings.LoadAsync();

        settings.Limits.Select(limit => (limit.Text, limit.Hint)).Should().Equal(("", "No limit"), ("", "1"), ("", "40"), ("", "No limit"), ("", "No limit"));
        settings.Limits[0].Unit.Should().Be("EUR");
        settings.Summary.Should().Be("1 minute, 40 model calls");

        settings.Limits[2].Text = "5";
        await settings.ApplyCommand.ExecuteAsync(null);

        settings.Limits[2].Should().BeEquivalentTo(new { Text = "5", Hint = "40" });
        settings.Summary.Should().Be("1 minute, 5 model calls");
    });

    [Fact]
    public Task Limits_Should_BeSentOnlyWhenAllOfThemCanBeRead() => Ui(async () =>
    {
        var settings = await settingsAsync();

        await settings.LoadAsync();
        settings.Limits[2].Text = "20";
        settings.Limits[3].Text = "many";
        await settings.ApplyCommand.ExecuteAsync(null);

        settings.Problem.Should().StartWith("Tool calls: 'many' is no number.");
        settings.Notice.Should().BeNull();
        (await Other.GetSessionSettingsAsync(session, Token)).Changes.Should().BeEmpty();

        settings.Limits[3].Text = "30";
        await settings.ApplyCommand.ExecuteAsync(null);

        settings.Problem.Should().BeNull();
        settings.Summary.Should().Be("20 model calls, 30 tool calls");
    });

    [Fact]
    public Task Changes_Should_KeepWhatAnotherClientChanged_AndWhatTheUserIsWriting() => Ui(async () =>
    {
        TaskCompletionSource release = new();
        LineHandler line = new();
        var settings = await settingsAsync(ClientOf(Host, line: line));

        await settings.LoadAsync();
        await Other.ChangeSessionSettingsAsync(session, JsonNode.Parse("""{ "limits": { "maxToolCalls": 9 } }""")!.AsObject(), Token);

        // The user chooses a mode and sends a limit at once, and writes another limit while both are on their way.
        line.Holds = LineHandler.To("/settings");
        line.Release = release.Task;
        settings.Limits[2].Text = "20";
        settings.Permission = settings.Permissions[1];

        var applying = settings.ApplyCommand.ExecuteAsync(null);

        settings.Limits[2].Text = "25";
        settings.Limits[4].Text = "1000";
        release.SetResult();
        await applying;

        settings.Problem.Should().BeNull();
        settings.Permission!.Name.Should().Be("automatic");
        settings.Summary.Should().Be("20 model calls, 9 tool calls");
        settings.Limits.Select(limit => limit.Text).Should().Equal("", "", "25", "9", "1000");

        var changes = (await Other.GetSessionSettingsAsync(session, Token)).Changes;

        changes["permissions"]!["mode"]!.GetValue<string>().Should().Be("automatic");
        changes["limits"]!.ToJsonString().Should().BeEquivalentTo("""{"maxToolCalls":9,"maxModelCalls":20}""");
    });

    [Fact]
    public Task Changes_Should_KeepWhatAnotherClientChanges_WhileTheyAreOnTheirWay() => Ui(async () =>
    {
        TaskCompletionSource leaving = new();
        TaskCompletionSource release = new();
        LineHandler line = new() { Release = release.Task };
        var settings = await settingsAsync(ClientOf(Host, line: line));

        await settings.LoadAsync();

        // The other client changes a setting at the last moment: the application read everything that it reads before its own change.
        line.Holds = request =>
        {
            if (request.Method == HttpMethod.Get)
            {
                return false;
            }

            leaving.TrySetResult();

            return true;
        };
        settings.Limits[2].Text = "20";

        var applying = settings.ApplyCommand.ExecuteAsync(null);

        await leaving.Task.WaitAsync(LongestWait, Token);
        await Other.ChangeSessionSettingsAsync(
            session,
            JsonNode.Parse("""{ "permissions": { "mode": "default" }, "limits": { "maxToolCalls": 9 } }""")!.AsObject(),
            Token);
        release.SetResult();
        await applying;

        settings.Problem.Should().BeNull();
        settings.Permission!.Name.Should().Be("default");
        settings.Summary.Should().Be("20 model calls, 9 tool calls");
        (await Other.GetSessionSettingsAsync(session, Token)).Changes.ToJsonString().Should()
            .Be("""{"permissions":{"mode":"default"},"limits":{"maxToolCalls":9,"maxModelCalls":20}}""");
    });

    [Fact]
    public Task Changes_Should_WaitForTheSettingsThatAreRead_SoThatALateAnswerDoesNotReplaceThem() => Ui(async () =>
    {
        TaskCompletionSource release = new();
        LineHandler line = new() { Release = release.Task };
        List<HttpMethod> asked = [];
        var settings = await settingsAsync(ClientOf(Host, line: line));

        await settings.LoadAsync();
        line.Holds = request =>
        {
            asked.Add(request.Method);

            return true;
        };

        // The user opens the limits, which reads the settings again, and chooses another mode before the answer is there.
        var opening = settings.ToggleCommand.ExecuteAsync(null);

        settings.Permission = settings.Permissions[1];

        asked.Should().Equal(HttpMethod.Get);

        release.SetResult();
        await opening;
        await settings.ChooseCommand.ExecutionTask!;

        settings.Permission!.Name.Should().Be("automatic");
        asked.Should().Equal(HttpMethod.Get, HttpMethod.Get, HttpMethod.Get, HttpMethod.Patch);
    });

    [Theory]
    [InlineData(true, "The agent service cannot be reached.")]
    [InlineData(false, "The agent service answered with the status 500.")]
    public Task Changes_Should_NotClaimThatTheServiceRefusedThem_WhenTheAnswerIsMissing(bool isLost, string expected) => Ui(async () =>
    {
        const string unanswered = " The service may have taken the change all the same. Connect again or open the folder again to see what it has.";

        LineHandler line = new();
        var settings = await settingsAsync(ClientOf(Host, line: line));

        await settings.LoadAsync();

        if (isLost)
        {
            line.Loses = LineHandler.Changing("/settings");
        }
        else
        {
            line.Fails = LineHandler.Changing("/settings");
        }

        settings.Permission = settings.Permissions[1];
        await settings.ChooseCommand.ExecutionTask!;

        settings.Problem.Should().Be(expected + unanswered);
        settings.Permission!.Name.Should().Be("readOnly");

        settings.Limits[2].Text = "20";
        await settings.ApplyCommand.ExecuteAsync(null);

        settings.Problem.Should().Be(expected + unanswered);
        settings.Notice.Should().BeNull();
        settings.Limits[2].Text.Should().Be("20");
        Unreachable.Should().Equal(isLost ? [expected, expected] : []);

        // The service took both, which the next reading shows.
        line.Loses = _ => false;
        line.Fails = _ => false;
        await settings.LoadAsync();

        settings.Problem.Should().BeNull();
        settings.Permission.Name.Should().Be("automatic");
        settings.Summary.Should().Be("20 model calls");
    });

    [Fact]
    public Task Changes_Should_SayOnlyWhatIsWrong_WhenTheyWereNeverSent() => Ui(async () =>
    {
        LineHandler line = new();
        var settings = await settingsAsync(ClientOf(Host, line: line));

        await settings.LoadAsync();

        // The settings of the service are read before the change is sent, and already that request does not arrive.
        line.Cuts = LineHandler.Reading("/settings");
        settings.Permission = settings.Permissions[1];
        await settings.ChooseCommand.ExecutionTask!;

        settings.Problem.Should().Be("The agent service cannot be reached.");
        settings.Permission!.Name.Should().Be("readOnly");
        line.Changes.Should().NotContain(change => change.StartsWith("PATCH", StringComparison.Ordinal));
    });

    [Fact]
    public Task Toggle_Should_ShowTheLimitsAsTheyAreNow() => Ui(async () =>
    {
        var settings = await settingsAsync();

        await settings.LoadAsync();
        settings.Limits[2].Text = "20";
        await settings.ApplyCommand.ExecuteAsync(null);
        await Other.ChangeSessionSettingsAsync(session, JsonNode.Parse("""{ "limits": { "maxModelCalls": 7 } }""")!.AsObject(), Token);
        await settings.ToggleCommand.ExecuteAsync(null);

        settings.IsOpen.Should().BeTrue();
        settings.Notice.Should().BeNull();
        settings.Limits[2].Text.Should().Be("7");

        await settings.ToggleCommand.ExecuteAsync(null);

        settings.IsOpen.Should().BeFalse();
    });

    [Fact]
    public Task Settings_Should_SayThatTheServiceCannotBeReached() => Ui(async () =>
    {
        SessionSettingsViewModel settings = new(UnreachableClient(), "session-1", new(), Unreachable.Add);

        await settings.LoadAsync();

        settings.Problem.Should().Be("The agent service cannot be reached.");
        settings.Permissions.Should().BeEmpty();
        Unreachable.Should().ContainSingle();

        // What the settings of the session are was never known, so a choice that does not arrive goes back to the mode without settings.
        settings.Permission = PermissionChoice.For()[1];
        await settings.ChooseCommand.ExecutionTask!;

        settings.Permission.Name.Should().Be("default");
        Unreachable.Should().HaveCount(2);
    });

    [Fact]
    public void Settings_Should_NeedAClientAndASession()
    {
        var withoutClient = () => new SessionSettingsViewModel(null!, "session-1", new(), Unreachable.Add);
        var withoutSession = () => new SessionSettingsViewModel(UnreachableClient(), " ", new(), Unreachable.Add);

        withoutClient.Should().Throw<ArgumentNullException>();
        withoutSession.Should().Throw<ArgumentException>();
    }

    private static string? modeOf(SettingsInfo settings) => settings.Effective?["permissions"]?["mode"]?.GetValue<string>();

    /// <summary>
    /// Creates the settings of a session that the client opens for the workspace of the test.
    /// </summary>
    private async Task<SessionSettingsViewModel> settingsAsync(AgentServiceClient? client = null)
    {
        client ??= ClientOf(Host);
        session = (await client.OpenSessionAsync(new(Workspace), Token)).Id;

        return new(client, session, new(), Unreachable.Add);
    }
}
