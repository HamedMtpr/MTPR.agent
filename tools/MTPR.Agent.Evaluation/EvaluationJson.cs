using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MTPR.Agent.Evaluation;

/// <summary>
/// The JSON form of the files of the evaluation: the scenarios that a person writes, and the results that a person reads
/// and that are kept under version control.
/// </summary>
internal static class EvaluationJson
{
    /// <summary>
    /// Gets the options: one line per value, the same line ends on every system, and a name that is not known is an error,
    /// so that a setting with a typing mistake is not silently ignored.
    /// </summary>
    public static JsonSerializerOptions Options { get; } = create(indented: true);

    /// <summary>
    /// Gets the options for values that are written one per line, such as the events of a run.
    /// </summary>
    public static JsonSerializerOptions Compact { get; } = create(indented: false);

    private static JsonSerializerOptions create(bool indented) =>
        new(JsonSerializerDefaults.Web)
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,

            // The texts stay readable: quotes of code and angle brackets are not turned into escapes.
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            WriteIndented = indented,
            IndentSize = 2,
            NewLine = "\n",
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            AllowOutOfOrderMetadataProperties = true,
            RespectNullableAnnotations = true,
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.KebabCaseLower, allowIntegerValues: false) },
        };
}
