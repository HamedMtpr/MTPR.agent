using System.Text.Json;
using System.Text.Json.Serialization;

namespace MTPR.Agent.Client;

/// <summary>
/// What the agent service and its clients agree on: the version of the protocol, the headers, and the form of the JSON.
/// </summary>
public static class ServiceProtocol
{
    /// <summary>
    /// The version of the protocol. The paths of the protocol start with <c>/v1/</c>.
    /// </summary>
    public const int Version = 1;

    /// <summary>
    /// The header that names the client of a request; the audit log records the name.
    /// </summary>
    public const string ClientHeader = "X-MTPR-Client";

    /// <summary>
    /// The media type of the events of a session.
    /// </summary>
    public const string EventStream = "text/event-stream";

    /// <summary>
    /// Gets the form of the JSON: names in camel case, and the names of values in camel case as well.
    /// A message without a value that it needs, or with null where it needs a value, cannot be read. The settings of the runs are read as
    /// a configuration file is: the case of their names counts, and a name that comes twice in a section cannot be read.
    /// </summary>
    public static JsonSerializerOptions Json { get; } = new(JsonSerializerDefaults.Web)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase), new SettingsConverter() },
    };

    /// <summary>
    /// Gets the name of a value in the protocol, such as <c>resourceLimitReached</c> for a status of the agent.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="value">The value.</param>
    /// <returns>The name.</returns>
    public static string NameOf<T>(T value)
        where T : struct, Enum => JsonNamingPolicy.CamelCase.ConvertName(value.ToString());
}
