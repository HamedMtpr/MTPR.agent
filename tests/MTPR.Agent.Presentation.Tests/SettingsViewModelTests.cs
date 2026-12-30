using System.Text.Json.Nodes;
using MTPR.Agent.Client;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Presentation.Tests.TestDoubles;

namespace MTPR.Agent.Presentation.Tests;

public sealed class SettingsViewModelTests : PresentationTest
{
    private const string key = "sk-a-key-that-the-user-entered";
    private const string anotherKey = "sk-another-key-for-the-provider";
    private const string unknownKey = "The service says whether it has a key for this provider after the settings are saved.";
    private const string done = "The settings are saved. The runs that start from now on use them.";
    private const string changedElsewhere = done + " The provider, its address or the model was changed elsewhere meanwhile. What is shown now is what the runs use.";
    private const string changedMeanwhile = "The settings were changed while the test ran, so what it found does not count for them.";
    private const string kept = "What you changed here is kept until you save it or close the settings.";
    private const string unsaved = "Nothing is saved. Correct the problem and save again.";
    private const string unread = "The settings are saved, but their current values could not be read from the service.";
    private const string elsewhere = " The provider, its address or the model was changed elsewhere meanwhile.";
    private const string unreachable = "The agent service cannot be reached.";

    private const string addressRequest =
        """PUT /v1/service/provider {"provider":"gapgpt","address":"http://127.0.0.1:8113/gapgpt/v1/","key":null,"keyVariable":null}""";

    private const string keyRequest = """PUT /v1/service/providers/gapgpt/key {"key":"sk-a-key-that-the-user-entered","keyVariable":null}""";
    private const string variableRequest = """PUT /v1/service/providers/gapgpt/key {"key":null,"keyVariable":"PROVIDER_API_KEY"}""";
    private const string modelRequest = """PATCH /v1/settings {"model":"another"}""";

    private const string pricesRequest =
        """PATCH /v1/settings {"pricing":{"models":{"scripted":{"inputPerMillionTokens":0.14,"outputPerMillionTokens":0.55}}}}""";

    private static readonly Dictionary<string, string> variables = new() { ["PROVIDER_API_KEY"] = "sk-the-key-in-a-variable" };

    // What a user changes who sets up another server, and the requests that change it in the service.
    private static readonly string[] everything =
    [
        nameof(SettingsViewModel.Address),
        nameof(SettingsViewModel.Key),
        nameof(SettingsViewModel.Model),
        nameof(SettingsViewModel.InputPrice),
        nameof(SettingsViewModel.OutputPrice),
    ];

    private static readonly string[] requestsForEverything =
    [
        """PUT /v1/service/provider {"provider":"gapgpt","address":"http://127.0.0.1:8113/gapgpt/v1/","key":"sk-a-key-that-the-user-entered","keyVariable":null}""",
        """PATCH /v1/settings {"model":"another","pricing":{"models":{"another":{"inputPerMillionTokens":0.14,"outputPerMillionTokens":0.55}}}}""",
    ];

    // How often the settings were saved.
    private int saved;

    /// <summary>
    /// Gets what a user changes, and the requests that change it in the service.
    /// </summary>
    public static TheoryData<string[], string[]> Edits => new()
    {
        { [], [] },
        { [nameof(SettingsViewModel.Model)], ["""PATCH /v1/settings {"model":"another"}"""] },
        {
            [nameof(SettingsViewModel.InputPrice), nameof(SettingsViewModel.OutputPrice)],
            ["""PATCH /v1/settings {"pricing":{"models":{"scripted":{"inputPerMillionTokens":0.14,"outputPerMillionTokens":0.55}}}}"""]
        },
        {
            [nameof(SettingsViewModel.Model), nameof(SettingsViewModel.InputPrice), nameof(SettingsViewModel.OutputPrice)],
            ["""PATCH /v1/settings {"model":"another","pricing":{"models":{"another":{"inputPerMillionTokens":0.14,"outputPerMillionTokens":0.55}}}}"""]
        },
        {
            [nameof(SettingsViewModel.Provider)],
            ["""PUT /v1/service/provider {"provider":"local","address":"http://localhost:11434/v1/","key":null,"keyVariable":null}"""]
        },
        {
            [nameof(SettingsViewModel.Provider), nameof(SettingsViewModel.KeyVariable)],
            ["""PUT /v1/service/provider {"provider":"local","address":"http://localhost:11434/v1/","key":null,"keyVariable":"PROVIDER_API_KEY"}"""]
        },
        {
            [nameof(SettingsViewModel.Address)],
            ["""PUT /v1/service/provider {"provider":"gapgpt","address":"http://127.0.0.1:8113/gapgpt/v1/","key":null,"keyVariable":null}"""]
        },
        {
            [nameof(SettingsViewModel.Address), nameof(SettingsViewModel.Key)],
            ["""PUT /v1/service/provider {"provider":"gapgpt","address":"http://127.0.0.1:8113/gapgpt/v1/","key":"sk-a-key-that-the-user-entered","keyVariable":null}"""]
        },
        {
            [nameof(SettingsViewModel.Key)],
            ["""PUT /v1/service/providers/gapgpt/key {"key":"sk-a-key-that-the-user-entered","keyVariable":null}"""]
        },
        {
            [nameof(SettingsViewModel.KeyVariable), nameof(SettingsViewModel.Model)],
            [
                """PUT /v1/service/providers/gapgpt/key {"key":null,"keyVariable":"PROVIDER_API_KEY"}""",
                """PATCH /v1/settings {"model":"another"}""",
            ]
        },
    };

    /// <summary>
    /// Gets what a user changes, and the settings of the runs afterwards, when another client changed the same ones and others before.
    /// </summary>
    public static TheoryData<string[], string> EditsAfterAnotherClient => new()
    {
        {
            [],
            """{"model":"chosen-elsewhere","maxIterations":7,"pricing":{"currency":"EUR","models":{"scripted":{"inputPerMillionTokens":1,"outputPerMillionTokens":2}}}}"""
        },
        {
            [nameof(SettingsViewModel.Model)],
            """{"model":"another","maxIterations":7,"pricing":{"currency":"EUR","models":{"scripted":{"inputPerMillionTokens":1,"outputPerMillionTokens":2}}}}"""
        },
        {
            [nameof(SettingsViewModel.InputPrice), nameof(SettingsViewModel.OutputPrice)],
            """{"model":"chosen-elsewhere","maxIterations":7,"pricing":{"currency":"EUR","models":{"scripted":{"inputPerMillionTokens":0.14,"outputPerMillionTokens":0.55}}}}"""
        },
        {
            [nameof(SettingsViewModel.Key)],
            """{"model":"chosen-elsewhere","maxIterations":7,"pricing":{"currency":"EUR","models":{"scripted":{"inputPerMillionTokens":1,"outputPerMillionTokens":2}}}}"""
        },
        {
            [nameof(SettingsViewModel.KeyVariable)],
            """{"model":"chosen-elsewhere","maxIterations":7,"pricing":{"currency":"EUR","models":{"scripted":{"inputPerMillionTokens":1,"outputPerMillionTokens":2}}}}"""
        },
    };

    /// <summary>
    /// Gets what a user changes, what the window shows when it reads the settings again after another client changed the same ones and others,
    /// and the requests of the next saving.
    /// </summary>
    public static TheoryData<string[], string[], string[]> EditsThatStay => new()
    {
        { [], ["local", "http://127.0.0.1:8114/local/v1/", "chosen-elsewhere", "", "", "", ""], [] },
        {
            [nameof(SettingsViewModel.Model)],
            ["local", "http://127.0.0.1:8114/local/v1/", "another", "", "", "", ""],
            ["""PATCH /v1/settings {"model":"another"}"""]
        },
        {
            [nameof(SettingsViewModel.InputPrice), nameof(SettingsViewModel.OutputPrice)],
            ["local", "http://127.0.0.1:8114/local/v1/", "scripted", "", "", "0.14", "0.55"],
            ["""PATCH /v1/settings {"pricing":{"models":{"scripted":{"inputPerMillionTokens":0.14,"outputPerMillionTokens":0.55}}}}"""]
        },
        {
            [nameof(SettingsViewModel.Address)],
            ["gapgpt", "http://127.0.0.1:8113/gapgpt/v1/", "chosen-elsewhere", "", "", "", ""],
            ["""PUT /v1/service/provider {"provider":"gapgpt","address":"http://127.0.0.1:8113/gapgpt/v1/","key":null,"keyVariable":null}"""]
        },
        {
            [nameof(SettingsViewModel.Key)],
            ["gapgpt", "http://127.0.0.1:9/gapgpt/v1/", "chosen-elsewhere", key, "", "", ""],
            ["""PUT /v1/service/providers/gapgpt/key {"key":"sk-a-key-that-the-user-entered","keyVariable":null}"""]
        },
        {
            [nameof(SettingsViewModel.KeyVariable)],
            ["gapgpt", "http://127.0.0.1:9/gapgpt/v1/", "chosen-elsewhere", "", "PROVIDER_API_KEY", "", ""],
            ["""PUT /v1/service/providers/gapgpt/key {"key":null,"keyVariable":"PROVIDER_API_KEY"}"""]
        },
    };

    /// <summary>
    /// Gets what a user changes who names another model with its prices or only one of them, the settings of the runs that another client
    /// changes before the window reads them again, what the window shows then, and the requests of the next saving.
    /// </summary>
    public static TheoryData<string[], string, string[], string[]> EditsThatTheServiceHasInPart => new()
    {
        {
            [nameof(SettingsViewModel.Model), nameof(SettingsViewModel.InputPrice), nameof(SettingsViewModel.OutputPrice)],
            """{"pricing":{"models":{"another":{"inputPerMillionTokens":0.14,"outputPerMillionTokens":0.55}}}}""",
            ["another", "0.14", "0.55"],
            [modelRequest]
        },
        {
            [nameof(SettingsViewModel.Model), nameof(SettingsViewModel.InputPrice), nameof(SettingsViewModel.OutputPrice)],
            """{"model":"another"}""",
            ["another", "0.14", "0.55"],
            ["""PATCH /v1/settings {"pricing":{"models":{"another":{"inputPerMillionTokens":0.14,"outputPerMillionTokens":0.55}}}}"""]
        },
        {
            [nameof(SettingsViewModel.Model), nameof(SettingsViewModel.InputPrice), nameof(SettingsViewModel.OutputPrice)],
            """{"model":"another","pricing":{"models":{"another":{"inputPerMillionTokens":0.14,"outputPerMillionTokens":0.55}}}}""",
            ["another", "0.14", "0.55"],
            []
        },
        {
            [nameof(SettingsViewModel.Model)],
            """{"pricing":{"models":{"another":{"inputPerMillionTokens":1,"outputPerMillionTokens":2}}}}""",
            ["another", "1", "2"],
            [modelRequest]
        },
    };

    /// <summary>
    /// Gets what a user changes, what the window says when the service takes the provider or its key and refuses the settings of the runs,
    /// and the request of the next saving.
    /// </summary>
    public static TheoryData<string[], string, string> EditsThatAreSavedInPart => new()
    {
        {
            [nameof(SettingsViewModel.Address), nameof(SettingsViewModel.Model)],
            "The service saved the provider and its address. It did not save the model.",
            modelRequest
        },
        {
            everything,
            "The service saved the provider, its address and its key. It did not save the model and its prices.",
            requestsForEverything[1]
        },
        {
            [nameof(SettingsViewModel.Key), nameof(SettingsViewModel.InputPrice), nameof(SettingsViewModel.OutputPrice)],
            "The service saved the key of the provider 'gapgpt'. It did not save the prices of the model 'scripted'.",
            pricesRequest
        },
    };

    /// <summary>
    /// Gets what a user changes, the request whose answer does not come, what the window says then, and what the saving sends that follows
    /// after the window read the settings again: when the service did what the request asked for, and when the request did not arrive.
    /// </summary>
    public static TheoryData<string[], string, string, string[], string[]> EditsWithoutAnAnswer => new()
    {
        {
            [nameof(SettingsViewModel.Address)],
            "/provider",
            "The service may have saved the provider and its address.",
            [],
            [addressRequest]
        },
        {
            [nameof(SettingsViewModel.Address), nameof(SettingsViewModel.Model)],
            "/provider",
            "The service may have saved the provider and its address. It did not save the model.",
            [modelRequest],
            [addressRequest, modelRequest]
        },
        {
            [nameof(SettingsViewModel.Address), nameof(SettingsViewModel.Model)],
            "/settings",
            "The service saved the provider and its address. It may have saved the model.",
            [],
            [modelRequest]
        },
        {
            [nameof(SettingsViewModel.Provider), nameof(SettingsViewModel.KeyVariable)],
            "/provider",
            "The service may have saved the provider, its address and its key.",
            [],
            ["""PUT /v1/service/provider {"provider":"local","address":"http://localhost:11434/v1/","key":null,"keyVariable":"PROVIDER_API_KEY"}"""]
        },
        {
            // The service says that it has a key, and not whether it is this one, so the key stays and is sent alone.
            [nameof(SettingsViewModel.Address), nameof(SettingsViewModel.Key)],
            "/provider",
            "The service may have saved the provider, its address and its key.",
            [keyRequest],
            ["""PUT /v1/service/provider {"provider":"gapgpt","address":"http://127.0.0.1:8113/gapgpt/v1/","key":"sk-a-key-that-the-user-entered","keyVariable":null}"""]
        },
        {
            [nameof(SettingsViewModel.Key)],
            "/key",
            "The service may have saved the key of the provider 'gapgpt'.",
            [keyRequest],
            [keyRequest]
        },
        {
            [nameof(SettingsViewModel.KeyVariable)],
            "/key",
            "The service may have saved the key of the provider 'gapgpt'.",
            [],
            [variableRequest]
        },
        {
            [nameof(SettingsViewModel.Model), nameof(SettingsViewModel.InputPrice), nameof(SettingsViewModel.OutputPrice)],
            "/settings",
            "The service may have saved the model and its prices.",
            [],
            [requestsForEverything[1]]
        },
        {
            [nameof(SettingsViewModel.InputPrice), nameof(SettingsViewModel.OutputPrice)],
            "/settings",
            "The service may have saved the prices of the model 'scripted'.",
            [],
            [pricesRequest]
        },
    };

    [Fact]
    public Task Load_Should_ShowTheProviderTheAddressTheModelAndWhetherAKeyIsSet() => Ui(async () =>
    {
        var view = settingsOf(ClientOf(Host));

        view.SaveCommand.CanExecute(null).Should().BeFalse();
        view.TestCommand.CanExecute(null).Should().BeFalse();
        view.RemoveKeyCommand.CanExecute(null).Should().BeFalse();

        await view.LoadAsync();

        view.Problem.Should().BeNull();
        view.Providers.Select(provider => provider.Name).Should().Equal("gapgpt", "openai", "openai-compatible", "local", "anthropic", "google");
        view.Provider!.Name.Should().Be("gapgpt");
        view.Address.Should().Be("http://127.0.0.1:9/gapgpt/v1/");
        view.Model.Should().Be("scripted");
        view.Key.Should().BeEmpty();
        view.KeyVariable.Should().BeEmpty();
        view.KeyState.Should().Be("No key is set.");
        view.SettingsProblem.Should().BeNull();
        view.Notice.Should().BeNull();
        view.Finding.Should().BeNull();
        view.Reached.Should().BeNull();
        view.SaveCommand.CanExecute(null).Should().BeTrue();
        view.TestCommand.CanExecute(null).Should().BeTrue();
        view.RemoveKeyCommand.CanExecute(null).Should().BeTrue();

        // The settings are read again without another list of the providers, which would lose the choice that the list shows.
        var providers = view.Providers;

        await view.LoadAsync();

        view.Providers.Should().BeSameAs(providers);
    });

    [Fact]
    public Task Load_Should_ShowWhatTheServiceHas_InPlaceOfWhatTheUserDidNotSave() => Ui(async () =>
    {
        LineHandler line = new();
        var view = settingsOf(ClientOf(Host, line: line));

        await view.LoadAsync();

        var before = shownBy(view);

        change(view, everything);
        await view.LoadAsync();

        shownBy(view).Should().Equal(before);
        view.Notice.Should().BeNull();

        await view.SaveCommand.ExecuteAsync(null);

        line.Changes.Should().BeEmpty();
    });

    [Theory]
    [MemberData(nameof(Edits))]
    public Task Load_Should_KeepWhatTheUserChanged_WhenItIsNotToBeLost(string[] edited, string[] expected) => Ui(async () =>
    {
        var host = await StartAsync(OptionsOf("kept") with { Environment = variables });
        LineHandler line = new();
        var view = settingsOf(ClientOf(host, line: line));

        await view.LoadAsync();
        change(view, edited);

        var (shown, stateOfKey) = (shownBy(view), view.KeyState);

        await view.LoadAsync(keepsEdits: true);

        view.Problem.Should().BeNull();
        shownBy(view).Should().Equal(shown);
        view.KeyState.Should().Be(stateOfKey);
        view.Notice.Should().Be(edited.Length > 0 ? kept : null);

        // The reading took nothing of it away and added nothing, so the next saving sends the same as without the reading.
        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().BeNull();
        view.Notice.Should().Be(done);
        line.Changes.Should().Equal(expected);
    });

    [Theory]
    [MemberData(nameof(EditsThatStay))]
    public Task Load_Should_ShowWhatAnotherClientChanged_BesideWhatTheUserChanged(string[] edited, string[] expected, string[] requests) => Ui(async () =>
    {
        var host = await StartAsync(OptionsOf("beside") with { Environment = variables });
        LineHandler line = new();
        var view = settingsOf(ClientOf(host, line: line));

        await view.LoadAsync();
        change(view, edited);
        await changeEverythingAsync(ClientOf(host, "console"));
        await view.LoadAsync(keepsEdits: true);

        view.Problem.Should().BeNull();
        shownBy(view).Should().Equal(expected);
        view.Currency.Should().Be("EUR");
        view.Notice.Should().Be(edited.Length > 0 ? kept : null);

        // A key goes to the provider that the user entered it for, whichever the runs call now.
        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().BeNull();
        line.Changes.Should().Equal(requests);
    });

    [Theory]
    [MemberData(nameof(EditsThatTheServiceHasInPart))]
    public Task Load_Should_KeepOnlyWhatTheServiceDoesNotHaveByNow(string[] edited, string changes, string[] expected, string[] requests) => Ui(async () =>
    {
        LineHandler line = new();
        var view = settingsOf(ClientOf(Host, line: line));

        await view.LoadAsync();
        change(view, edited);
        await Other.UpdateSettingsAsync(JsonNode.Parse(changes)!.AsObject(), Token);
        await view.LoadAsync(keepsEdits: true);

        view.Problem.Should().BeNull();
        new[] { view.Model, view.InputPrice, view.OutputPrice }.Should().Equal(expected);
        view.Notice.Should().Be(requests.Length > 0 ? kept : null);

        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().BeNull();
        view.Notice.Should().Be(done);
        line.Changes.Should().Equal(requests);
    });

    [Fact]
    public Task Load_Should_NotSayAnyMoreThatSomethingIsKept_WhenTheServiceHasIt() => Ui(async () =>
    {
        var view = settingsOf(ClientOf(Host));

        await view.LoadAsync();
        change(view, nameof(SettingsViewModel.Model));
        await view.LoadAsync(keepsEdits: true);

        view.Notice.Should().Be(kept);

        await changeElsewhereAsync(nameof(SettingsViewModel.Model));
        await view.LoadAsync(keepsEdits: true);

        view.Notice.Should().Be(done);

        // Reading everything as the service has it says nothing about a saving.
        change(view, nameof(SettingsViewModel.Address));
        await view.LoadAsync(keepsEdits: true);

        view.Notice.Should().Be(kept);

        await view.LoadAsync();

        view.Notice.Should().BeNull();
        view.Address.Should().Be("http://127.0.0.1:9/gapgpt/v1/");
    });

    [Fact]
    public Task Load_Should_LeaveNothingToSave_WhenTheUserTakesBackWhatItKept() => Ui(async () =>
    {
        LineHandler line = new();
        var view = settingsOf(ClientOf(Host, line: line));

        await view.LoadAsync();
        change(view, everything);
        await changeEverythingAsync(Other);
        await view.LoadAsync(keepsEdits: true);

        view.Notice.Should().Be(kept);
        shownBy(view).Should().Equal("gapgpt", "http://127.0.0.1:8113/gapgpt/v1/", "another", key, "", "0.14", "0.55");

        // The user writes back what he found first. That is no change of his, so it does not take the place of what the other client chose.
        (view.Address, view.Key, view.Model) = ("http://127.0.0.1:9/gapgpt/v1/", string.Empty, "scripted");
        (view.InputPrice, view.OutputPrice) = (string.Empty, string.Empty);
        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().BeNull();
        view.Notice.Should().Be(changedElsewhere);
        line.Changes.Should().BeEmpty();
        shownBy(view).Should().Equal("local", "http://127.0.0.1:8114/local/v1/", "chosen-elsewhere", "", "", "", "");
    });

    [Fact]
    public Task Load_Should_KeepTheProviderThatTheUserChose_WhenTheServiceCouldNotDescribeItselfBefore() => Ui(async () =>
    {
        LineHandler line = new() { Cuts = LineHandler.To("/service") };
        var view = settingsOf(ClientOf(Host, line: line));

        // Nothing is shown yet that could be kept.
        await view.LoadAsync(keepsEdits: true);

        view.Provider.Should().BeNull();
        view.Notice.Should().BeNull();

        change(view, nameof(SettingsViewModel.Provider));
        line.Cuts = _ => false;
        await view.LoadAsync(keepsEdits: true);

        view.Problem.Should().BeNull();
        view.Notice.Should().Be(kept);
        shownBy(view).Should().Equal("local", "http://localhost:11434/v1/", "scripted", "", "", "", "");
        view.KeyState.Should().Be(unknownKey);

        await view.SaveCommand.ExecuteAsync(null);

        view.Notice.Should().Be(done);
        line.Changes.Should().Equal(
            """PUT /v1/service/provider {"provider":"local","address":"http://localhost:11434/v1/","key":null,"keyVariable":null}""");
    });

    [Fact]
    public Task Settings_Should_GoOnWithWhatTheUserChanged_InTheNextService() => Ui(async () =>
    {
        var before = settingsOf(ClientOf(Host));

        await Other.ChangeKeyAsync("gapgpt", new(Key: anotherKey), Token);
        await before.LoadAsync();
        change(before, everything);

        LineHandler line = new();
        var view = settingsOf(ClientOf(await StartAsync(OptionsOf("next")), line: line), before);

        // The window shows it already before the next service answers.
        shownBy(view).Should().Equal(shownBy(before));
        view.KeyState.Should().Be("A key is set.");

        await view.LoadAsync(keepsEdits: true);

        view.Problem.Should().BeNull();
        shownBy(view).Should().Equal(shownBy(before));
        view.Providers.Should().Contain(view.Provider!);
        view.Notice.Should().Be(kept);

        // The service before held a key in its memory, and this one does not have it.
        view.KeyState.Should().Be("No key is set.");

        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().BeNull();
        view.Notice.Should().Be(done);
        view.KeyState.Should().Be("A key is set.");
        line.Changes.Should().Equal(requestsForEverything);
    });

    [Theory]
    [InlineData(null, "PROVIDER_API_KEY")]
    [InlineData("ANOTHER_API_KEY", "ANOTHER_API_KEY")]
    public Task Settings_Should_ShowTheVariableOfTheNextService_WhereTheUserEnteredNone(string? entered, string expected) => Ui(async () =>
    {
        var before = settingsOf(ClientOf(Host));
        var next = await StartAsync(OptionsOf("variable") with { Environment = variables });

        await ClientOf(next, "console").ChangeKeyAsync("gapgpt", new(KeyVariable: "PROVIDER_API_KEY"), Token);
        await before.LoadAsync();
        change(before, nameof(SettingsViewModel.Address));
        before.KeyVariable = entered ?? before.KeyVariable;

        var view = settingsOf(ClientOf(next), before);

        await view.LoadAsync(keepsEdits: true);

        view.Notice.Should().Be(kept);
        (view.Address, view.KeyVariable).Should().Be(("http://127.0.0.1:8113/gapgpt/v1/", expected));
        view.KeyState.Should().Be("A key is set. The service reads it from its environment variable PROVIDER_API_KEY.");
    });

    [Theory]
    [InlineData(nameof(SettingsViewModel.LoadAsync), "/service")]
    [InlineData(nameof(SettingsViewModel.LoadAsync), "/settings")]
    [InlineData(nameof(SettingsViewModel.SaveCommand), "/provider")]
    [InlineData(nameof(SettingsViewModel.SaveCommand), "/settings")]
    [InlineData(nameof(SettingsViewModel.SaveCommand), "/service")]
    [InlineData(nameof(SettingsViewModel.TestCommand), "/provider")]
    [InlineData(nameof(SettingsViewModel.RemoveKeyCommand), "/key")]
    public Task Settings_Should_BeBusy_UntilTheAnswersAreThereThatReplaceThem(string asked, string held) => Ui(async () =>
    {
        LineHandler line = new() { HoldsAnswers = true };
        var view = settingsOf(ClientOf(Host, line: line));

        await view.LoadAsync();

        view.IsBusy.Should().BeFalse();

        change(view, everything);
        Models.Enqueue(new ScriptedModel("ok"));

        var (busy, commands) = toldBy(view);
        var (leaving, going) = line.Hold(LineHandler.To(held));
        var request = ask(view, asked);

        await leaving.WaitAsync(LongestWait, Token);

        // Neither the fields nor a command take anything, and the window heard of it.
        view.IsBusy.Should().BeTrue();
        busy.Should().Equal(true);
        commands.Should().Equal(false, false, false);

        going.SetResult();
        await request;

        view.Problem.Should().BeNull();
        view.IsBusy.Should().BeFalse();
        busy.Should().Equal(true, false);
        commands.Should().Equal(true, true, true);
    });

    [Fact]
    public Task Settings_Should_BeBusy_UntilTheLastOfTwoRequestsIsOver() => Ui(async () =>
    {
        LineHandler line = new();
        var view = settingsOf(ClientOf(Host, line: line));

        await view.LoadAsync();
        change(view, nameof(SettingsViewModel.Model));

        var (busy, commands) = toldBy(view);
        var (leaving, going) = line.Hold(LineHandler.To("/settings"));
        var saving = view.SaveCommand.ExecuteAsync(null);

        await leaving.WaitAsync(LongestWait, Token);

        // The user connects again meanwhile, which reads the settings after everything that was asked for before.
        var loading = view.LoadAsync(keepsEdits: true);
        var asked = 0;
        var (reading, read) = line.Hold(request => LineHandler.To("/service")(request) && ++asked == 2);

        going.SetResult();
        await saving;
        await reading.WaitAsync(LongestWait, Token);

        view.IsBusy.Should().BeTrue();
        commands.Should().Equal(false, false, false);

        read.SetResult();
        await loading;

        view.IsBusy.Should().BeFalse();
        busy.Should().Equal(true, true, true, false);
        commands.Should().Equal(true, true, true);
        view.Model.Should().Be("another");
    });

    [Fact]
    public Task Settings_Should_TakeWhatTheUserWrites_WhileTheModelAnswersATest() => Ui(async () =>
    {
        LineHandler line = new();
        var view = settingsOf(ClientOf(Host, line: line));

        await view.LoadAsync();
        Models.Enqueue(new ScriptedModel("ok"));

        var (leaving, going) = line.Hold(LineHandler.To("/check"));
        var testing = view.TestCommand.ExecuteAsync(null);

        await leaving.WaitAsync(LongestWait, Token);

        // A model can take minutes for its answer, and what comes then replaces nothing. Only a second test waits for the first one.
        view.IsBusy.Should().BeFalse();
        commandsOf(view).Should().Equal(true, false, true);

        change(view, everything);
        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().BeNull();
        view.Notice.Should().Be(done);
        change(view, nameof(SettingsViewModel.KeyVariable));

        going.SetResult();
        await testing;

        view.Problem.Should().BeNull();
        view.Notice.Should().Be(changedMeanwhile);
        view.Finding.Should().BeNull();
        shownBy(view).Should().Equal("gapgpt", "http://127.0.0.1:8113/gapgpt/v1/", "another", "", "PROVIDER_API_KEY", "0.14", "0.55");
        line.Changes.Should().Equal(["POST /v1/service/check", .. requestsForEverything]);
    });

    [Fact]
    public Task Settings_Should_TakeWhatTheUserWrites_WhileOthersAreReadThatDependOnThem() => Ui(async () =>
    {
        TaskCompletionSource asked = new();
        TaskCompletionSource read = new();
        SettingsViewModel view = new(ClientOf(Host), new(), Unreachable.Add, () =>
        {
            asked.SetResult();

            return read.Task;
        });

        await view.LoadAsync();
        change(view, nameof(SettingsViewModel.Model));

        var saving = view.SaveCommand.ExecuteAsync(null);

        await asked.Task.WaitAsync(LongestWait, Token);

        // What the service has is shown already, so nothing comes any more that replaces what the user writes now.
        view.Notice.Should().Be(done);
        view.IsBusy.Should().BeFalse();

        change(view, nameof(SettingsViewModel.Address), nameof(SettingsViewModel.Key));
        read.SetResult();
        await saving;

        shownBy(view).Should().Equal("gapgpt", "http://127.0.0.1:8113/gapgpt/v1/", "another", key, "", "", "");
    });

    [Fact]
    public Task Save_Should_SendTheProviderItsAddressItsKeyAndTheModelToTheService() => Ui(async () =>
    {
        var view = settingsOf(ClientOf(Host));

        await view.LoadAsync();

        view.Provider = view.Providers.Single(provider => provider.Name == "local");

        // Another provider has another address and another key.
        view.Address.Should().Be("http://localhost:11434/v1/");

        view.Address = "http://127.0.0.1:8113/local/v1";
        view.Model = "  qwen3-coder  ";
        view.Key = $"  {key}  ";
        view.KeyVariable = "IGNORED_API_KEY";
        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().BeNull();
        view.Notice.Should().Be("The settings are saved. The runs that start from now on use them.");
        view.Address.Should().Be("http://127.0.0.1:8113/local/v1/");
        view.Model.Should().Be("qwen3-coder");
        view.Key.Should().BeEmpty();
        view.KeyVariable.Should().BeEmpty();
        view.KeyState.Should().Be("A key is set.");

        var service = await Other.GetServiceAsync(Token);

        service.Provider.Should().Be("local");
        service.Address.Should().Be("http://127.0.0.1:8113/local/v1/");
        service.Model.Should().Be("qwen3-coder");
        service.KeySet.Should().BeTrue();
        service.KeyVariable.Should().BeNull();
        (await Other.GetSettingsAsync(Token)).Changes.ToJsonString().Should().Be("""{"model":"qwen3-coder"}""");
    });

    [Fact]
    public Task Save_Should_NameTheVariableThatHoldsTheKey_AndKeepTheOtherChangesOfTheSettings() => Ui(async () =>
    {
        var host = await StartAsync(OptionsOf("variable") with { Environment = variables });
        var client = ClientOf(host);
        var view = settingsOf(client);

        await client.ChangeSettingsAsync(new() { ["maxIterations"] = 7 }, Token);
        await view.LoadAsync();

        view.KeyVariable = " PROVIDER_API_KEY ";
        view.Model = " ";
        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().BeNull();
        view.KeyVariable.Should().Be("PROVIDER_API_KEY");
        view.KeyState.Should().Be("A key is set. The service reads it from its environment variable PROVIDER_API_KEY.");

        // A model that the user did not name is left as it is.
        view.Model.Should().Be("scripted");
        (await client.GetSettingsAsync(Token)).Changes.ToJsonString().Should().Be("""{"maxIterations":7}""");

        // The service reads the variable already, so the next change does not name it again, and the key stays.
        view.Model = "other";
        await view.SaveCommand.ExecuteAsync(null);

        view.KeyState.Should().Be("A key is set. The service reads it from its environment variable PROVIDER_API_KEY.");
        (await client.GetSettingsAsync(Token)).Changes.ToJsonString().Should().Be("""{"maxIterations":7,"model":"other"}""");

        await view.RemoveKeyCommand.ExecuteAsync(null);

        view.Notice.Should().Be("The service holds no key for the provider any more.");
        view.KeyState.Should().Be("No key is set.");
        view.KeyVariable.Should().BeEmpty();
        (await client.GetServiceAsync(Token)).KeySet.Should().BeFalse();
    });

    [Fact]
    public Task Save_Should_KeepWhatAnotherClientChanges_WhileItIsOnItsWay() => Ui(async () =>
    {
        TaskCompletionSource leaving = new();
        TaskCompletionSource release = new();
        LineHandler line = new() { Release = release.Task };
        var view = settingsOf(ClientOf(Host, line: line));

        await view.LoadAsync();

        // The other client changes a setting at the last moment: the application read everything that it reads before its own change.
        line.Holds = request =>
        {
            if (request.Method == HttpMethod.Get || !LineHandler.To("/settings")(request))
            {
                return false;
            }

            leaving.TrySetResult();

            return true;
        };
        view.Model = "other";
        view.InputPrice = "0.14";
        view.OutputPrice = "0.55";

        var saving = view.SaveCommand.ExecuteAsync(null);

        await leaving.Task.WaitAsync(LongestWait, Token);
        await Other.ChangeSettingsAsync(
            JsonNode.Parse("""{ "maxIterations": 7, "pricing": { "currency": "EUR" } }""")!.AsObject(),
            Token);
        release.SetResult();
        await saving;

        view.Problem.Should().BeNull();
        (view.Model, view.InputPrice, view.OutputPrice, view.Currency).Should().Be(("other", "0.14", "0.55", "EUR"));
        (await Other.GetSettingsAsync(Token)).Changes.ToJsonString().Should().Be(
            """{"maxIterations":7,"pricing":{"currency":"EUR","models":{"other":{"inputPerMillionTokens":0.14,"outputPerMillionTokens":0.55}}},"model":"other"}""");
    });

    [Fact]
    public Task Save_Should_SendWhatWasThere_WhenTheUserAskedForIt() => Ui(async () =>
    {
        LineHandler line = new();
        var view = settingsOf(ClientOf(Host, line: line));

        await view.LoadAsync();
        change(view, everything);

        var (leaving, going) = line.Hold(LineHandler.To("/provider"));
        var saving = view.SaveCommand.ExecuteAsync(null);

        await leaving.WaitAsync(LongestWait, Token);

        // The window takes nothing now. Whatever writes here all the same is no part of what is saved, and no key gets to another provider with it.
        view.Model = "later";
        view.InputPrice = "3";
        view.OutputPrice = "4";
        view.Provider = view.Providers.Single(provider => provider.Name == "openai");
        view.Key = anotherKey;
        going.SetResult();
        await saving;

        view.Problem.Should().BeNull();
        line.Changes.Should().Equal(requestsForEverything);

        // The window does not show what is not saved as if it were.
        view.Notice.Should().Be(done);
        shownBy(view).Should().Equal("gapgpt", "http://127.0.0.1:8113/gapgpt/v1/", "another", "", "", "0.14", "0.55");
    });

    [Theory]
    [MemberData(nameof(Edits))]
    public Task Save_Should_SendWhatTheUserChanged_AndNothingElse(string[] edited, string[] expected) => Ui(async () =>
    {
        var host = await StartAsync(OptionsOf("edited") with { Environment = variables });
        LineHandler line = new();
        var view = settingsOf(ClientOf(host, line: line));

        await view.LoadAsync();

        change(view, edited);
        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().BeNull();
        view.Notice.Should().Be(done);
        line.Changes.Should().Equal(expected);

        // The service has what is shown now, so the same settings are no change any more.
        line.Changes.Clear();
        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().BeNull();
        view.Notice.Should().Be(done);
        line.Changes.Should().BeEmpty();
        saved.Should().Be(2);
    });

    [Fact]
    public Task Save_Should_KeepTheModelThatAnotherClientChose_WhenOnlyItsPriceWasEdited() => Ui(async () =>
    {
        var view = settingsOf(ClientOf(Host));

        await view.LoadAsync();

        view.InputPrice = "0.14";
        view.OutputPrice = "0.55";
        await Other.UpdateSettingsAsync(new() { ["model"] = "other" }, Token);
        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().BeNull();
        (await Other.GetSettingsAsync(Token)).Changes.ToJsonString().Should().Be(
            """{"model":"other","pricing":{"models":{"scripted":{"inputPerMillionTokens":0.14,"outputPerMillionTokens":0.55}}}}""");

        // The application shows the choice of the other client, whose model has no price yet, and says why it shows another model than before.
        (view.Model, view.InputPrice, view.OutputPrice).Should().Be(("other", "", ""));
        view.Notice.Should().Be(changedElsewhere);
    });

    [Theory]
    [MemberData(nameof(EditsAfterAnotherClient))]
    public Task Save_Should_KeepWhatAnotherClientChanged_WhereTheUserChangedNothing(string[] edited, string expected) => Ui(async () =>
    {
        var host = await StartAsync(OptionsOf("shared") with { Environment = variables });
        var other = ClientOf(host, "console");
        var view = settingsOf(ClientOf(host));

        await view.LoadAsync();

        change(view, edited);
        await changeEverythingAsync(other);
        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().BeNull();

        var service = await other.GetServiceAsync(Token);

        (service.Provider, service.Address, service.KeySet).Should().Be(("local", "http://127.0.0.1:8114/local/v1/", true));
        service.KeyVariable.Should().BeNull();
        (await other.GetSettingsAsync(Token)).Changes.ToJsonString().Should().Be(expected);

        // The application shows what the runs use now, and says why it is not what it showed before.
        (view.Provider!.Name, view.Address, view.Currency).Should().Be(("local", "http://127.0.0.1:8114/local/v1/", "EUR"));
        view.Model.Should().Be(service.Model);
        (view.Key, view.KeyVariable, view.KeyState).Should().Be(("", "", "A key is set."));
        view.Notice.Should().Be(changedElsewhere);

        // A key belongs to the provider that the user entered it for, whichever the runs call now.
        var entered = edited.Contains(nameof(SettingsViewModel.Key)) || edited.Contains(nameof(SettingsViewModel.KeyVariable));

        (await other.ChangeProviderAsync(new("gapgpt"), Token)).KeySet.Should().Be(entered);
    });

    [Theory]
    [InlineData("no address", false, "The address 'no address' is no address of a service on HTTP or HTTPS.")]
    [InlineData("http://127.0.0.1:8113/gapgpt/v1/", true, "The agent service cannot be reached.")]
    public Task Save_Should_KeepWhatTheUserWrote_WhenTheServiceDidNotTakeIt(string address, bool isLost, string expected) => Ui(async () =>
    {
        LineHandler line = new();
        var view = settingsOf(ClientOf(Host, line: line));

        await view.LoadAsync();
        change(view, everything);
        view.Address = address;
        line.Cuts = request => isLost && LineHandler.To("/provider")(request);

        var written = shownBy(view);
        var (busy, commands) = toldBy(view);

        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().Be(expected);
        view.Notice.Should().Be(isLost
            ? "The service may have saved the provider, its address and its key. It did not save the model and its prices. Connect again to see what it has."
            : unsaved);
        shownBy(view).Should().Equal(written);
        busy.Should().Equal(true, false);
        commands.Should().Equal(true, true, true);
        saved.Should().Be(0);

        // The user corrects the address, or the service can be reached again. Nothing has to be written another time, and neither has the key.
        line.Cuts = _ => false;
        line.Changes.Clear();
        change(view, nameof(SettingsViewModel.Address));
        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().BeNull();
        view.Notice.Should().Be(done);
        line.Changes.Should().Equal(requestsForEverything);
    });

    [Fact]
    public Task Save_Should_KeepTheRest_WhenTheServiceIsLostAfterItTookTheProvider() => Ui(async () =>
    {
        LineHandler line = new();
        var view = settingsOf(ClientOf(Host, line: line));

        await view.LoadAsync();
        change(view, everything);
        line.Cuts = LineHandler.To("/settings");

        var (busy, commands) = toldBy(view);

        await view.SaveCommand.ExecuteAsync(null);

        // The service has the key, so it is not shown any more. The model and its prices are not saved: the line broke before they were sent.
        view.Problem.Should().Be("The agent service cannot be reached.");
        view.Notice.Should().Be(
            "The service saved the provider, its address and its key. It did not save the model and its prices. Correct the problem and save again.");
        shownBy(view).Should().Equal("gapgpt", "http://127.0.0.1:8113/gapgpt/v1/", "another", "", "", "0.14", "0.55");
        view.KeyState.Should().Be("A key is set.");
        busy.Should().Equal(true, false);
        commands.Should().Equal(true, true, true);

        line.Cuts = _ => false;
        line.Changes.Clear();
        await view.LoadAsync(keepsEdits: true);
        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().BeNull();
        view.Notice.Should().Be(done);
        line.Changes.Should().Equal(requestsForEverything[1]);
    });

    [Fact]
    public Task Save_Should_NotSendAgainWhatTheServiceTook_WhenItRefusedTheRest() => Ui(async () =>
    {
        LineHandler line = new();
        var view = settingsOf(ClientOf(Host, line: line));

        await view.LoadAsync();

        // Somebody writes a setting into the configuration file that the agent refuses, so the service takes the provider and no other setting.
        await File.WriteAllTextAsync(SettingsFile, """{ "model": "scripted", "maxIterations": -1 }""", Token);
        view.Address = "http://127.0.0.1:8113/gapgpt/v1/";
        view.Key = key;
        view.Model = "another";
        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().Contain("maxIterations");
        view.Notice.Should().Be(
            "The service saved the provider, its address and its key. It did not save the model. Correct the problem and save again.");
        (view.Address, view.Key, view.KeyState, view.Model).Should().Be(("http://127.0.0.1:8113/gapgpt/v1/", "", "A key is set.", "another"));
        view.IsBusy.Should().BeFalse();
        commandsOf(view).Should().Equal(true, true, true);

        // The file is repaired, and another client chooses another provider before the user saves the rest.
        await File.WriteAllTextAsync(SettingsFile, """{ "model": "scripted" }""", Token);
        await Other.ChangeProviderAsync(new("local"), Token);
        line.Changes.Clear();
        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().BeNull();
        view.Notice.Should().Be(changedElsewhere);
        line.Changes.Should().Equal("""PATCH /v1/settings {"model":"another"}""");
        (view.Provider!.Name, view.Model).Should().Be(("local", "another"));
    });

    [Theory]
    [MemberData(nameof(EditsThatAreSavedInPart))]
    public Task Save_Should_SayWhichSettingsWereSaved_WhenTheRestWasRefused(string[] edited, string expected, string rest) => Ui(async () =>
    {
        LineHandler line = new();
        var view = settingsOf(ClientOf(Host, line: line));

        await view.LoadAsync();
        change(view, edited);

        // Somebody writes a setting into the configuration file that the agent refuses, so the service takes no other setting of the runs.
        await File.WriteAllTextAsync(SettingsFile, """{ "model": "scripted", "maxIterations": -1 }""", Token);
        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().Contain("maxIterations");
        view.Notice.Should().Be($"{expected} Correct the problem and save again.");
        $"{view.Problem} {view.Notice}".Should().NotContain(key);
        saved.Should().Be(0);
        Unreachable.Should().BeEmpty();

        // The words are true: another client sees the first part and nothing of the second one.
        var service = await Other.GetServiceAsync(Token);

        service.Address.Should().Be(edited.Contains(nameof(SettingsViewModel.Address)) ? "http://127.0.0.1:8113/gapgpt/v1/" : "http://127.0.0.1:9/gapgpt/v1/");
        service.KeySet.Should().Be(edited.Contains(nameof(SettingsViewModel.Key)));
        (await Other.GetSettingsAsync(Token)).Changes.Should().BeEmpty();

        // The file is repaired, and only what is not saved yet is sent.
        await File.WriteAllTextAsync(SettingsFile, """{ "model": "scripted" }""", Token);
        line.Changes.Clear();
        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().BeNull();
        view.Notice.Should().Be(done);
        saved.Should().Be(1);
        line.Changes.Should().Equal(rest);
    });

    [Theory]
    [MemberData(nameof(EditsWithoutAnAnswer))]
    public Task Save_Should_NotClaimThatNothingChanged_WhenTheAnswerWasLost(
        string[] edited,
        string lost,
        string expected,
        string[] restAfterItArrived,
        string[] restAfterItDidNot) => Ui(async () =>
    {
        foreach (var (arrives, rest) in new[] { (true, restAfterItArrived), (false, restAfterItDidNot) })
        {
            LineHandler line = new();
            var host = await StartAsync(OptionsOf($"arrives-{arrives}") with { Environment = variables });
            var view = settingsOf(ClientOf(host, line: line));

            await view.LoadAsync();
            change(view, edited);

            // The line breaks before the answer comes back, or already before the request arrives. The application cannot tell which it was.
            if (arrives)
            {
                line.Loses = LineHandler.Changing(lost);
            }
            else
            {
                line.Cuts = LineHandler.Changing(lost);
            }

            Unreachable.Clear();
            await view.SaveCommand.ExecuteAsync(null);

            view.Problem.Should().Be(unreachable);
            view.Notice.Should().Be($"{expected} Connect again to see what it has.");
            $"{view.Problem} {view.Notice}".Should().NotContain(key);
            Unreachable.Should().Equal(unreachable);

            // The user connects again, and the window sees what the service has.
            line.Loses = _ => false;
            line.Cuts = _ => false;
            line.Changes.Clear();
            await view.LoadAsync(keepsEdits: true);

            view.Problem.Should().BeNull();
            view.Notice.Should().Be(rest.Length > 0 ? kept : done);

            await view.SaveCommand.ExecuteAsync(null);

            view.Problem.Should().BeNull();
            view.Notice.Should().Be(done);
            line.Changes.Should().Equal(rest);
        }

        // Neither the lost savings nor the readings count as savings.
        saved.Should().Be(2);
    });

    [Theory]
    [InlineData("/service", true)]
    [InlineData("/service", false)]
    [InlineData("/settings", true)]
    [InlineData("/settings", false)]
    public Task Save_Should_NotSendTheModelAgain_WhenOnlyTheRefreshFailed(string refresh, bool isLost) => Ui(async () =>
    {
        LineHandler line = new();
        var view = settingsOf(ClientOf(Host, line: line));

        await view.LoadAsync();
        change(view, nameof(SettingsViewModel.Model));

        if (isLost)
        {
            line.Cuts = LineHandler.Reading(refresh);
        }
        else
        {
            line.Fails = LineHandler.Reading(refresh);
        }

        await view.SaveCommand.ExecuteAsync(null);

        // The service took the model. Only what the window shows is not read again, and that is what it says.
        view.Problem.Should().Be(isLost ? unreachable : "The agent service answered with the status 500.");
        view.Notice.Should().Be(unread);
        saved.Should().Be(1);
        Unreachable.Should().HaveCount(isLost ? 1 : 0);
        line.Changes.Should().Equal(modelRequest);

        // Another client chooses another model, and the user connects again. The window goes along, and the next saving leaves it alone.
        await Other.UpdateSettingsAsync(new() { ["model"] = "chosen-elsewhere" }, Token);
        line.Cuts = _ => false;
        line.Fails = _ => false;
        line.Changes.Clear();
        await view.LoadAsync(keepsEdits: true);

        view.Problem.Should().BeNull();
        view.Notice.Should().Be(changedElsewhere);
        view.Model.Should().Be("chosen-elsewhere");

        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().BeNull();
        line.Changes.Should().BeEmpty();
        (await Other.GetServiceAsync(Token)).Model.Should().Be("chosen-elsewhere");
    });

    [Fact]
    public Task Save_Should_NotSendThePriceAgain_WhenOnlyTheRefreshFailed() => Ui(async () =>
    {
        const string corrected = """{"pricing":{"models":{"scripted":{"inputPerMillionTokens":1,"outputPerMillionTokens":2}}}}""";

        LineHandler line = new();
        var view = settingsOf(ClientOf(Host, line: line));

        await view.LoadAsync();
        change(view, nameof(SettingsViewModel.InputPrice), nameof(SettingsViewModel.OutputPrice));
        line.Cuts = LineHandler.Reading("/service");
        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().Be(unreachable);
        view.Notice.Should().Be(unread);
        line.Changes.Should().Equal(pricesRequest);

        // Another client corrects the prices, and the user saves again before the window has read anything.
        await Other.UpdateSettingsAsync(JsonNode.Parse(corrected)!.AsObject(), Token);
        line.Cuts = _ => false;
        line.Changes.Clear();
        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().BeNull();
        line.Changes.Should().BeEmpty();
        (view.InputPrice, view.OutputPrice).Should().Be(("1", "2"));
        (await Other.GetSettingsAsync(Token)).Changes.ToJsonString().Should().Be(corrected);
    });

    [Fact]
    public Task Save_Should_SayThatOnlyTheRefreshFailed_WhenTheChangesWereAccepted() => Ui(async () =>
    {
        LineHandler line = new();
        var view = settingsOf(ClientOf(Host, line: line));

        await view.LoadAsync();
        change(view, everything);
        line.Cuts = LineHandler.Reading("/service");

        var (busy, commands) = toldBy(view);

        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().Be(unreachable);
        view.Notice.Should().Be(unread);
        saved.Should().Be(1);
        line.Changes.Should().Equal(requestsForEverything);

        // What the service answered to the changes is shown, so the key is gone from its field.
        shownBy(view).Should().Equal("gapgpt", "http://127.0.0.1:8113/gapgpt/v1/", "another", "", "", "0.14", "0.55");
        view.KeyState.Should().Be("A key is set.");
        busy.Should().Equal(true, false);
        commands.Should().Equal(true, true, true);

        // Everything is saved, so the next saving only reads what could not be read before.
        line.Cuts = _ => false;
        line.Changes.Clear();
        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().BeNull();
        view.Notice.Should().Be(done);
        line.Changes.Should().BeEmpty();
    });

    [Theory]
    [InlineData(nameof(SettingsViewModel.SaveCommand), done)]
    [InlineData(nameof(SettingsViewModel.LoadAsync), null)]
    public Task Save_Should_NotClaimThatNothingChanged_WhenTheServiceFailedAfterTheChange(string next, string? expected) => Ui(async () =>
    {
        LineHandler line = new() { Fails = LineHandler.Changing("/settings") };
        var view = settingsOf(ClientOf(Host, line: line));

        await view.LoadAsync();
        change(view, nameof(SettingsViewModel.Model));
        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().Be("The agent service answered with the status 500.");
        view.Notice.Should().Be("The service may have saved the model. Save again, or open the settings again to see what it has.");
        saved.Should().Be(0);
        Unreachable.Should().BeEmpty();

        // Both ways that the window names lead on.
        line.Fails = _ => false;
        await ask(view, next);

        view.Problem.Should().BeNull();
        view.Notice.Should().Be(expected);
        view.Model.Should().Be("another");
        (await Other.GetServiceAsync(Token)).Model.Should().Be("another");
    });

    [Fact]
    public Task Save_Should_SayThatTheSettingsWereChangedElsewhere_AlsoWhenItCouldNotFinish() => Ui(async () =>
    {
        LineHandler line = new();
        var view = settingsOf(ClientOf(Host, line: line));

        await view.LoadAsync();

        // The key goes to the provider that it is for, and the answer names the one that the runs call by now.
        change(view, nameof(SettingsViewModel.Key), nameof(SettingsViewModel.Model));
        await Other.ChangeProviderAsync(new("local"), Token);
        line.Cuts = LineHandler.Changing("/settings");
        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().Be(unreachable);
        view.Notice.Should().Be(
            "The service saved the key of the provider 'gapgpt'. It may have saved the model. Connect again to see what it has." + elsewhere);
        shownBy(view).Should().Equal("local", "http://localhost:11434/v1/", "another", "", "", "", "");

        // A price goes to the model that it is for, and the answer names the one that the runs call by now.
        line.Cuts = _ => false;
        await view.LoadAsync();
        change(view, nameof(SettingsViewModel.InputPrice), nameof(SettingsViewModel.OutputPrice));
        await Other.UpdateSettingsAsync(new() { ["model"] = "chosen-elsewhere" }, Token);
        line.Cuts = LineHandler.Reading("/service");
        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().Be(unreachable);
        view.Notice.Should().Be(unread + elsewhere);
        view.Model.Should().Be("chosen-elsewhere");
    });

    [Theory]
    [InlineData("http://127.0.0.1:8113/gapgpt/v1", "http://127.0.0.1:8113/gapgpt/v1/", "0.140", "0.55")]
    [InlineData(" HTTP://127.0.0.1:8113/gapgpt/v1/ ", "http://127.0.0.1:8113/gapgpt/v1/", " 0.14", ".55")]
    [InlineData("", "https://api.gapgpt.app/v1/", "\u06F0\u066B\u06F1\u06F4", "0.5500")]
    public Task Save_Should_KnowWhatItSent_HoweverTheUserWroteIt(string address, string expected, string input, string output) => Ui(async () =>
    {
        LineHandler line = new() { Loses = request => request.Method != HttpMethod.Get };
        var view = settingsOf(ClientOf(Host, line: line));

        await view.LoadAsync();

        // The service has the address and the price after each saving, but its answers are lost.
        view.Address = address;
        await view.SaveCommand.ExecuteAsync(null);
        await view.LoadAsync(keepsEdits: true);

        view.Notice.Should().Be(done);
        view.Address.Should().Be(expected);

        (view.InputPrice, view.OutputPrice) = (input, output);
        await view.SaveCommand.ExecuteAsync(null);
        await view.LoadAsync(keepsEdits: true);

        view.Notice.Should().Be(done);
        (view.InputPrice, view.OutputPrice).Should().Be(("0.14", "0.55"));

        // Another way to write the same is no change either, so nothing is sent.
        line.Changes.Clear();
        view.Address = address;
        (view.InputPrice, view.OutputPrice) = (input, output);
        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().BeNull();
        line.Changes.Should().BeEmpty();
        (view.Address, view.InputPrice, view.OutputPrice).Should().Be((expected, "0.14", "0.55"));
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task Settings_Should_CompareALostSavingWithTheNextService(bool arrives) => Ui(async () =>
    {
        var options = OptionsOf("restarted") with { Address = null };
        var first = await StartAsync(options);
        LineHandler line = new();
        var before = settingsOf(ClientOf(first, line: line));

        await before.LoadAsync();
        change(before, nameof(SettingsViewModel.Address), nameof(SettingsViewModel.Model));

        if (arrives)
        {
            line.Loses = LineHandler.Changing("/settings");
        }
        else
        {
            line.Cuts = LineHandler.Changing("/settings");
        }

        await before.SaveCommand.ExecuteAsync(null);

        before.Notice.Should().Be("The service saved the provider and its address. It may have saved the model. Connect again to see what it has.");

        // The service that ended kept what it took on the disk, and the one that starts in its place reads it.
        await first.DisposeAsync();

        LineHandler next = new();
        var view = settingsOf(ClientOf(await StartAsync(options), line: next), before);

        await view.LoadAsync(keepsEdits: true);

        view.Problem.Should().BeNull();
        view.Notice.Should().Be(arrives ? null : kept);
        (view.Address, view.Model).Should().Be(("http://127.0.0.1:8113/gapgpt/v1/", "another"));

        await view.SaveCommand.ExecuteAsync(null);

        view.Notice.Should().Be(done);
        next.Changes.Should().Equal(arrives ? [] : [modelRequest]);
    });

    [Fact]
    public Task Save_Should_SendTheChoiceOfTheUser_WhenTheServiceCouldNotDescribeItselfBefore() => Ui(async () =>
    {
        LineHandler line = new() { Cuts = LineHandler.To("/service") };
        var view = settingsOf(ClientOf(Host, line: line));

        await view.LoadAsync();

        view.Problem.Should().Be("The agent service cannot be reached.");
        view.Provider.Should().BeNull();

        line.Cuts = _ => false;
        view.Provider = view.Providers.Single(provider => provider.Name == "local");
        await view.RemoveKeyCommand.ExecuteAsync(null);
        await view.SaveCommand.ExecuteAsync(null);

        // The model is shown for the first time, so it is no other one than before.
        view.Problem.Should().BeNull();
        view.Notice.Should().Be(done);
        (view.Provider!.Name, view.Address, view.Model).Should().Be(("local", "http://localhost:11434/v1/", "scripted"));
        line.Changes.Should().Equal(
            """PUT /v1/service/providers/local/key {"key":"","keyVariable":null}""",
            """PUT /v1/service/provider {"provider":"local","address":"http://localhost:11434/v1/","key":null,"keyVariable":null}""");
    });

    [Fact]
    public Task Save_Should_NotAskForTheVariableAgain_WhenItHoldsNoKeyAnyMore() => Ui(async () =>
    {
        var options = OptionsOf("emptied") with { Address = null, Environment = variables };
        var first = await StartAsync(options);

        await ClientOf(first).ChangeProviderAsync(new("gapgpt", KeyVariable: "PROVIDER_API_KEY"), Token);
        await first.DisposeAsync();

        // The service starts again on a computer whose variable is gone, and says that it would read the key from there.
        LineHandler line = new();
        var view = settingsOf(ClientOf(await StartAsync(options with { Environment = new Dictionary<string, string>() }), line: line));

        await view.LoadAsync();

        view.KeyVariable.Should().Be("PROVIDER_API_KEY");
        view.KeyState.Should().Be("No key is set. The service reads it from its environment variable PROVIDER_API_KEY.");

        // The user did not touch the variable, so the service does not refuse the model because of it.
        view.Model = "another";
        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().BeNull();
        view.Notice.Should().Be(done);
        line.Changes.Should().Equal("""PATCH /v1/settings {"model":"another"}""");
    });

    [Fact]
    public Task RemoveKey_Should_ChangeNothingButTheKey() => Ui(async () =>
    {
        var view = settingsOf(ClientOf(Host));

        await Other.ChangeProviderAsync(new("gapgpt", "http://127.0.0.1:9/gapgpt/v1/", Key: key), Token);
        await view.LoadAsync();

        view.KeyState.Should().Be("A key is set.");

        // The user changed other settings that are not saved yet, and another client gave the provider another address.
        view.Model = "another";
        view.InputPrice = "0.14";
        await Other.ChangeProviderAsync(new("gapgpt", "http://127.0.0.1:8114/gapgpt/v1/"), Token);
        await view.RemoveKeyCommand.ExecuteAsync(null);

        view.Problem.Should().BeNull();

        var service = await Other.GetServiceAsync(Token);

        (service.Address, service.KeySet, service.Model).Should().Be(("http://127.0.0.1:8114/gapgpt/v1/", false, "scripted"));

        // What the user did not save yet is still there.
        (view.Address, view.Model, view.InputPrice).Should().Be(("http://127.0.0.1:9/gapgpt/v1/", "another", "0.14"));
        view.KeyState.Should().Be("No key is set.");
        view.Notice.Should().Be("The service holds no key for the provider any more.");

        // The address that is shown is the one before, and the user did not write it, so it is not saved with the rest.
        view.OutputPrice = "0.55";
        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().BeNull();
        view.Notice.Should().Be(changedElsewhere);
        (view.Address, view.Model, view.InputPrice, view.OutputPrice).Should().Be(("http://127.0.0.1:8114/gapgpt/v1/", "another", "0.14", "0.55"));
        (await Other.GetServiceAsync(Token)).Address.Should().Be("http://127.0.0.1:8114/gapgpt/v1/");
    });

    [Theory]
    [InlineData(nameof(SettingsViewModel.Key), key, "", """PUT /v1/service/providers/gapgpt/key {"key":"sk-a-key-that-the-user-entered","keyVariable":null}""")]
    [InlineData(nameof(SettingsViewModel.KeyVariable), "", "PROVIDER_API_KEY", """PUT /v1/service/providers/gapgpt/key {"key":null,"keyVariable":"PROVIDER_API_KEY"}""")]
    public Task RemoveKey_Should_KeepTheOneThatTheUserEnteredForItsPlace(string setting, string entered, string variable, string expected) => Ui(async () =>
    {
        var host = await StartAsync(OptionsOf("replaced") with { Environment = variables });
        LineHandler line = new();
        var view = settingsOf(ClientOf(host, line: line));

        await ClientOf(host, "console").ChangeKeyAsync("gapgpt", new(Key: anotherKey), Token);
        await view.LoadAsync();
        change(view, setting);
        await view.RemoveKeyCommand.ExecuteAsync(null);

        view.Problem.Should().BeNull();
        view.Notice.Should().Be("The service holds no key for the provider any more.");
        (view.Key, view.KeyVariable, view.KeyState).Should().Be((entered, variable, "No key is set."));

        line.Changes.Clear();
        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().BeNull();
        view.KeyState.Should().StartWith("A key is set.");
        line.Changes.Should().Equal(expected);
    });

    [Theory]
    [InlineData(true, unreachable)]
    [InlineData(false, "The agent service answered with the status 500.")]
    public Task RemoveKey_Should_NotClaimThatTheKeyIsStillThere_WhenTheAnswerIsMissing(bool isLost, string expected) => Ui(async () =>
    {
        LineHandler line = new();
        var view = settingsOf(ClientOf(Host, line: line));

        await Other.ChangeKeyAsync("gapgpt", new(Key: key), Token);
        await view.LoadAsync();

        if (isLost)
        {
            line.Loses = LineHandler.Changing("/key");
        }
        else
        {
            line.Fails = LineHandler.Changing("/key");
        }

        await view.RemoveKeyCommand.ExecuteAsync(null);

        view.Problem.Should().Be(
            expected + " The service may have removed the key all the same. Connect again or open the settings again to see whether it has one.");
        view.Notice.Should().BeNull();
        Unreachable.Should().Equal(isLost ? [unreachable] : []);

        line.Loses = _ => false;
        line.Fails = _ => false;
        await view.LoadAsync(keepsEdits: true);

        view.Problem.Should().BeNull();
        view.KeyState.Should().Be("No key is set.");
    });

    [Fact]
    public Task RemoveKey_Should_BeAboutTheProviderThatWasShown_WhenTheUserChoosesAnotherOneMeanwhile() => Ui(async () =>
    {
        TaskCompletionSource release = new();
        LineHandler line = new() { Holds = request => request.Method != HttpMethod.Get, Release = release.Task };
        var view = settingsOf(ClientOf(Host, line: line));

        await Other.ChangeProviderAsync(new("gapgpt", "http://127.0.0.1:9/gapgpt/v1/", Key: key), Token);
        await view.LoadAsync();

        var shown = view.Provider;
        var removing = view.RemoveKeyCommand.ExecuteAsync(null);

        view.Provider = view.Providers.Single(provider => provider.Name == "openai");
        view.Key = "sk-a-key-of-the-other-provider";
        release.SetResult();
        await removing;

        // What the user enters for the other provider is not saved yet, and has nothing to do with the key that was removed.
        view.Problem.Should().BeNull();
        (view.Provider!.Name, view.Key, view.KeyState).Should().Be(("openai", "sk-a-key-of-the-other-provider", unknownKey));

        view.Provider = shown;

        view.KeyState.Should().Be("No key is set.");

        var service = await Other.GetServiceAsync(Token);

        (service.Provider, service.KeySet).Should().Be(("gapgpt", false));
    });

    [Fact]
    public Task Provider_Should_ShowWhatTheServiceHasForIt_WhenTheUserComesBackToIt() => Ui(async () =>
    {
        var host = await StartAsync(OptionsOf("back") with { Environment = variables });
        LineHandler line = new();
        var client = ClientOf(host, line: line);
        var view = settingsOf(client);

        await ClientOf(host, "console").ChangeProviderAsync(new("gapgpt", "http://127.0.0.1:8113/gapgpt/v1/", KeyVariable: "PROVIDER_API_KEY"), Token);
        await view.LoadAsync();

        var called = view.Provider;

        view.Provider = view.Providers.Single(provider => provider.Name == "local");

        (view.Address, view.KeyVariable, view.KeyState).Should().Be(("http://localhost:11434/v1/", "", unknownKey));

        view.Provider = called;

        (view.Address, view.KeyVariable).Should().Be(("http://127.0.0.1:8113/gapgpt/v1/", "PROVIDER_API_KEY"));
        view.KeyState.Should().Be("A key is set. The service reads it from its environment variable PROVIDER_API_KEY.");

        // Nothing was changed after all, so the provider does not get back the address that it has by default.
        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().BeNull();
        line.Changes.Should().BeEmpty();
        view.Address.Should().Be("http://127.0.0.1:8113/gapgpt/v1/");
    });

    [Fact]
    public Task Save_Should_ShowWhatTheServiceRefused_AndChangeNothing() => Ui(async () =>
    {
        var view = settingsOf(ClientOf(Host));

        await view.LoadAsync();

        view.Address = "no address";
        view.Model = "other";
        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().Be("The address 'no address' is no address of a service on HTTP or HTTPS.");
        view.Notice.Should().Be(unsaved);
        (await Other.GetServiceAsync(Token)).Model.Should().Be("scripted");
        Unreachable.Should().BeEmpty();

        view.Address = "http://127.0.0.1:9/gapgpt/v1/";
        await view.RemoveKeyCommand.ExecuteAsync(null);

        view.Problem.Should().BeNull();

        view.KeyVariable = "MISSING_KEY";
        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().StartWith("The environment variable 'MISSING_KEY' does not hold a key");
        view.Notice.Should().Be(unsaved);
    });

    [Theory]
    [InlineData("PATCH", "/settings", "The service saved the provider and its address. It may have saved the model. Connect again to see what it has.")]
    [InlineData("GET", "/service", unread)]
    public Task Test_Should_NotCheckTheProvider_WhenOnlyPartOfTheSettingsWasSaved(string method, string lost, string expected) => Ui(async () =>
    {
        LineHandler line = new();
        var view = settingsOf(ClientOf(Host, line: line));

        await view.LoadAsync();
        change(view, nameof(SettingsViewModel.Address), nameof(SettingsViewModel.Model));
        Models.Enqueue(new ScriptedModel("ok"));
        line.Cuts = request => request.Method.Method == method && LineHandler.To(lost)(request);
        await view.TestCommand.ExecuteAsync(null);

        // A model that answers now would say nothing about settings that the window does not know.
        view.Problem.Should().Be(unreachable);
        view.Notice.Should().Be(expected);
        view.Reached.Should().BeNull();
        view.Finding.Should().BeNull();
        line.Changes.Should().NotContain(change => change.Contains("/check", StringComparison.Ordinal));
        Models.Should().ContainSingle();
    });

    [Fact]
    public Task Test_Should_SaveTheSettings_AndSayWhatTheModelAnswered() => Ui(async () =>
    {
        var view = settingsOf(ClientOf(Host));

        await view.LoadAsync();
        Models.Enqueue(new ScriptedModel("ok"));

        view.Model = "other";
        await view.TestCommand.ExecuteAsync(null);

        view.Problem.Should().BeNull();
        view.Reached.Should().BeTrue();
        view.Finding.Should().MatchRegex("^The model 'other' answered\\. \\([0-9]+\\.[0-9] s\\)$");

        Models.Enqueue(new ScriptedModel(new LanguageModelException("The call failed.", 401)));
        await view.TestCommand.ExecuteAsync(null);

        view.Reached.Should().BeFalse();
        view.Finding.Should().StartWith("The service of the provider asks for a key, and the agent service has none for the provider 'gapgpt'. The call failed. (");
    });

    [Fact]
    public Task Test_Should_SendNothing_WhenTheSettingsCouldNotBeSaved() => Ui(async () =>
    {
        var view = settingsOf(ClientOf(Host));

        await view.LoadAsync();
        Models.Enqueue(new ScriptedModel("ok"));
        await view.TestCommand.ExecuteAsync(null);

        view.Reached.Should().BeTrue();

        Models.Enqueue(new ScriptedModel("ok"));
        view.Address = "ftp://example.com";
        await view.TestCommand.ExecuteAsync(null);

        // What the test before found does not stay on the screen as if it were the finding of this one.
        view.Problem.Should().Be("The address 'ftp://example.com' is no address of a service on HTTP or HTTPS.");
        view.Finding.Should().BeNull();
        view.Reached.Should().BeNull();
        Models.Should().ContainSingle();
    });

    [Theory]
    [InlineData(nameof(SettingsViewModel.Provider))]
    [InlineData(nameof(SettingsViewModel.Address))]
    [InlineData(nameof(SettingsViewModel.Model))]
    [InlineData(nameof(SettingsViewModel.Key))]
    [InlineData(nameof(SettingsViewModel.KeyVariable))]
    public Task Finding_Should_Go_WhenTheUserChangesWhatTheTestWasAbout(string setting) => Ui(async () =>
    {
        var view = settingsOf(ClientOf(Host));

        await view.LoadAsync();
        Models.Enqueue(new ScriptedModel("ok"));
        await view.TestCommand.ExecuteAsync(null);

        view.Finding.Should().StartWith("The model 'scripted' answered.");
        view.Reached.Should().BeTrue();
        view.Notice.Should().Be("The settings are saved. The runs that start from now on use them.");

        change(view, setting);

        view.Finding.Should().BeNull();
        view.Reached.Should().BeNull();
        view.Notice.Should().BeNull();
    });

    [Theory]
    [InlineData(nameof(SettingsViewModel.Provider))]
    [InlineData(nameof(SettingsViewModel.Address))]
    [InlineData(nameof(SettingsViewModel.Model))]
    [InlineData(nameof(SettingsViewModel.Key))]
    [InlineData(nameof(SettingsViewModel.KeyVariable))]
    public Task Test_Should_NotShowWhatItFound_WhenTheUserChangedTheSettingsMeanwhile(string setting) => Ui(async () =>
    {
        var view = settingsOf(ClientOf(Host));
        TaskCompletionSource asked = new();
        TaskCompletionSource<LanguageModelResponse> answer = new();
        Func<CancellationToken, Task<LanguageModelResponse>> slow = _ =>
        {
            asked.SetResult();

            return answer.Task;
        };

        await view.LoadAsync();
        Models.Enqueue(new ScriptedModel(slow));

        var testing = view.TestCommand.ExecuteAsync(null);

        await asked.Task.WaitAsync(LongestWait, Token);
        change(view, setting);
        answer.SetResult(new("ok", FinishReason.Stop, new TokenUsage(10, 5)));
        await testing;

        view.Problem.Should().BeNull();
        view.Finding.Should().BeNull();
        view.Reached.Should().BeNull();
        view.Notice.Should().Be(changedMeanwhile);
    });

    [Theory]
    [InlineData(nameof(SettingsViewModel.Provider), false)]
    [InlineData(nameof(SettingsViewModel.Address), false)]
    [InlineData(nameof(SettingsViewModel.Model), false)]
    [InlineData(nameof(SettingsViewModel.Key), false)]
    [InlineData(nameof(SettingsViewModel.Provider), true)]
    [InlineData(nameof(SettingsViewModel.Address), true)]
    [InlineData(nameof(SettingsViewModel.Model), true)]
    [InlineData(nameof(SettingsViewModel.Key), true)]
    public Task Test_Should_NotShowWhatItFound_WhenAnotherClientChangedTheSettingsMeanwhile(string setting, bool isModelAsked) => Ui(async () =>
    {
        TaskCompletionSource release = new();
        LineHandler line = new() { Holds = LineHandler.To("/check"), Release = release.Task };
        var view = settingsOf(ClientOf(Host, line: line));
        TaskCompletionSource asked = new();
        TaskCompletionSource<LanguageModelResponse> answer = new();
        Func<CancellationToken, Task<LanguageModelResponse>> slow = _ =>
        {
            asked.SetResult();

            return answer.Task;
        };

        await view.LoadAsync();
        view.Key = key;
        Models.Enqueue(new ScriptedModel(slow));

        var testing = view.TestCommand.ExecuteAsync(null);

        await UntilAsync(() => line.Changes.Contains("POST /v1/service/check"), "the test on its way to the service");

        // The other client is faster than the test, or it changes something while the model takes its time to answer.
        if (isModelAsked)
        {
            release.SetResult();
            await asked.Task.WaitAsync(LongestWait, Token);
        }

        await changeElsewhereAsync(setting);

        release.TrySetResult();
        answer.SetResult(new("ok", FinishReason.Stop, new TokenUsage(10, 5)));
        await testing;

        view.Problem.Should().BeNull();
        view.Finding.Should().BeNull();
        view.Reached.Should().BeNull();
        view.Notice.Should().Be(changedMeanwhile);
    });

    [Fact]
    public Task Test_Should_NotShowWhatItFound_WhenItWasAboutAModelThatTheServiceHadForAMoment() => Ui(async () =>
    {
        TaskCompletionSource release = new();
        LineHandler line = new() { Holds = LineHandler.To("/check"), Release = release.Task };
        var view = settingsOf(ClientOf(Host, line: line));
        Func<CancellationToken, Task<LanguageModelResponse>> changesBack = async _ =>
        {
            await Other.UpdateSettingsAsync(new() { ["model"] = "scripted" }, Token);

            return new("ok", FinishReason.Stop, new TokenUsage(10, 5));
        };

        await view.LoadAsync();
        Models.Enqueue(new ScriptedModel(changesBack));

        var testing = view.TestCommand.ExecuteAsync(null);

        await UntilAsync(() => line.Changes.Contains("POST /v1/service/check"), "the test on its way to the service");
        await changeElsewhereAsync(nameof(SettingsViewModel.Model));
        release.SetResult();
        await testing;

        // The service has the settings that are shown, before the test and after it, but the test asked another model.
        view.Problem.Should().BeNull();
        view.Model.Should().Be("scripted");
        (await Other.GetServiceAsync(Token)).Model.Should().Be("scripted");
        view.Finding.Should().BeNull();
        view.Reached.Should().BeNull();
        view.Notice.Should().Be(changedMeanwhile);
    });

    [Fact]
    public Task Finding_Should_StayAsLongAsTheSettingsStay() => Ui(async () =>
    {
        var view = settingsOf(ClientOf(Host));

        await view.LoadAsync();
        Models.Enqueue(new ScriptedModel("ok"));
        await view.TestCommand.ExecuteAsync(null);

        var finding = view.Finding;

        // The user saves the same settings again, and closes the settings and opens them again, which reads them again.
        await view.SaveCommand.ExecuteAsync(null);
        await view.LoadAsync();

        view.Finding.Should().NotBeNull().And.Be(finding);
        view.Reached.Should().BeTrue();

        // Another client gives the service another model, which the application learns when it reads the settings again.
        await Other.ChangeSettingsAsync(new() { ["model"] = "named-elsewhere" }, Token);
        await view.LoadAsync();

        view.Model.Should().Be("named-elsewhere");
        view.Finding.Should().BeNull();
        view.Reached.Should().BeNull();
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task Finding_Should_Go_WhenTheServiceForgetsTheKey(bool here) => Ui(async () =>
    {
        var view = settingsOf(ClientOf(Host));

        await view.LoadAsync();
        view.Key = key;
        Models.Enqueue(new ScriptedModel("ok"));
        await view.TestCommand.ExecuteAsync(null);

        view.Reached.Should().BeTrue();
        view.KeyState.Should().Be("A key is set.");

        // The user removes the key here, or another client does.
        if (here)
        {
            await view.RemoveKeyCommand.ExecuteAsync(null);
        }
        else
        {
            await Other.ChangeProviderAsync(new(view.Provider!.Name, view.Address, Key: string.Empty), Token);
            await view.LoadAsync();
        }

        var notice = here ? "The service holds no key for the provider any more." : null;

        view.KeyState.Should().Be("No key is set.");
        view.Finding.Should().BeNull();
        view.Reached.Should().BeNull();
        view.Notice.Should().Be(notice);

        // The application knows already what the service says when the settings are read again, so the notice stays.
        await view.LoadAsync();

        view.KeyState.Should().Be("No key is set.");
        view.Notice.Should().Be(notice);
    });

    [Fact]
    public Task Finding_Should_Go_WhenAnotherClientReplacesTheKey() => Ui(async () =>
    {
        var view = settingsOf(ClientOf(Host));

        await view.LoadAsync();
        view.Key = key;
        Models.Enqueue(new ScriptedModel("ok"));
        await view.TestCommand.ExecuteAsync(null);

        view.Problem.Should().BeNull();
        view.Reached.Should().BeTrue();
        view.Finding.Should().NotBeNull();
        view.KeyState.Should().Be("A key is set.");

        await Other.ChangeKeyAsync(view.Provider!.Name, new(Key: anotherKey), Token);
        await view.LoadAsync();

        // A key is set as before, but nobody tested this one.
        view.Problem.Should().BeNull();
        view.KeyState.Should().Be("A key is set.");
        view.Finding.Should().BeNull();
        view.Reached.Should().BeNull();
        view.Notice.Should().BeNull();

        Models.Enqueue(new ScriptedModel("ok"));
        await view.TestCommand.ExecuteAsync(null);

        view.Reached.Should().BeTrue();
        view.Finding.Should().StartWith("The model 'scripted' answered.");
    });

    [Theory]
    [InlineData("gapgpt", key)]
    [InlineData("openai", anotherKey)]
    public Task Finding_Should_Stay_WhenAnotherClientSendsTheSameKey_OrTheOneOfAnotherProvider(string provider, string sent) => Ui(async () =>
    {
        var view = settingsOf(ClientOf(Host));

        await view.LoadAsync();
        view.Key = key;
        Models.Enqueue(new ScriptedModel("ok"));
        await view.TestCommand.ExecuteAsync(null);

        var finding = view.Finding;

        await Other.ChangeKeyAsync(provider, new(Key: sent), Token);

        // A price is no part of the connection, whoever changes it.
        await Other.UpdateSettingsAsync(
            JsonNode.Parse("""{ "pricing": { "models": { "scripted": { "inputPerMillionTokens": 1, "outputPerMillionTokens": 2 } } } }""")!.AsObject(),
            Token);
        await view.LoadAsync();

        view.Problem.Should().BeNull();
        (view.InputPrice, view.OutputPrice).Should().Be(("1", "2"));
        view.Finding.Should().NotBeNull().And.Be(finding);
        view.Reached.Should().BeTrue();
    });

    [Theory]
    [InlineData(key)]
    [InlineData("")]
    public Task Finding_Should_GoWithTheNextReading_WhenAServiceOfAnEarlierVersionDoesNotSayWhetherItsKeyIsAnotherOne(string entered) => Ui(async () =>
    {
        LineHandler line = new() { Lacks = "keyRevision" };
        var view = settingsOf(ClientOf(Host, line: line));

        await view.LoadAsync();
        view.Key = entered;
        Models.Enqueue(new ScriptedModel("ok"));
        await view.TestCommand.ExecuteAsync(null);

        view.Problem.Should().BeNull();
        view.Reached.Should().BeTrue();
        view.Finding.Should().StartWith("The model 'scripted' answered.");

        await view.LoadAsync();

        // Another client can have replaced the key since then, and where the service has none, there is none to replace.
        var stays = entered.Length == 0;

        view.Problem.Should().BeNull();
        (view.Finding is not null).Should().Be(stays);
        (view.Reached is not null).Should().Be(stays);
    });

    [Fact]
    public Task Finding_Should_Go_WhenTheSettingsHaveAnotherProblemThanTheTestFound() => Ui(async () =>
    {
        var view = settingsOf(ClientOf(Host));

        await File.WriteAllTextAsync(SettingsFile, "{}", Token);
        await view.LoadAsync();
        await view.TestCommand.ExecuteAsync(null);

        view.Finding.Should().StartWith("Nothing was sent, because the settings cannot be used.").And.Contain("The setting 'model' is missing.");
        view.Reached.Should().BeFalse();

        // Somebody edits the configuration file, whose settings cannot be used for another reason now.
        await File.WriteAllTextAsync(SettingsFile, """{ "model": "scripted", "maxIterations": -1 }""", Token);
        await view.LoadAsync();

        view.SettingsProblem.Should().Contain("maxIterations").And.NotContain("'model'");
        view.Finding.Should().BeNull();
        view.Reached.Should().BeNull();
    });

    [Fact]
    public Task KeyState_Should_SpeakAboutTheProviderThatIsChosen() => Ui(async () =>
    {
        var view = settingsOf(ClientOf(Host));

        await view.LoadAsync();
        view.Key = key;
        await view.SaveCommand.ExecuteAsync(null);

        var saved = view.Provider!;

        view.KeyState.Should().Be("A key is set.");

        // The service says it about the provider that its runs call, and the user chose another one that is not saved yet.
        view.Provider = view.Providers.Single(provider => provider.Name == "local");

        view.KeyState.Should().Be(unknownKey);

        view.Provider = saved;

        view.KeyState.Should().Be("A key is set.");

        view.Provider = view.Providers.Single(provider => provider.Name == "local");
        await view.SaveCommand.ExecuteAsync(null);

        view.KeyState.Should().Be("No key is set.");

        // The service held the key of the first provider meanwhile.
        view.Provider = saved;
        view.Address = "http://127.0.0.1:9/gapgpt/v1/";
        await view.SaveCommand.ExecuteAsync(null);

        view.KeyState.Should().Be("A key is set.");
    });

    [Fact]
    public Task KeyState_Should_SayNothingAboutAKey_BeforeTheServiceDid() => Ui(async () =>
    {
        LineHandler line = new() { Holds = LineHandler.To("/service") };
        var client = ClientOf(Host, line: line);
        var view = settingsOf(client);
        var loading = view.LoadAsync();

        await UntilAsync(() => view.Providers.Count > 0, "the providers of the service");

        // The list of the providers is there already, and what the service says about itself is still on its way.
        view.Provider = view.Providers[1];

        view.KeyState.Should().Be(unknownKey);

        client.Dispose();
        await loading;
    });

    [Fact]
    public Task Settings_Should_SayWhyNoRunCanStart_UntilTheUserNamesAModel() => Ui(async () =>
    {
        var host = await StartAsync(OptionsOf("empty") with { SettingsFiles = [] });
        var view = settingsOf(ClientOf(host));

        await view.LoadAsync();

        view.Model.Should().BeEmpty();
        view.SettingsProblem.Should().Contain("The setting 'model' is missing.");

        view.Model = "deepseek-v4.1-flash";
        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().BeNull();
        view.SettingsProblem.Should().BeNull();
        view.Model.Should().Be("deepseek-v4.1-flash");
    });

    [Fact]
    public Task Settings_Should_SayThatTheCostCannotBeLimited_UntilTheUserEntersThePrice() => Ui(async () =>
    {
        var view = settingsOf(ClientOf(Host));

        await Other.ChangeSettingsAsync(JsonNode.Parse("""{ "limits": { "maxCost": 1 } }""")!.AsObject(), Token);
        await view.LoadAsync();

        view.SettingsProblem.Should().Be("A cost limit needs the price of the model 'scripted', because a cost that is not known cannot be limited.");

        Models.Enqueue(new ScriptedModel("ok"));
        await view.TestCommand.ExecuteAsync(null);
        view.InputPrice = "0.14";
        view.OutputPrice = "0.55";
        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().BeNull();
        view.SettingsProblem.Should().BeNull();

        // A price is no part of the connection, so what the test found stays.
        view.Reached.Should().BeTrue();
        view.Finding.Should().StartWith("The model 'scripted' answered.");
    });

    [Fact]
    public Task Provider_Should_KeepTheChoiceOfTheUser_WhenTheListShowsNoneForAMoment() => Ui(async () =>
    {
        var view = settingsOf(ClientOf(Host));

        await view.LoadAsync();

        var chosen = view.Provider;

        view.Address = "http://127.0.0.1:8113/gapgpt/v1/";
        view.Key = key;
        view.Provider = null;

        view.Provider.Should().BeSameAs(chosen);

        // The same provider again is no change, so what the user wrote stays.
        view.Provider = view.Providers[0];

        view.Address.Should().Be("http://127.0.0.1:8113/gapgpt/v1/");
        view.Key.Should().Be(key);

        view.Provider = view.Providers[1];

        view.Address.Should().Be("https://api.openai.com/v1/");
        view.Key.Should().BeEmpty();
    });

    [Fact]
    public Task Prices_Should_BelongToTheModel_AndBeSavedWithIt() => Ui(async () =>
    {
        var view = settingsOf(ClientOf(Host));

        await Other.ChangeSettingsAsync(
            JsonNode.Parse("""{ "pricing": { "currency": "EUR", "models": { "known-*": { "inputPerMillionTokens": 0.10, "outputPerMillionTokens": 0.4 } } } }""")!.AsObject(),
            Token);
        await view.LoadAsync();

        (view.InputPrice, view.OutputPrice, view.Currency).Should().Be(("", "", "EUR"));

        // Another model has another price, as long as the user wrote none.
        view.Model = "known-small";

        (view.InputPrice, view.OutputPrice).Should().Be(("0.1", "0.4"));

        view.Model = "other";

        (view.InputPrice, view.OutputPrice).Should().Be(("", ""));

        view.InputPrice = "0.14";
        view.OutputPrice = "\u06F0\u066B\u06F5\u06F5";
        view.Model = "deepseek";

        (view.InputPrice, view.OutputPrice).Should().Be(("0.14", "\u06F0\u066B\u06F5\u06F5"));
        saved.Should().Be(0);

        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().BeNull();
        saved.Should().Be(1);
        (view.InputPrice, view.OutputPrice, view.Currency).Should().Be(("0.14", "0.55", "EUR"));

        var changes = (await Other.GetSettingsAsync(Token)).Changes;

        changes["pricing"]!["currency"]!.GetValue<string>().Should().Be("EUR");
        changes["pricing"]!["models"]!["deepseek"]!.ToJsonString().Should().Be("""{"inputPerMillionTokens":0.14,"outputPerMillionTokens":0.55}""");
        changes["pricing"]!["models"]!["known-*"].Should().NotBeNull();

        // Two empty fields say that the price is not known.
        view.InputPrice = "";
        view.OutputPrice = " ";
        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().BeNull();
        (await Other.GetSettingsAsync(Token)).Changes["pricing"]!["models"]!.AsObject().Select(price => price.Key).Should().Equal("known-*");
    });

    [Fact]
    public Task Prices_Should_BeFoundAndReplaced_HoweverTheNameOfTheModelIsWritten() => Ui(async () =>
    {
        var view = settingsOf(ClientOf(Host));

        // The file of the service writes the name of the model in one way, and another client wrote it in a second one.
        await File.WriteAllTextAsync(
            SettingsFile,
            """{ "model": "scripted", "pricing": { "models": { "Scripted": { "inputPerMillionTokens": 1, "outputPerMillionTokens": 2 } } } }""",
            Token);
        await Other.ChangeSettingsAsync(
            JsonNode.Parse("""{ "pricing": { "models": { "SCRIPTED": { "inputPerMillionTokens": 3, "outputPerMillionTokens": 4 } } } }""")!.AsObject(),
            Token);
        await view.LoadAsync();

        view.Problem.Should().BeNull();
        (view.InputPrice, view.OutputPrice).Should().Be(("3", "4"));

        view.InputPrice = "0.14";
        view.OutputPrice = "0.55";
        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().BeNull();
        (view.InputPrice, view.OutputPrice).Should().Be(("0.14", "0.55"));
        (await Other.GetSettingsAsync(Token)).Changes.ToJsonString().Should().Be(
            """{"pricing":{"models":{"scripted":{"inputPerMillionTokens":0.14,"outputPerMillionTokens":0.55}}}}""");

        // Without a price among the changes, the one of the file counts again.
        view.InputPrice = "";
        view.OutputPrice = "";
        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().BeNull();
        (view.InputPrice, view.OutputPrice).Should().Be(("1", "2"));
        (await Other.GetSettingsAsync(Token)).Changes.ToJsonString().Should().Be("{}");
    });

    [Fact]
    public Task Prices_Should_BeSavedForTheModelThatIsNamed_AlsoWhenTheyAreThoseOfTheModelBefore() => Ui(async () =>
    {
        var view = settingsOf(ClientOf(Host));

        await Other.ChangeSettingsAsync(
            JsonNode.Parse("""{ "pricing": { "models": { "scripted": { "inputPerMillionTokens": 3, "outputPerMillionTokens": 4 } } } }""")!.AsObject(),
            Token);
        await view.LoadAsync();

        // The user writes a price first and names its model then, and corrects the price at last, which is the one of the model before now.
        view.InputPrice = "5";
        view.Model = "other";
        view.InputPrice = "3";
        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().BeNull();
        (view.Model, view.InputPrice, view.OutputPrice).Should().Be(("other", "3", "4"));
        (await Other.GetSettingsAsync(Token)).Changes["pricing"]!["models"]!["other"]!.ToJsonString().Should().Be(
            """{"inputPerMillionTokens":3,"outputPerMillionTokens":4}""");
    });

    [Fact]
    public Task Prices_Should_BeSentTogether_WhenOnlyOneOfThemIsAnotherOne() => Ui(async () =>
    {
        LineHandler line = new();
        var view = settingsOf(ClientOf(Host, line: line));

        await view.LoadAsync();
        change(view, nameof(SettingsViewModel.InputPrice), nameof(SettingsViewModel.OutputPrice));
        await view.SaveCommand.ExecuteAsync(null);

        view.OutputPrice = "0.6";
        await view.SaveCommand.ExecuteAsync(null);

        view.InputPrice = "0.2";
        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().BeNull();
        (view.InputPrice, view.OutputPrice).Should().Be(("0.2", "0.6"));
        line.Changes.Should().Equal(
            pricesRequest,
            """PATCH /v1/settings {"pricing":{"models":{"scripted":{"inputPerMillionTokens":0.14,"outputPerMillionTokens":0.6}}}}""",
            """PATCH /v1/settings {"pricing":{"models":{"scripted":{"inputPerMillionTokens":0.2,"outputPerMillionTokens":0.6}}}}""");
    });

    [Theory]
    [InlineData("scripted")]
    [InlineData(" ")]
    public Task Prices_Should_BeNoChange_WhenTheUserWroteNothingButBlanks(string model) => Ui(async () =>
    {
        LineHandler line = new();
        var view = settingsOf(ClientOf(Host, line: line));

        await view.LoadAsync();
        (view.Model, view.InputPrice, view.OutputPrice) = (model, " ", string.Empty);
        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().BeNull();
        view.Notice.Should().Be(done);
        line.Changes.Should().BeEmpty();
        (view.Model, view.InputPrice, view.OutputPrice).Should().Be(("scripted", "", ""));
    });

    [Theory]
    [InlineData("0.14", "", "scripted", "The price of a model is two numbers with a decimal point, such as 0.14 and 0.55. Both fields are empty when the price is not known.")]
    [InlineData("0,14", "0.55", "scripted", "The price of a model is two numbers with a decimal point, such as 0.14 and 0.55. Both fields are empty when the price is not known.")]
    [InlineData("0.14", "0.55", " ", "Name the model that the prices are for.")]
    public Task Prices_Should_BeRefused_BeforeAnythingIsSaved(string input, string output, string model, string expected) => Ui(async () =>
    {
        var view = settingsOf(ClientOf(Host));

        await view.LoadAsync();
        view.Address = "http://127.0.0.1:8113/gapgpt/v1/";
        view.InputPrice = input;
        view.OutputPrice = output;
        view.Model = model;

        var written = shownBy(view);
        var (busy, commands) = toldBy(view);

        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().Be(expected);
        view.Notice.Should().Be(unsaved);
        saved.Should().Be(0);

        // Nothing was sent, so there is no answer that could replace what the user wrote.
        shownBy(view).Should().Equal(written);
        busy.Should().BeEmpty();
        commands.Should().Equal(true, true, true);
        (await Other.GetServiceAsync(Token)).Address.Should().Be("http://127.0.0.1:9/gapgpt/v1/");
    });

    [Fact]
    public Task Finding_Should_Stay_WhenOnlyThePriceChanges() => Ui(async () =>
    {
        var view = settingsOf(ClientOf(Host));

        await view.LoadAsync();
        Models.Enqueue(new ScriptedModel("ok"));
        await view.TestCommand.ExecuteAsync(null);

        view.InputPrice = "0.14";
        view.InputPrice = "0.14";

        // A price is no part of the connection. That the settings are saved is not true any more.
        view.Reached.Should().BeTrue();
        view.Finding.Should().StartWith("The model 'scripted' answered.");
        view.Notice.Should().BeNull();
    });

    [Fact]
    public Task Settings_Should_SayThatTheServiceCannotBeReached() => Ui(async () =>
    {
        var view = settingsOf(UnreachableClient());

        await view.LoadAsync();

        view.Problem.Should().Be("The agent service cannot be reached.");
        view.Providers.Should().BeEmpty();
        view.Provider.Should().BeNull();
        view.IsBusy.Should().BeFalse();
        view.SaveCommand.CanExecute(null).Should().BeFalse();
        Unreachable.Should().Equal("The agent service cannot be reached.");
    });

    [Fact]
    public void Settings_Should_NeedAClient_AndAnybodyWhoWantsToKnowThatTheyWereSaved()
    {
        var withoutClient = () => new SettingsViewModel(null!, new(), Unreachable.Add, () => Task.CompletedTask);
        var withoutListener = () => new SettingsViewModel(UnreachableClient(), new(), Unreachable.Add, null!);

        withoutClient.Should().Throw<ArgumentNullException>();
        withoutListener.Should().Throw<ArgumentNullException>();
    }

    /// <summary>
    /// Changes some of the settings, as a user does who writes something else into their fields or chooses another provider.
    /// </summary>
    private static void change(SettingsViewModel view, params string[] edited)
    {
        foreach (var setting in edited)
        {
            change(view, setting);
        }
    }

    private static void change(SettingsViewModel view, string setting)
    {
        switch (setting)
        {
            case nameof(SettingsViewModel.Provider):
                view.Provider = view.Providers.Single(provider => provider.Name == "local");
                break;
            case nameof(SettingsViewModel.Address):
                view.Address = "http://127.0.0.1:8113/gapgpt/v1/";
                break;
            case nameof(SettingsViewModel.Model):
                view.Model = "another";
                break;
            case nameof(SettingsViewModel.InputPrice):
                view.InputPrice = "0.14";
                break;
            case nameof(SettingsViewModel.OutputPrice):
                view.OutputPrice = "0.55";
                break;
            case nameof(SettingsViewModel.Key):
                view.Key = key;
                break;
            default:
                view.KeyVariable = "PROVIDER_API_KEY";
                break;
        }
    }

    /// <summary>
    /// Changes one of the settings that a test of the connection depends on, as another client does.
    /// </summary>
    private Task changeElsewhereAsync(string setting) =>
        setting switch
        {
            nameof(SettingsViewModel.Provider) => Other.ChangeProviderAsync(new("local"), Token),
            nameof(SettingsViewModel.Address) => Other.ChangeProviderAsync(new("gapgpt", "http://127.0.0.1:8113/gapgpt/v1/"), Token),
            nameof(SettingsViewModel.Model) => Other.UpdateSettingsAsync(new() { ["model"] = "another" }, Token),
            _ => Other.ChangeKeyAsync("gapgpt", new(Key: anotherKey), Token),
        };

    /// <summary>
    /// Changes everything that the application shows, and more than that, as another client does after the application read it.
    /// </summary>
    private static async Task changeEverythingAsync(AgentServiceClient other)
    {
        await other.ChangeProviderAsync(new("local", "http://127.0.0.1:8114/local/v1/", Key: "sk-a-key-of-another-client"), Token);
        await other.ChangeSettingsAsync(
            JsonNode.Parse(
                """
                {
                  "model": "chosen-elsewhere",
                  "maxIterations": 7,
                  "pricing": { "currency": "EUR", "models": { "scripted": { "inputPerMillionTokens": 1, "outputPerMillionTokens": 2 } } }
                }
                """)!.AsObject(),
            Token);
    }

    /// <summary>
    /// Asks for something whose answers replace what is shown.
    /// </summary>
    private static Task ask(SettingsViewModel view, string asked) =>
        asked switch
        {
            nameof(SettingsViewModel.SaveCommand) => view.SaveCommand.ExecuteAsync(null),
            nameof(SettingsViewModel.TestCommand) => view.TestCommand.ExecuteAsync(null),
            nameof(SettingsViewModel.RemoveKeyCommand) => view.RemoveKeyCommand.ExecuteAsync(null),
            _ => view.LoadAsync(),
        };

    /// <returns>Everything that the user can change, as the window shows it.</returns>
    private static string[] shownBy(SettingsViewModel view) =>
        [view.Provider!.Name, view.Address, view.Model, view.Key, view.KeyVariable, view.InputPrice, view.OutputPrice];

    /// <returns>Whether the user can save the settings, save and test them, and remove the key.</returns>
    private static bool[] commandsOf(SettingsViewModel view) =>
        [view.SaveCommand.CanExecute(null), view.TestCommand.CanExecute(null), view.RemoveKeyCommand.CanExecute(null)];

    /// <summary>
    /// Follows what the window hears from now on. It asks for a value or for a command again only when it is told that there is something new.
    /// </summary>
    /// <returns>Whether the settings were busy each time that the window heard of it, and which commands it offers the user.</returns>
    private static (List<bool> Busy, bool[] Commands) toldBy(SettingsViewModel view)
    {
        List<bool> busy = [];
        var commands = commandsOf(view);

        view.PropertyChanged += (_, changed) =>
        {
            if (changed.PropertyName == nameof(SettingsViewModel.IsBusy))
            {
                busy.Add(view.IsBusy);
            }
        };
        view.SaveCommand.CanExecuteChanged += (_, _) => commands[0] = view.SaveCommand.CanExecute(null);
        view.TestCommand.CanExecuteChanged += (_, _) => commands[1] = view.TestCommand.CanExecute(null);
        view.RemoveKeyCommand.CanExecuteChanged += (_, _) => commands[2] = view.RemoveKeyCommand.CanExecute(null);

        return (busy, commands);
    }

    private SettingsViewModel settingsOf(AgentServiceClient client, SettingsViewModel? before = null) =>
        new(
            client,
            new(),
            Unreachable.Add,
            () =>
            {
                saved++;

                return Task.CompletedTask;
            },
            before);
}
