using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MTPR.Agent.ProviderSimulator.Models;

/// <summary>
/// The JSON form of what the simulator stores, exports and exchanges with a responder.
/// </summary>
internal static class SimulatorJson
{
    /// <summary>
    /// Gets the options for values that a program reads.
    /// </summary>
    public static JsonSerializerOptions Compact { get; } = create(indented: false);

    /// <summary>
    /// Gets the options for text that a person reads and that is kept under version control: one line per value, with the same line ends on every system.
    /// </summary>
    public static JsonSerializerOptions Readable { get; } = create(indented: true);

    private static JsonSerializerOptions create(bool indented) =>
        new(JsonSerializerDefaults.Web)
        {
            // A value that is not set is left out, so a recording holds only what was recorded.
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault,

            // The texts of a conversation stay readable: quotes of code and angle brackets are not turned into escapes.
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            WriteIndented = indented,
            IndentSize = 2,
            NewLine = "\n",
            RespectNullableAnnotations = true,
            RespectRequiredConstructorParameters = true,
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.KebabCaseLower, allowIntegerValues: false) },
        };
}
