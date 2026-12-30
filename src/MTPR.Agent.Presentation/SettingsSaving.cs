using MTPR.Agent.Client;

namespace MTPR.Agent.Presentation;

/// <summary>
/// Records what becomes of the settings while they are saved, and says it when the saving does not come to its end. The provider with its
/// key is one request, and the model with its prices another one after it, so the service can take the first part and not the second. It
/// can also have taken a part whose answer did not come, and nobody knows it then.
/// </summary>
/// <param name="connection">
/// The name of what is sent first: the provider, its address and its key, or a part of them; <see langword="null"/> when nothing of it is sent.
/// </param>
/// <param name="runs">
/// The name of what is sent then: the model and its prices, or a part of them; <see langword="null"/> when nothing of it is sent.
/// </param>
internal sealed class SettingsSaving(string? connection, string? runs)
{
    /// <summary>
    /// What the user reads when the service has nothing of what he saved.
    /// </summary>
    public const string Nothing = "Nothing is saved. Correct the problem and save again.";

    private readonly List<string> parts = [.. new[] { connection, runs }.OfType<string>()];

    // How many parts the service confirmed, and whether the next one is on its way.
    private int confirmed;
    private bool isSent;

    /// <summary>
    /// Waits until the service confirms the next part.
    /// </summary>
    /// <param name="answer">The answer to the request that changes it.</param>
    /// <returns>What the service answered.</returns>
    public async Task<T> ConfirmAsync<T>(Task<T> answer)
    {
        isSent = true;

        var found = await answer;

        isSent = false;
        confirmed++;

        return found;
    }

    /// <summary>
    /// Says which parts the service has, which one it may have and which it does not have, and what the user can do then.
    /// </summary>
    /// <param name="failure">What ended the saving.</param>
    /// <returns>The words for the user. They name the settings and never their values, because one of them is a key.</returns>
    public string Describe(AgentServiceException failure)
    {
        var isUnknown = isSent && !ServiceViewModel.IsRefusal(failure);

        if (confirmed == 0 && !isUnknown)
        {
            return Nothing;
        }

        var advice = (isUnknown, failure.Status) switch
        {
            (false, _) => "Correct the problem and save again.",
            (true, null) => "Connect again to see what it has.",
            _ => "Save again, or open the settings again to see what it has.",
        };

        return $"The service {string.Join(" It ", parts.Select((part, index) => $"{becameOf(index, isUnknown)} {part}."))} {advice}";
    }

    private string becameOf(int part, bool isUnknown)
    {
        if (part < confirmed)
        {
            return "saved";
        }

        return part == confirmed && isUnknown ? "may have saved" : "did not save";
    }
}
