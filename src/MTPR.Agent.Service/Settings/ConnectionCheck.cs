using System.Globalization;
using System.Text.Json;
using MTPR.Agent.Client;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;

namespace MTPR.Agent.Service.Settings;

/// <summary>
/// Checks the connection to the provider: it sends one short request to the model of the settings, with the address and the key
/// that a run would use, and says in words what came back. A provider that charges for its answers charges for this one as well,
/// which is why the answer is limited to a few tokens. What the check found names the settings that the request carried, because a client can
/// change them before the answer comes.
/// </summary>
/// <param name="providers">The provider that the runs call.</param>
/// <param name="settings">The settings of the runs, which name the model.</param>
/// <param name="models">Creates the model of a run.</param>
/// <param name="timeout">How long the call may take.</param>
/// <param name="timeProvider">The clock.</param>
internal sealed class ConnectionCheck(
    ProviderStore providers,
    SettingsStore settings,
    Func<RunModel> models,
    TimeSpan timeout,
    TimeProvider timeProvider)
{
    private const string question = "Reply with the word ok.";

    // Some services refuse a limit below this number of tokens.
    private const int maxOutputTokens = 16;

    /// <summary>
    /// Sends the request and waits for its answer.
    /// </summary>
    /// <returns>What the check found. A check that fails is a finding as well, and no error of the protocol.</returns>
    public async Task<CheckInfo> RunAsync()
    {
        var (configuration, problem) = settings.Load();

        if (configuration is null)
        {
            return about(providers.Current, false, null, 0, $"Nothing was sent, because the settings cannot be used. {problem}");
        }

        // A client can replace the provider, its address and its key before the answer comes, so what is said below is about those of the request.
        var (asked, _, provider, redactor) = models();
        var model = configuration.Agent.Model;
        var started = timeProvider.GetTimestamp();
        var succeeded = false;
        string finding;

        // The check ends with its own time limit. A client that goes away does not end it, so that an end before the limit always is an answer.
        using CancellationTokenSource limit = new(timeout, timeProvider);

        try
        {
            await asked.CompleteAsync(new(model, [new(ChatRole.User, question)], MaxOutputTokens: maxOutputTokens), limit.Token);

            succeeded = true;
            finding = $"The model '{model}' answered.";
        }
        catch (LanguageModelException exception)
        {
            finding = explain(exception, provider, model);
        }
        catch (JsonException)
        {
            finding = $"The address answered, but not as the service of the provider '{provider.Provider}' answers. Check the address and the provider.";
        }
        catch (OperationCanceledException)
        {
            finding = string.Create(CultureInfo.InvariantCulture, $"No answer came within {timeout.TotalSeconds:0.###} seconds.");
        }

        // A service can repeat the key that it refused, and what the check found is shown to the user, who can copy it from there.
        return about(provider, succeeded, model, timeProvider.GetElapsedTime(started).TotalSeconds, redactor.Redact(finding));
    }

    private static CheckInfo about(ProviderState provider, bool succeeded, string? model, double seconds, string finding) =>
        new(succeeded, provider.Provider, provider.Address, model, provider.KeySet, seconds, finding) { KeyRevision = provider.KeyRevision };

    private static string explain(LanguageModelException exception, ProviderState provider, string model)
    {
        if (exception.StatusCode is not { } status)
        {
            return exception.InnerException is { } cause
                ? $"The service of the provider cannot be reached at {provider.Address}. {cause.Message}"
                : $"The service of the provider gave an answer that cannot be used. {exception.Message}";
        }

        if (status is 401 or 403)
        {
            return provider.KeySet
                ? $"The service of the provider refused the key. {exception.Message}"
                : $"The service of the provider asks for a key, and the agent service has none for the provider '{provider.Provider}'. {exception.Message}";
        }

        return status == 404
            ? $"The service of the provider knows no such address, or no model '{model}'. {exception.Message}"
            : $"The service of the provider refused the request. {exception.Message}";
    }
}
