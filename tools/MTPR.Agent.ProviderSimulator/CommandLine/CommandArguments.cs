using System.Globalization;

namespace MTPR.Agent.ProviderSimulator.CommandLine;

/// <summary>
/// The arguments of one command: what stands by itself, the options with a value, and the options without one.
/// </summary>
internal sealed class CommandArguments
{
    private const string optionPrefix = "--";

    private readonly Dictionary<string, string> values = [];
    private readonly HashSet<string> flags = [];
    private readonly List<string> positionals = [];

    private CommandArguments()
    {
    }

    /// <summary>
    /// Reads the arguments of a command.
    /// </summary>
    /// <param name="arguments">The arguments after the name of the command.</param>
    /// <param name="valueOptions">The options that take a value.</param>
    /// <param name="flagOptions">The options that take none.</param>
    /// <returns>The arguments.</returns>
    /// <exception cref="UsageException">An option is not known, or the value of an option is missing.</exception>
    public static CommandArguments Parse(IEnumerable<string> arguments, IReadOnlyCollection<string> valueOptions, IReadOnlyCollection<string> flagOptions)
    {
        CommandArguments parsed = new();
        using var remaining = arguments.GetEnumerator();

        while (remaining.MoveNext())
        {
            var argument = remaining.Current;

            if (!argument.StartsWith(optionPrefix, StringComparison.Ordinal))
            {
                parsed.positionals.Add(argument);
            }
            else if (flagOptions.Contains(argument))
            {
                parsed.flags.Add(argument);
            }
            else if (!valueOptions.Contains(argument))
            {
                throw new UsageException($"The option '{argument}' is not known for this command.");
            }
            else if (!remaining.MoveNext())
            {
                throw new UsageException($"The option '{argument}' needs a value.");
            }
            else
            {
                parsed.values[argument] = remaining.Current;
            }
        }

        return parsed;
    }

    /// <returns>The value of an option, or <see langword="null"/> when the option was not given.</returns>
    public string? Value(string option) => values.GetValueOrDefault(option);

    /// <returns>Whether an option without a value was given.</returns>
    public bool Has(string flag) => flags.Contains(flag);

    /// <returns>The whole number of an option, or <see langword="null"/> when the option was not given.</returns>
    /// <exception cref="UsageException">The value is not a whole number.</exception>
    public int? Number(string option)
    {
        if (Value(option) is not { } value)
        {
            return null;
        }

        return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number)
            ? number
            : throw new UsageException($"The value '{value}' of the option '{option}' is not a whole number.");
    }

    /// <returns>The argument at a position among the arguments that stand by themselves, or <see langword="null"/> when there is none.</returns>
    public string? Optional(int position) => positionals.ElementAtOrDefault(position);

    /// <returns>The argument at a position among the arguments that stand by themselves.</returns>
    /// <exception cref="UsageException">The argument is missing.</exception>
    public string Required(int position, string name) =>
        Optional(position) ?? throw new UsageException($"The command needs {name}.");
}
