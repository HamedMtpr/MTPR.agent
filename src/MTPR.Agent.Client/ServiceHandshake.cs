using System.Text.Json;

namespace MTPR.Agent.Client;

/// <summary>
/// What a client needs to reach a service: the version of the protocol, the address and the secret. The service writes it as one line
/// of JSON to its standard output when it starts, and into its endpoint file when it is given one.
/// </summary>
/// <param name="Protocol">The version of the protocol.</param>
/// <param name="Address">The base address of the service.</param>
/// <param name="Secret">The secret that every request carries.</param>
public sealed record ServiceHandshake(int Protocol, Uri Address, string Secret)
{
    /// <summary>
    /// Reads a handshake from its JSON.
    /// </summary>
    /// <param name="json">The JSON, such as the first line of the output of the service.</param>
    /// <returns>The handshake.</returns>
    /// <exception cref="FormatException">The text is no handshake of this version of the protocol.</exception>
    public static ServiceHandshake Parse(string json)
    {
        ServiceHandshake? handshake;

        try
        {
            handshake = JsonSerializer.Deserialize<ServiceHandshake>(json, ServiceProtocol.Json);
        }
        catch (JsonException exception)
        {
            throw new FormatException("The text is no handshake of the agent service.", exception);
        }

        // The form of the JSON lets no value be missing or null, so a handshake that was read has an address and a secret.
        return handshake is { Protocol: ServiceProtocol.Version } && handshake.Secret.Length > 0
            ? handshake
            : throw new FormatException($"The text is no handshake of the version {ServiceProtocol.Version} of the protocol of the agent service.");
    }

    /// <summary>
    /// Writes the handshake as JSON on one line.
    /// </summary>
    /// <returns>The JSON.</returns>
    public string ToJson() => JsonSerializer.Serialize(this, ServiceProtocol.Json);
}
