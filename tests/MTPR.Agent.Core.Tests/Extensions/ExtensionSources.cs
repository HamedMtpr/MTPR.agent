namespace MTPR.Agent.Core.Tests.Extensions;

/// <summary>
/// Source code of the extensions that the tests compile and install.
/// </summary>
internal static class ExtensionSources
{
    private const string usings = """
        using System;
        using System.Collections.Generic;
        using System.IO;
        using System.Text.Json;
        using System.Threading;
        using System.Threading.Tasks;
        using MTPR.Agent.Core.Abstractions;
        using MTPR.Agent.Core.Abstractions.Extensions;
        using MTPR.Agent.Core.Models;
        using MTPR.Agent.Core.Models.Extensions;

        """;

    /// <summary>
    /// An extension with one tool and one context provider. The tool greets with the greeting of the settings.
    /// </summary>
    public const string Greeter = usings + """
        namespace Sample
        {
            public sealed class SampleExtension : IAgentExtension
            {
                public Task<ExtensionContributions> ActivateAsync(ExtensionContext context, CancellationToken cancellationToken)
                {
                    var greeting = context.Configuration.TryGetProperty("greeting", out var value) ? value.GetString() : "Hello";

                    return Task.FromResult(new ExtensionContributions(
                        new ITool[] { new GreetTool(context.Manifest.Id, greeting) },
                        new IContextProvider[] { new GreetingContext(context.Manifest.Id) }));
                }

                public Task DeactivateAsync(CancellationToken cancellationToken) => Task.CompletedTask;
            }

            public sealed class GreetTool : ITool
            {
                private readonly string greeting;

                public GreetTool(string extensionId, string greeting)
                {
                    this.greeting = greeting;
                    Definition = new ToolDefinition(
                        extensionId + "__greet",
                        "Greets a person by name.",
                        JsonElement.Parse("{\"type\":\"object\",\"properties\":{\"name\":{\"type\":\"string\"}},\"required\":[\"name\"],\"additionalProperties\":false}"));
                }

                public ToolDefinition Definition { get; }

                public Task<ToolResult> ExecuteAsync(ToolCall call, CancellationToken cancellationToken) =>
                    Task.FromResult(new ToolResult(call.Id, ToolStatus.Succeeded, greeting + ", " + call.Arguments.GetProperty("name").GetString() + "!"));
            }

            public sealed class GreetingContext : IContextProvider
            {
                private readonly string extensionId;

                public GreetingContext(string extensionId)
                {
                    this.extensionId = extensionId;
                }

                public Task<IReadOnlyList<ContextSection>> GetContextAsync(ContextRequest request, CancellationToken cancellationToken) =>
                    Task.FromResult<IReadOnlyList<ContextSection>>(new[]
                    {
                        new ContextSection("Greetings", "Call " + extensionId + "__greet to greet a person. Task: " + request.TaskDescription)
                    });
            }
        }
        """;

    /// <summary>
    /// An extension whose tool reports the version of a library that the extension brings along.
    /// </summary>
    public const string DependencyUser = usings + """
        namespace Sample
        {
            public sealed class SampleExtension : IAgentExtension
            {
                public Task<ExtensionContributions> ActivateAsync(ExtensionContext context, CancellationToken cancellationToken) =>
                    Task.FromResult(new ExtensionContributions(
                        new ITool[] { new VersionTool(context.Manifest.Id) },
                        Array.Empty<IContextProvider>()));

                public Task DeactivateAsync(CancellationToken cancellationToken) => Task.CompletedTask;
            }

            public sealed class VersionTool : ITool
            {
                public VersionTool(string extensionId)
                {
                    Definition = new ToolDefinition(extensionId + "__version", "Reports the library version.", JsonElement.Parse("{\"type\":\"object\"}"));
                }

                public ToolDefinition Definition { get; }

                public Task<ToolResult> ExecuteAsync(ToolCall call, CancellationToken cancellationToken) =>
                    Task.FromResult(new ToolResult(call.Id, ToolStatus.Succeeded, Shared.Library.Info.Version));
            }
        }
        """;

    /// <summary>
    /// An extension that cannot start.
    /// </summary>
    public const string Faulty = usings + """
        namespace Sample
        {
            public sealed class SampleExtension : IAgentExtension
            {
                public Task<ExtensionContributions> ActivateAsync(ExtensionContext context, CancellationToken cancellationToken)
                {
                    throw new InvalidOperationException("The sample extension cannot start.");
                }

                public Task DeactivateAsync(CancellationToken cancellationToken) => Task.CompletedTask;
            }
        }
        """;

    /// <summary>
    /// Entry types that the loader must reject, and one whose construction fails.
    /// </summary>
    public const string UnusableEntryTypes = usings + """
        namespace Sample
        {
            public abstract class AbstractExtension : IAgentExtension
            {
                public abstract Task<ExtensionContributions> ActivateAsync(ExtensionContext context, CancellationToken cancellationToken);

                public abstract Task DeactivateAsync(CancellationToken cancellationToken);
            }

            public sealed class NotAnExtension
            {
            }

            public sealed class ThrowingExtension : IAgentExtension
            {
                public ThrowingExtension()
                {
                    throw new InvalidOperationException("The constructor failed.");
                }

                public Task<ExtensionContributions> ActivateAsync(ExtensionContext context, CancellationToken cancellationToken) =>
                    Task.FromResult(ExtensionContributions.None);

                public Task DeactivateAsync(CancellationToken cancellationToken) => Task.CompletedTask;
            }

            public sealed class ParameterizedExtension : IAgentExtension
            {
                public ParameterizedExtension(string name)
                {
                }

                public Task<ExtensionContributions> ActivateAsync(ExtensionContext context, CancellationToken cancellationToken) =>
                    Task.FromResult(ExtensionContributions.None);

                public Task DeactivateAsync(CancellationToken cancellationToken) => Task.CompletedTask;
            }
        }
        """;

    /// <summary>
    /// A library that an extension brings along. Each version reports its own text.
    /// </summary>
    public static string Library(string version) =>
        $$"""
        namespace Shared.Library
        {
            public static class Info
            {
                public static string Version
                {
                    get { return "{{version}}"; }
                }
            }
        }
        """;
}
