using System.Text.Json.Nodes;
using MTPR.Agent.Client;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Presentation.Tests.TestDoubles;

namespace MTPR.Agent.Presentation.Tests;

public sealed class SettingsViewModelTests : PresentationTest
{
    private const string key = "sk-a-key-that-the-user-entered";
    private const string unknownKey = "The service says whether it has a key for this provider after the settings are saved.";

    private static readonly Dictionary<string, string> variables = new() { ["PROVIDER_API_KEY"] = "sk-the-key-in-a-variable" };

    // How often the settings were saved.
    private int saved;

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

        // The variable is sent again with the next change, which the service takes as the same choice.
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
    public Task Save_Should_ShowWhatTheServiceRefused_AndChangeNothing() => Ui(async () =>
    {
        var view = settingsOf(ClientOf(Host));

        await view.LoadAsync();

        view.Address = "no address";
        view.Model = "other";
        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().Be("The address 'no address' is no address of a service on HTTP or HTTPS.");
        view.Notice.Should().BeNull();
        (await Other.GetServiceAsync(Token)).Model.Should().Be("scripted");
        Unreachable.Should().BeEmpty();

        view.Address = "http://127.0.0.1:9/gapgpt/v1/";
        await view.RemoveKeyCommand.ExecuteAsync(null);

        view.Problem.Should().BeNull();

        view.KeyVariable = "MISSING_KEY";
        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().StartWith("The environment variable 'MISSING_KEY' does not hold a key");
        view.Notice.Should().BeNull();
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
        view.Notice.Should().Be("The settings were changed while the test ran, so what it found does not count for them.");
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

        view.KeyState.Should().Be("No key is set.");
        view.Finding.Should().BeNull();
        view.Reached.Should().BeNull();
        view.Notice.Should().Be(here ? "The service holds no key for the provider any more." : null);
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
            """{"pricing":{"models":{"scripted":{"inputPerMillionTokens":0.14,"outputPerMillionTokens":0.55}}},"model":"scripted"}""");

        // Without a price among the changes, the one of the file counts again.
        view.InputPrice = "";
        view.OutputPrice = "";
        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().BeNull();
        (view.InputPrice, view.OutputPrice).Should().Be(("1", "2"));
        (await Other.GetSettingsAsync(Token)).Changes.ToJsonString().Should().Be("""{"model":"scripted"}""");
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
        await view.SaveCommand.ExecuteAsync(null);

        view.Problem.Should().Be(expected);
        view.Notice.Should().BeNull();
        saved.Should().Be(0);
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
    /// Changes one of the settings, as a user does who writes something else into its field or chooses another provider.
    /// </summary>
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
            case nameof(SettingsViewModel.Key):
                view.Key = key;
                break;
            default:
                view.KeyVariable = "PROVIDER_API_KEY";
                break;
        }
    }

    private SettingsViewModel settingsOf(AgentServiceClient client) =>
        new(client, new(), Unreachable.Add, () =>
        {
            saved++;

            return Task.CompletedTask;
        });
}
