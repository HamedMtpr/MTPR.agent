using System.Text;
using System.Text.Json;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models.Monitoring;
using MTPR.Agent.Core.Models.Security;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Security;

namespace MTPR.Agent.Core.Configuration;

/// <summary>
/// Turns the settings in effect into the options of the agent. The form of the settings is already checked;
/// here every value is checked for what it means, and every value that cannot be used is reported with its setting.
/// </summary>
internal static class ConfigurationBinder
{
    private const string parameterNote = " (Parameter";

    /// <exception cref="ConfigurationException">A setting has a value that cannot be used.</exception>
    public static AgentConfiguration Bind(
        JsonElement settings,
        IReadOnlyDictionary<string, string> environment,
        IReadOnlyList<string> sources,
        string description)
    {
        List<string> problems = [];
        var permissions = section(settings, "permissions");
        var audit = section(settings, "audit");
        var secrets = section(settings, "secrets");
        var configuration = new AgentConfiguration(
            create("$", problems, () => agentOptions(settings), new AgentOptions("unknown")),
            create("$.permissions", problems, () => new PermissionOptions(modeOf(permissions), rulesOf(permissions, problems)), new PermissionOptions()),
            create("$.sandbox", problems, () => sandboxOf(section(settings, "sandbox")), new AgentConfiguration.SandboxSettings(null, null, null, null, null, null)),
            create("$.limits", problems, () => limitsOf(section(settings, "limits")), ResourceLimitOptions.None),
            create("$.retry", problems, () => retryOf(section(settings, "retry")), RetryOptions.None),
            create("$.pricing", problems, () => pricingOf(section(settings, "pricing")), PricingOptions.None),
            create("$.audit", problems, () => directoryOf(audit), null),
            create("$.audit", problems, () => keyOf(audit, environment), null),
            SecretRedactor.FromEnvironment(environment, textsOf(secrets, "environmentVariables")),
            sources,
            description);

        return problems.Count == 0 ? configuration : throw new ConfigurationException(problems);
    }

    // The options check their values themselves. What they reject is reported with the section that the value belongs to.
    private static T create<T>(string path, List<string> problems, Func<T> factory, T fallback)
    {
        try
        {
            return factory();
        }
        catch (ArgumentException exception)
        {
            var note = exception.Message.IndexOf(parameterNote, StringComparison.Ordinal);

            problems.Add($"{path}: {(note < 0 ? exception.Message : exception.Message[..note])}");

            return fallback;
        }
    }

    private static AgentOptions agentOptions(JsonElement settings) =>
        new(
            textOf(settings, "model") ?? throw new ArgumentException(
                $"The setting 'model' is missing. Name the model in a configuration file or in the environment variable {AgentConfigurationLoader.EnvironmentPrefix}MODEL."),
            intOf(settings, "maxIterations") ?? AgentOptions.DefaultMaxIterations,
            intOf(settings, "maxConsecutiveFailures") ?? AgentOptions.DefaultMaxConsecutiveFailures,
            (double?)numberOf(settings, "temperature"),
            intOf(settings, "maxOutputTokens"),
            intOf(settings, "maxConversationCharacters"),
            textOf(settings, "toolCalls") is { } form ? Enum.Parse<ToolCallForm>(form, ignoreCase: true) : AgentOptions.DefaultToolCalls,
            settings.TryGetProperty("verifyChange", out var verifyChange) && verifyChange.GetBoolean());

    private static PermissionMode modeOf(JsonElement permissions) =>
        Enum.Parse<PermissionMode>(textOf(permissions, "mode") ?? nameof(PermissionMode.Default), ignoreCase: true);

    private static List<PermissionRule> rulesOf(JsonElement permissions, List<string> problems)
    {
        List<PermissionRule> rules = [];

        if (!permissions.TryGetProperty("rules", out var items))
        {
            return rules;
        }

        foreach (var (rule, index) in items.EnumerateArray().Select((rule, index) => (rule, index)))
        {
            if (create($"$.permissions.rules[{index}]", problems, () => ruleOf(rule), null) is { } created)
            {
                rules.Add(created);
            }
        }

        return rules;
    }

    private static PermissionRule ruleOf(JsonElement rule)
    {
        var tool = textOf(rule, "tool");
        var access = textOf(rule, "access");
        var decision = Enum.Parse<PermissionDecision>(textOf(rule, "decision")!, ignoreCase: true);

        if (tool is null == access is null)
        {
            throw new ArgumentException("A rule is for the calls of a tool or for a kind of access: give either 'tool' or 'access'.");
        }

        return tool is null
            ? PermissionRule.ForAccess(Enum.Parse<ToolAccess>(access!, ignoreCase: true), decision, textOf(rule, "pattern"))
            : PermissionRule.ForTool(tool, decision, textOf(rule, "pattern"));
    }

    private static AgentConfiguration.SandboxSettings sandboxOf(JsonElement sandbox)
    {
        var inherited = textsOf(sandbox, "inheritedVariables");
        var additional = textsOf(sandbox, "additionalInheritedVariables");
        var settings = new AgentConfiguration.SandboxSettings(
            textsOf(sandbox, "allowedExecutables"),
            additional is null ? inherited : [.. inherited ?? SandboxOptions.DefaultInheritedVariables, .. additional],
            sandbox.TryGetProperty("variables", out var variables)
                ? variables.EnumerateObject().ToDictionary(variable => variable.Name, variable => variable.Value.GetString()!)
                : null,
            secondsOf(sandbox, "commandTimeoutSeconds"),
            intOf(sandbox, "maxOutputCharacters"),
            sandbox.TryGetProperty("launcher", out var launcher)
                ? new SandboxLauncher(notBlank(textOf(launcher, "fileName")!, "launcher.fileName"), textsOf(launcher, "arguments") ?? [])
                : null);

        // The values are checked now, with any workspace, and not when the first command is about to start.
        _ = new SandboxOptions(
            Path.GetTempPath(),
            settings.AllowedExecutables,
            settings.InheritedVariables,
            settings.Variables,
            settings.Timeout,
            settings.MaxOutputCharacters ?? SandboxOptions.DefaultMaxOutputCharacters,
            settings.Launcher);

        return settings;
    }

    private static ResourceLimitOptions limitsOf(JsonElement limits) =>
        new(
            secondsOf(limits, "maxDurationSeconds"),
            longOf(limits, "maxTotalTokens"),
            numberOf(limits, "maxCost"),
            intOf(limits, "maxModelCalls"),
            intOf(limits, "maxToolCalls"),
            intOf(limits, "maxToolOutputCharacters"));

    private static RetryOptions retryOf(JsonElement retry) =>
        new(
            intOf(retry, "maxAttempts") ?? RetryOptions.DefaultMaxAttempts,
            secondsOf(retry, "initialDelaySeconds"),
            secondsOf(retry, "maxDelaySeconds"));

    private static PricingOptions pricingOf(JsonElement pricing) =>
        new(
            pricing.TryGetProperty("models", out var models)
                ? models.EnumerateObject().ToDictionary(
                    model => model.Name,
                    model => new ModelPrice(numberOf(model.Value, "inputPerMillionTokens")!.Value, numberOf(model.Value, "outputPerMillionTokens")!.Value))
                : null,
            textOf(pricing, "currency") ?? PricingOptions.DefaultCurrency);

    private static string? directoryOf(JsonElement audit) =>
        textOf(audit, "directory") is { } directory ? Path.GetFullPath(notBlank(directory, "directory")) : null;

    private static byte[]? keyOf(JsonElement audit, IReadOnlyDictionary<string, string> environment)
    {
        if (textOf(audit, "keyVariable") is not { } variable)
        {
            return null;
        }

        return environment.TryGetValue(variable, out var key) && key.Length > 0
            ? Encoding.UTF8.GetBytes(key)
            : throw new ArgumentException($"The environment variable '{variable}', which holds the key of the audit log, is not set.");
    }

    private static string notBlank(string value, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, name);

        return value;
    }

    private static JsonElement section(JsonElement settings, string name) =>
        settings.TryGetProperty(name, out var value) ? value : JsonElement.Parse("{}");

    private static string? textOf(JsonElement section, string name) =>
        section.TryGetProperty(name, out var value) ? value.GetString() : null;

    private static decimal? numberOf(JsonElement section, string name)
    {
        if (!section.TryGetProperty(name, out var value))
        {
            return null;
        }

        return value.TryGetDecimal(out var number) ? number : throw outOfRange(name);
    }

    private static long? longOf(JsonElement section, string name) =>
        numberOf(section, name) is { } number ? whole(number, name, long.MinValue, long.MaxValue) : null;

    private static int? intOf(JsonElement section, string name) =>
        numberOf(section, name) is { } number ? (int)whole(number, name, int.MinValue, int.MaxValue) : null;

    private static long whole(decimal number, string name, long min, long max) =>
        number >= min && number <= max ? (long)number : throw outOfRange(name);

    private static ArgumentException outOfRange(string name) => new($"The number of '{name}' is out of range.");

    private static TimeSpan? secondsOf(JsonElement section, string name)
    {
        if (numberOf(section, name) is not { } seconds)
        {
            return null;
        }

        return seconds is >= 0 and <= 4_000_000
            ? TimeSpan.FromSeconds((double)seconds)
            : throw new ArgumentException($"The seconds of '{name}' must be between 0 and 4000000.");
    }

    private static List<string>? textsOf(JsonElement section, string name) =>
        section.TryGetProperty(name, out var value) ? [.. value.EnumerateArray().Select(item => item.GetString()!)] : null;
}
