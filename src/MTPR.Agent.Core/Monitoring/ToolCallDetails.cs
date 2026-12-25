using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using MTPR.Agent.Core.Builders;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Models.Repositories;
using MTPR.Agent.Core.Runners;
using MTPR.Agent.Core.Security;

namespace MTPR.Agent.Core.Monitoring;

/// <summary>
/// Prepares what a person reads about a tool call, in the log of a run and before approving it: the secrets are removed first, what a screen would
/// not show is written visibly, and what is too long is cut. Neither the tool, nor the model, nor the audit log receives anything of this form.
/// </summary>
/// <param name="redactor">Knows the secrets.</param>
internal sealed class ToolCallDetails(SecretRedactor redactor)
{
    private const int maxResultCharacters = 10_000;
    private const int maxMessageCharacters = 1_000;
    private const int maxLineCharacters = 1_000;
    private const int maxChanges = 200;

    // The log keeps the difference of every call. An approval is one question, and who answers it should see all of the change.
    private const int maxLoggedDifferenceCharacters = 20_000;
    private const int maxApprovedDifferenceCharacters = 200_000;

    /// <summary>
    /// Prepares a call for the log.
    /// </summary>
    public ToolCallReport Prepare(ToolCallReport call) => call with
    {
        Arguments = prepare(call.Arguments),
        Result = call.Result is null ? null : BoundedOutput.Shorten(redactor.Redact(call.Result), maxResultCharacters),
        Changes = prepare(call.Changes.Take(maxChanges), maxLoggedDifferenceCharacters),
        FurtherChanges = call.FurtherChanges + Math.Max(0, call.Changes.Count - maxChanges),
        Diagnostics = [.. call.Diagnostics.Select(prepare)],
        Tests = call.Tests is null ? null : call.Tests with { Failures = [.. call.Tests.Failures.Select(prepare)] }
    };

    /// <summary>
    /// Prepares the description of what the user is asked to approve. It is not cut here: who describes a call knows what of it matters.
    /// </summary>
    public string PrepareForApproval(string description) => visible(description);

    /// <summary>
    /// Prepares the changes that the user is asked to approve.
    /// </summary>
    public IReadOnlyList<FileChange> PrepareForApproval(IReadOnlyList<FileChange> changes) => prepare(changes, maxApprovedDifferenceCharacters);

    // The changes of a call share one limit.
    private List<FileChange> prepare(IEnumerable<FileChange> changes, int maxCharacters)
    {
        List<FileChange> prepared = [];

        foreach (var change in changes)
        {
            var difference = change.Difference is null ? null : cut(redactor.RedactLines(change.Difference), maxCharacters);

            maxCharacters = Math.Max(0, maxCharacters - (difference?.Length ?? 0));
            prepared.Add(change with
            {
                Path = visible(change.Path),
                OldPath = change.OldPath is null ? null : visible(change.OldPath),
                Difference = difference
            });
        }

        return prepared;
    }

    // A difference ends with a whole line and says how much of it is missing: who approves a change has to know that there is more of it.
    private static string cut(string difference, int maxCharacters)
    {
        var lines = difference.Split('\n');
        var kept = new StringBuilder();

        for (var index = 0; index < lines.Length; index++)
        {
            var line = ContextText.Shorten(lines[index], maxLineCharacters);

            if (kept.Length + line.Length > maxCharacters)
            {
                return kept.Append(CultureInfo.InvariantCulture, $"\\ {lines.Length - index} more line(s) are not shown.").ToString();
            }

            kept.Append(line).Append('\n');
        }

        return kept.ToString(0, kept.Length - 1);
    }

    private BuildDiagnostic prepare(BuildDiagnostic diagnostic) => diagnostic with
    {
        File = redactor.Redact(diagnostic.File),
        Message = message(diagnostic.Message)
    };

    private TestFailure prepare(TestFailure failure) => new(redactor.Redact(failure.Name), message(failure.Message));

    private string message(string text) => ContextText.Shorten(redactor.Redact(text), maxMessageCharacters);

    private string visible(string text) => VisibleText.Of(redactor.Redact(text));

    private JsonElement prepare(JsonElement arguments)
    {
        JsonNode? prepared;

        try
        {
            prepared = new ArgumentCopy(redactor).Copy(arguments);
        }
        catch (InvalidOperationException)
        {
            // A model can write half of a character pair as an escape. Such a text cannot be read, so the arguments are shown as they were written.
            prepared = message(arguments.GetRawText());
        }

        return JsonSerializer.SerializeToElement(prepared);
    }

    /// <summary>
    /// Copies the arguments of a call and leaves out what is too long: a file tool carries the whole content of a file, which its changes show better.
    /// </summary>
    private sealed class ArgumentCopy(SecretRedactor redactor)
    {
        private const int maxTextCharacters = 500;
        private const string omission = "[...]";

        // When the long texts have used up what there is for all of them, the ones after them are shorter. A path stays readable wherever it stands.
        private const int maxFurtherTextCharacters = 200;

        private int characters = 4_000;
        private int values = 100;

        public JsonNode? Copy(JsonElement element)
        {
            values--;

            return element.ValueKind switch
            {
                JsonValueKind.Object => copyObject(element),
                JsonValueKind.Array => copyArray(element),
                _ => copyValue(element),
            };
        }

        private JsonObject copyObject(JsonElement element)
        {
            var copy = new JsonObject();
            var omitted = 0;

            foreach (var property in element.EnumerateObject())
            {
                if (values > 0)
                {
                    // A model can write the same name twice. The last value counts, as it does for the tool.
                    copy[shorten(property.Name)] = Copy(property.Value);
                }
                else
                {
                    omitted++;
                }
            }

            if (omitted > 0)
            {
                copy[omission] = describe(omitted);
            }

            return copy;
        }

        private JsonArray copyArray(JsonElement element)
        {
            var copy = new JsonArray();

            foreach (var item in element.EnumerateArray().TakeWhile(_ => values > 0))
            {
                copy.Add(Copy(item));
            }

            if (copy.Count < element.GetArrayLength())
            {
                copy.Add((JsonNode)describe(element.GetArrayLength() - copy.Count));
            }

            return copy;
        }

        private JsonNode? copyValue(JsonElement element)
        {
            var isText = element.ValueKind == JsonValueKind.String;
            var original = isText ? element.GetString()! : element.GetRawText();
            var copy = shorten(original);

            return isText || copy != original ? copy : JsonNode.Parse(copy);
        }

        private string shorten(string text)
        {
            var copy = ContextText.Shorten(VisibleText.Of(redactor.Redact(text)), characters > 0 ? maxTextCharacters : maxFurtherTextCharacters);

            characters -= copy.Length;

            return copy;
        }

        private static string describe(int omitted) =>
            string.Create(CultureInfo.InvariantCulture, $"{omitted} more value(s) are not shown.");
    }
}
