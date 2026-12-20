using MTPR.Agent.Client;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Presentation.Tests.TestDoubles;

namespace MTPR.Agent.Presentation.Tests;

public sealed class SettingsViewModelTests : PresentationTest
{
    private const string key = "sk-a-key-that-the-user-entered";

    private static readonly Dictionary<string, string> variables = new() { ["PROVIDER_API_KEY"] = "sk-the-key-in-a-variable" };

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
    public void Settings_Should_NeedAClient()
    {
        var act = () => new SettingsViewModel(null!, Unreachable.Add);

        act.Should().Throw<ArgumentNullException>();
    }

    private SettingsViewModel settingsOf(AgentServiceClient client) => new(client, Unreachable.Add);
}
