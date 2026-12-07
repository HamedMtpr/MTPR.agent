namespace MTPR.Agent.Core.Tests.Extensions;

public partial class ExtensionEndToEndTests
{
    private const string libraryProject =
        """
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <TargetFramework>net10.0</TargetFramework>
            <ImplicitUsings>enable</ImplicitUsings>
            <Nullable>enable</Nullable>
          </PropertyGroup>
        </Project>
        """;

    private const string testProject =
        """
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <TargetFramework>net10.0</TargetFramework>
            <IsTestProject>true</IsTestProject>
          </PropertyGroup>
          <ItemGroup>
            <PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.12.0" />
            <PackageReference Include="xunit.v3" Version="3.2.2" />
            <PackageReference Include="xunit.runner.visualstudio" Version="3.1.4" />
            <PackageReference Include="coverlet.collector" Version="10.1.1" />
            <ProjectReference Include="../src/App.csproj" />
          </ItemGroup>
        </Project>
        """;

    /// <summary>
    /// The project of the extension. The host provides the assembly of the extension API, so it is referenced but not copied.
    /// </summary>
    private const string extensionProjectTemplate =
        """
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <TargetFramework>net10.0</TargetFramework>
            <ImplicitUsings>enable</ImplicitUsings>
            <Nullable>enable</Nullable>
            <EnableDynamicLoading>true</EnableDynamicLoading>
          </PropertyGroup>
          <ItemGroup>
            <Reference Include="MTPR.Agent.Core">
              <HintPath>{ExtensionApi}</HintPath>
              <Private>false</Private>
            </Reference>
            <ProjectReference Include="../Sample.Templates/Sample.Templates.csproj" />
          </ItemGroup>
        </Project>
        """;

    private const string extensionManifest =
        """
        {
          "id": "codegen",
          "name": "Code generation sample",
          "version": "1.0.0",
          "description": "Generates operations of a calculator class.",
          "apiVersion": 1,
          "assembly": "Sample.CodeGeneration.dll",
          "entryType": "Sample.CodeGeneration.CodeGenerationExtension",
          "configurationSchema": {
            "type": "object",
            "properties": {
              "className": { "type": "string" }
            },
            "required": ["className"],
            "additionalProperties": false
          }
        }
        """;

    /// <summary>
    /// A library of the extension. It is installed next to the extension and loaded for this extension only.
    /// </summary>
    private const string templateSource =
        """
        namespace Sample.Templates;

        public static class OperationTemplate
        {
            public static string Method(string name, string symbol) =>
                $"public static int {name}(int a, int b) => a {symbol} b;";

            public static string Test(string className, string name, int expected) =>
                $"[Xunit.Fact] public void {name}_Works() => Xunit.Assert.Equal({expected}, {className}.{name}(6, 3));";
        }
        """;

    /// <summary>
    /// The extension: a tool that changes workspace files after the user approved it, and a context provider that tells the model when to use the tool.
    /// </summary>
    private const string extensionSource =
        """"
        using System.Text.Json;
        using MTPR.Agent.Core.Abstractions;
        using MTPR.Agent.Core.Abstractions.Extensions;
        using MTPR.Agent.Core.Models;
        using MTPR.Agent.Core.Models.Extensions;
        using Sample.Templates;

        namespace Sample.CodeGeneration;

        public sealed class CodeGenerationExtension : IAgentExtension
        {
            public Task<ExtensionContributions> ActivateAsync(ExtensionContext context, CancellationToken cancellationToken)
            {
                var className = context.Configuration.GetProperty("className").GetString()!;

                return Task.FromResult(new ExtensionContributions(
                    [new AddOperationTool(context, className)],
                    [new ConventionsProvider(context.Manifest.Id, className)]));
            }

            public Task DeactivateAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        }

        public sealed class AddOperationTool(ExtensionContext context, string className) : IWorkspaceChangingTool
        {
            public ToolDefinition Definition { get; } = new(
                $"{context.Manifest.Id}__add_operation",
                "Generates an operation of the calculator together with its test.",
                JsonElement.Parse(
                    """
                    {
                      "type": "object",
                      "properties": {
                        "name": { "type": "string" },
                        "symbol": { "type": "string", "enum": ["+", "-", "*"] }
                      },
                      "required": ["name", "symbol"],
                      "additionalProperties": false
                    }
                    """));

            public async Task<ToolResult> ExecuteAsync(ToolCall call, CancellationToken cancellationToken)
            {
                var name = call.Arguments.GetProperty("name").GetString()!;
                var symbol = call.Arguments.GetProperty("symbol").GetString()!;
                var source = context.PathPolicy.Resolve($"src/{className}.cs");
                var tests = context.PathPolicy.Resolve($"tests/{className}Tests.cs");
                var approved = await context.ApprovalService.RequestApprovalAsync(
                    Definition.Name,
                    $"Generate the operation '{name}' in '{className}'.",
                    cancellationToken);

                if (!approved)
                {
                    return new(call.Id, ToolStatus.Denied, $"The user denied generating '{name}'.");
                }

                var expected = symbol switch
                {
                    "-" => 3,
                    "*" => 18,
                    _ => 9
                };

                await insertAsync(source, OperationTemplate.Method(name, symbol), cancellationToken);
                await insertAsync(tests, OperationTemplate.Test(className, name, expected), cancellationToken);

                return new(call.Id, ToolStatus.Succeeded, $"Generated '{name}' in src/{className}.cs and its test in tests/{className}Tests.cs.");
            }

            private static async Task insertAsync(string path, string member, CancellationToken cancellationToken)
            {
                var text = await File.ReadAllTextAsync(path, cancellationToken);
                var end = text.LastIndexOf('}');

                await File.WriteAllTextAsync(path, text[..end] + member + " }", cancellationToken);
            }
        }

        public sealed class ConventionsProvider(string extensionId, string className) : IContextProvider
        {
            public Task<IReadOnlyList<ContextSection>> GetContextAsync(ContextRequest request, CancellationToken cancellationToken) =>
                Task.FromResult<IReadOnlyList<ContextSection>>(
                [
                    new("Conventions", $"The operations of {className} are generated. Call {extensionId}__add_operation to add an operation to {className} instead of editing its file.")
                ]);
        }
        """";
}
