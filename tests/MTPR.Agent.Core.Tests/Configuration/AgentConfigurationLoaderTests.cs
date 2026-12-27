using System.Text;
using System.Text.Json.Nodes;
using MTPR.Agent.Core.Configuration;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models.Monitoring;
using MTPR.Agent.Core.Models.Security;
using MTPR.Agent.Core.Monitoring;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tests.Tools;

namespace MTPR.Agent.Core.Tests.Configuration;

public sealed class AgentConfigurationLoaderTests : WorkspaceTestBase
{
    private static readonly Dictionary<string, string> noEnvironment = [];

    private string workspace => PathOf("workspace");

    [Fact]
    public void Load_Should_UseTheDefaults_When_OnlyTheModelIsSet()
    {
        var file = write("agent.json", """{ "model": "gpt-4o-mini" }""");

        var actual = AgentConfigurationLoader.Load([file], noEnvironment);

        actual.Agent.Model.Should().Be("gpt-4o-mini");
        actual.Agent.MaxIterations.Should().Be(AgentOptions.DefaultMaxIterations);
        actual.Agent.MaxConsecutiveFailures.Should().Be(AgentOptions.DefaultMaxConsecutiveFailures);
        actual.Agent.Temperature.Should().BeNull();
        actual.Agent.MaxOutputTokens.Should().BeNull();
        actual.Agent.MaxConversationCharacters.Should().BeNull();
        actual.Agent.ToolCalls.Should().Be(AgentOptions.DefaultToolCalls);
        actual.Agent.VerifyChange.Should().BeFalse("the verification of a change in one call is switched off by default");
        actual.Permissions.Mode.Should().Be(PermissionMode.Default);
        actual.Permissions.Rules.Should().BeEmpty();
        actual.Limits.MaxDuration.Should().BeNull();
        actual.Limits.MaxCost.Should().BeNull();
        actual.Retry.MaxAttempts.Should().Be(RetryOptions.DefaultMaxAttempts);
        actual.Retry.InitialDelay.Should().Be(RetryOptions.DefaultInitialDelay);
        actual.Pricing.Models.Should().BeEmpty();
        actual.Pricing.Currency.Should().Be("USD");
        actual.AuditDirectory.Should().BeNull();
        actual.GetAuditKey().Should().BeNull();
        actual.Secrets.Count.Should().Be(0);
        actual.Sources.Should().Equal(file);

        var sandbox = actual.CreateSandboxOptions(workspace);

        sandbox.WorkspaceRoot.Should().Be(workspace);
        sandbox.AllowedExecutables.Should().Equal(SandboxOptions.DefaultAllowedExecutables);
        sandbox.InheritedVariables.Should().Equal(SandboxOptions.DefaultInheritedVariables);
        sandbox.Variables.Should().BeEmpty();
        sandbox.Timeout.Should().Be(TimeSpan.FromMinutes(5));
        sandbox.MaxOutputCharacters.Should().Be(SandboxOptions.DefaultMaxOutputCharacters);
        sandbox.Launcher.Should().BeNull();
    }

    [Theory]
    [InlineData("text", ToolCallForm.Text)]
    [InlineData("native", ToolCallForm.Native)]
    [InlineData("auto", ToolCallForm.Auto)]
    public void Load_Should_ReadTheFormOfTheToolCalls_FromAFileOrFromTheEnvironment(string value, ToolCallForm expected)
    {
        var file = write("agent.json", $$"""{ "model": "m", "toolCalls": "{{value}}" }""");
        var plain = write("plain.json", """{ "model": "m" }""");

        AgentConfigurationLoader.Load([file], noEnvironment).Agent.ToolCalls.Should().Be(expected);
        AgentConfigurationLoader.Load([plain], new Dictionary<string, string> { ["MTPR_AGENT_TOOLCALLS"] = value }).Agent.ToolCalls.Should().Be(expected);
    }

    [Fact]
    public void Load_Should_RefuseAFormOfTheToolCallsThatDoesNotExist()
    {
        var file = write("agent.json", """{ "model": "m", "toolCalls": "both" }""");

        var act = () => AgentConfigurationLoader.Load([file], noEnvironment);

        act.Should().Throw<ConfigurationException>().Which.Problems.Should().Equal($"{file}: $.toolCalls: value is not one of the allowed values.");
    }

    [Theory]
    [InlineData("true", true)]
    [InlineData("false", false)]
    public void Load_Should_ReadTheSwitchOfTheVerificationOfAChange_FromAFileOrFromTheEnvironment(string value, bool expected)
    {
        var file = write("agent.json", $$"""{ "model": "m", "verifyChange": {{value}} }""");
        var plain = write("plain.json", """{ "model": "m" }""");

        AgentConfigurationLoader.Load([file], noEnvironment).Agent.VerifyChange.Should().Be(expected);
        AgentConfigurationLoader.Load([plain], new Dictionary<string, string> { ["MTPR_AGENT_VERIFYCHANGE"] = value }).Agent.VerifyChange.Should().Be(expected);

        // A later source replaces the switch of an earlier one, as it replaces any single setting.
        AgentConfigurationLoader.Load([file], new Dictionary<string, string> { ["MTPR_AGENT_VERIFYCHANGE"] = (!expected).ToString() }).Agent.VerifyChange.Should().Be(!expected);
    }

    [Fact]
    public void Load_Should_RefuseASwitchOfTheVerificationOfAChange_ThatIsNoTruthValue()
    {
        var file = write("agent.json", """{ "model": "m", "verifyChange": "yes" }""");
        var plain = write("plain.json", """{ "model": "m" }""");

        var fromFile = () => AgentConfigurationLoader.Load([file], noEnvironment);
        var fromEnvironment = () => AgentConfigurationLoader.Load([plain], new Dictionary<string, string> { ["MTPR_AGENT_VERIFYCHANGE"] = "yes" });

        fromFile.Should().Throw<ConfigurationException>().Which.Problems.Should().ContainSingle().Which.Should().StartWith($"{file}: $.verifyChange:");
        fromEnvironment.Should().Throw<ConfigurationException>().Which.Problems.Should().Equal(
            "MTPR_AGENT_VERIFYCHANGE: The value 'yes' does not fit the setting 'verifyChange', which is of the type boolean.");
    }

    [Fact]
    public void Load_Should_ReadEverySetting()
    {
        var auditDirectory = PathOf("audit");
        var file = write("agent.json", $$"""
            {
              "model": "gpt-4o",
              "maxIterations": 60,
              "maxConsecutiveFailures": 5,
              "temperature": 0.2,
              "maxOutputTokens": 4096,
              "maxConversationCharacters": 400000,
              "toolCalls": "native",
              "permissions": {
                "mode": "acceptEdits",
                "rules": [
                  { "access": "read", "pattern": "**/.env", "decision": "deny" },
                  { "tool": "run_command", "pattern": "dotnet test*", "decision": "allow" },
                  { "tool": "git", "decision": "ask" }
                ]
              },
              "sandbox": {
                "allowedExecutables": ["dotnet", "git", "node"],
                "inheritedVariables": ["PATH", "HOME"],
                "additionalInheritedVariables": ["HTTPS_PROXY"],
                "variables": { "DOTNET_CLI_TELEMETRY_OPTOUT": "1" },
                "commandTimeoutSeconds": 120.5,
                "maxOutputCharacters": 50000,
                "launcher": { "fileName": "bwrap", "arguments": ["--bind", "{workspace}", "{workspace}", "--"] }
              },
              "limits": {
                "maxDurationSeconds": 1800,
                "maxTotalTokens": 3000000000,
                "maxCost": 2.5,
                "maxModelCalls": 150,
                "maxToolCalls": 400,
                "maxToolOutputCharacters": 60000
              },
              "retry": { "maxAttempts": 6, "initialDelaySeconds": 0.5, "maxDelaySeconds": 20 },
              "pricing": {
                "currency": "EUR",
                "models": { "gpt-4o": { "inputPerMillionTokens": 2.5, "outputPerMillionTokens": 10 } }
              },
              "audit": { "directory": {{System.Text.Json.JsonSerializer.Serialize(auditDirectory)}}, "keyVariable": "AUDIT_SECRET" },
              "secrets": { "environmentVariables": ["*LICENSE*"] }
            }
            """);
        Dictionary<string, string> environment = new() { ["AUDIT_SECRET"] = "a key of the audit log", ["MY_LICENSE"] = "license-0123456789", ["API_KEY"] = "key-0123456789" };

        var actual = AgentConfigurationLoader.Load([file], environment);

        actual.Agent.Model.Should().Be("gpt-4o");
        actual.Agent.MaxIterations.Should().Be(60);
        actual.Agent.MaxConsecutiveFailures.Should().Be(5);
        actual.Agent.Temperature.Should().Be(0.2);
        actual.Agent.MaxOutputTokens.Should().Be(4096);
        actual.Agent.MaxConversationCharacters.Should().Be(400_000);
        actual.Agent.ToolCalls.Should().Be(ToolCallForm.Native);
        actual.Permissions.Mode.Should().Be(PermissionMode.AcceptEdits);
        actual.Permissions.Rules.Should().Equal(
            PermissionRule.ForAccess(ToolAccess.Read, PermissionDecision.Deny, "**/.env"),
            PermissionRule.ForTool("run_command", PermissionDecision.Allow, "dotnet test*"),
            PermissionRule.ForTool("git", PermissionDecision.Ask));
        actual.Limits.MaxDuration.Should().Be(TimeSpan.FromMinutes(30));
        actual.Limits.MaxTotalTokens.Should().Be(3_000_000_000);
        actual.Limits.MaxCost.Should().Be(2.5m);
        actual.Limits.MaxModelCalls.Should().Be(150);
        actual.Limits.MaxToolCalls.Should().Be(400);
        actual.Limits.MaxToolOutputCharacters.Should().Be(60_000);
        actual.Retry.MaxAttempts.Should().Be(6);
        actual.Retry.InitialDelay.Should().Be(TimeSpan.FromMilliseconds(500));
        actual.Retry.MaxDelay.Should().Be(TimeSpan.FromSeconds(20));
        actual.Pricing.Currency.Should().Be("EUR");
        actual.Pricing.Find("gpt-4o").Should().Be(new ModelPrice(2.5m, 10m));
        actual.AuditDirectory.Should().Be(auditDirectory);
        actual.GetAuditKey().Should().Equal(Encoding.UTF8.GetBytes("a key of the audit log"));
        actual.Secrets.Redact("license-0123456789 key-0123456789").Should().Be("[secret removed] key-0123456789");

        var sandbox = actual.CreateSandboxOptions(workspace);

        sandbox.AllowedExecutables.Should().Equal("dotnet", "git", "node");
        sandbox.InheritedVariables.Should().Equal("PATH", "HOME", "HTTPS_PROXY");
        sandbox.Variables.Should().Equal(new Dictionary<string, string> { ["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1" });
        sandbox.Timeout.Should().Be(TimeSpan.FromSeconds(120.5));
        sandbox.MaxOutputCharacters.Should().Be(50_000);
        sandbox.Launcher.Should().BeEquivalentTo(new SandboxLauncher("bwrap", ["--bind", "{workspace}", "{workspace}", "--"]));
    }

    [Theory]
    [InlineData("default", PermissionMode.Default)]
    [InlineData("acceptEdits", PermissionMode.AcceptEdits)]
    [InlineData("automatic", PermissionMode.Automatic)]
    [InlineData("readOnly", PermissionMode.ReadOnly)]
    [InlineData("autonomous", PermissionMode.Autonomous)]
    public void Load_Should_KnowEveryPermissionMode(string name, PermissionMode expected)
    {
        var file = write("agent.json", $$"""{ "model": "m", "permissions": { "mode": "{{name}}" } }""");

        AgentConfigurationLoader.Load([file], noEnvironment).Permissions.Mode.Should().Be(expected);
    }

    [Fact]
    public void Load_Should_AddVariablesToTheDefaultOnes_When_OnlyAdditionalOnesAreGiven()
    {
        var file = write("agent.json", """{ "model": "m", "sandbox": { "additionalInheritedVariables": ["HTTPS_PROXY"], "launcher": { "fileName": "wrap" } } }""");

        var sandbox = AgentConfigurationLoader.Load([file], noEnvironment).CreateSandboxOptions(workspace);

        sandbox.InheritedVariables.Should().Equal([.. SandboxOptions.DefaultInheritedVariables, "HTTPS_PROXY"]);
        sandbox.Launcher.Should().BeEquivalentTo(new SandboxLauncher("wrap", []));
    }

    [Fact]
    public void Load_Should_UseTheDefaultPatternsForSecrets_AndGiveACopyOfTheAuditKey()
    {
        var file = write("agent.json", """{ "model": "m", "audit": { "keyVariable": "AUDIT_SECRET" } }""");
        Dictionary<string, string> environment = new() { ["AUDIT_SECRET"] = "audit-key-0123", ["GAPGPT_API_KEY"] = "key-0123456789" };

        var actual = AgentConfigurationLoader.Load([file], environment);

        actual.Secrets.Redact("key-0123456789 audit-key-0123").Should().Be("[secret removed] [secret removed]");
        actual.GetAuditKey().Should().NotBeSameAs(actual.GetAuditKey()).And.Equal(Encoding.UTF8.GetBytes("audit-key-0123"));
    }

    [Fact]
    public void Load_Should_LetALaterFileReplaceSingleSettingsOfAnEarlierOne()
    {
        var machine = write("machine.json", """
            {
              "model": "gpt-4o-mini",
              "maxIterations": 30,
              "permissions": { "mode": "readOnly", "rules": [ { "access": "read", "pattern": "**/.env", "decision": "deny" } ] },
              "limits": { "maxCost": 1, "maxToolCalls": 100 },
              "pricing": { "models": { "gpt-4o-mini": { "inputPerMillionTokens": 0.15, "outputPerMillionTokens": 0.6 } } }
            }
            """);
        var user = write("user.json", """
            {
              "model": "gpt-4o",
              "permissions": { "rules": [ { "tool": "git", "decision": "ask" } ] },
              "limits": { "maxCost": 5 },
              "pricing": { "models": { "gpt-4o": { "inputPerMillionTokens": 2.5, "outputPerMillionTokens": 10 } } },
              "retry": { "maxAttempts": 2 }
            }
            """);

        var actual = AgentConfigurationLoader.Load([machine, PathOf("missing.json"), user], noEnvironment);

        actual.Agent.Model.Should().Be("gpt-4o");
        actual.Agent.MaxIterations.Should().Be(30);

        // A section is merged setting by setting; a list is replaced as a whole.
        actual.Permissions.Mode.Should().Be(PermissionMode.ReadOnly);
        actual.Permissions.Rules.Should().Equal(PermissionRule.ForTool("git", PermissionDecision.Ask));
        actual.Limits.MaxCost.Should().Be(5m);
        actual.Limits.MaxToolCalls.Should().Be(100);
        actual.Pricing.Models.Keys.Should().BeEquivalentTo("gpt-4o-mini", "gpt-4o");
        actual.Retry.MaxAttempts.Should().Be(2);
        actual.Sources.Should().Equal(machine, user);
    }

    [Fact]
    public void Load_Should_LetEnvironmentVariablesReplaceSingleSettings_WhateverTheCaseOfTheirNames()
    {
        var file = write("agent.json", """{ "model": "gpt-4o-mini", "maxIterations": 30, "limits": { "maxCost": 1, "maxToolCalls": 100 } }""");
        Dictionary<string, string> environment = new()
        {
            ["MTPR_AGENT_MODEL"] = "gpt-4o",
            ["mtpr_agent_limits__maxcost"] = "7.25",
            ["MTPR_AGENT_LIMITS__MAXTOTALTOKENS"] = "5000000000",
            ["MTPR_AGENT_PERMISSIONS__MODE"] = "readOnly",
            ["MTPR_AGENT_RETRY__INITIALDELAYSECONDS"] = "0.5",
            ["MTPR_AGENT_AUDIT__DIRECTORY"] = PathOf("audit"),
            ["PATH"] = "/usr/bin"
        };

        var actual = AgentConfigurationLoader.Load([file], environment);

        actual.Agent.Model.Should().Be("gpt-4o");
        actual.Agent.MaxIterations.Should().Be(30);
        actual.Limits.MaxCost.Should().Be(7.25m);
        actual.Limits.MaxToolCalls.Should().Be(100);
        actual.Limits.MaxTotalTokens.Should().Be(5_000_000_000);
        actual.Permissions.Mode.Should().Be(PermissionMode.ReadOnly);
        actual.Retry.InitialDelay.Should().Be(TimeSpan.FromMilliseconds(500));
        actual.AuditDirectory.Should().Be(PathOf("audit"));
        actual.Sources.Should().Equal(file, "environment variables");
    }

    [Fact]
    public void Load_Should_LetTheSettingsOfTheHostReplaceThoseOfEveryOtherSource()
    {
        var file = write("agent.json", """{ "model": "m", "permissions": { "mode": "readOnly" }, "limits": { "maxCost": 1, "maxToolCalls": 100 } }""");
        Dictionary<string, string> environment = new() { ["MTPR_AGENT_PERMISSIONS__MODE"] = "autonomous", ["MTPR_AGENT_LIMITS__MAXCOST"] = "2" };
        var own = JsonNode.Parse("""{ "permissions": { "mode": "automatic" }, "limits": { "maxCost": 0.5 } }""")!.AsObject();

        var actual = AgentConfigurationLoader.Load([file], environment, own);
        var without = AgentConfigurationLoader.Load([file], environment, own: null);

        actual.Agent.Model.Should().Be("m");
        actual.Permissions.Mode.Should().Be(PermissionMode.Automatic);
        actual.Limits.MaxCost.Should().Be(0.5m);
        actual.Limits.MaxToolCalls.Should().Be(100);
        actual.Sources.Should().Equal(file, "environment variables", "settings of the host");

        // A host reads the configuration again for every run, so its settings stay as they are.
        own.ToJsonString().Should().Be("""{"permissions":{"mode":"automatic"},"limits":{"maxCost":0.5}}""");

        without.Permissions.Mode.Should().Be(PermissionMode.Autonomous);
        without.Limits.MaxCost.Should().Be(2m);
        without.Sources.Should().Equal(file, "environment variables");
    }

    [Theory]
    [InlineData("""{ "limits": { "maxCost": 1, "maxCost": 2 } }""", "settings of the host: The settings cannot be read as JSON:")]
    [InlineData("""{ "limits": { "maxCosts": 1 } }""", "settings of the host: $.limits.maxCosts: no value is allowed here.")]
    [InlineData("""{ "limits": { "maxCost": 0 } }""", "$.limits: maxCost ('0') must be a non-negative and non-zero value.")]
    public void Load_Should_Throw_When_TheSettingsOfTheHostCannotBeUsed(string json, string expected)
    {
        var file = write("agent.json", """{ "model": "m" }""");

        var act = () => AgentConfigurationLoader.Load([file], noEnvironment, JsonNode.Parse(json)!.AsObject());

        act.Should().Throw<ConfigurationException>().Which.Problems.Should().ContainSingle().Which.Should().StartWith(expected);
    }

    [Fact]
    public void Load_Should_WorkWithoutAnyFile_When_TheEnvironmentNamesTheModel()
    {
        var actual = AgentConfigurationLoader.Load([], new Dictionary<string, string> { ["MTPR_AGENT_MODEL"] = "gpt-4o" });

        actual.Agent.Model.Should().Be("gpt-4o");
        actual.Sources.Should().Equal("environment variables");
    }

    [Fact]
    public void Load_Should_ReadTheEnvironmentOfTheProcess_When_NoneIsGiven()
    {
        var file = write("agent.json", """{ "model": "from-the-file" }""");

        Environment.SetEnvironmentVariable("MTPR_AGENT_MODEL", "from-the-process");

        try
        {
            AgentConfigurationLoader.Load([file]).Agent.Model.Should().Be("from-the-process");
        }
        finally
        {
            Environment.SetEnvironmentVariable("MTPR_AGENT_MODEL", null);
        }
    }

    [Fact]
    public void Describe_Should_ShowTheSettingsInEffect()
    {
        var file = write("agent.json", """{ "model": "gpt-4o-mini", "limits": { "maxCost": 1 } }""");

        var actual = AgentConfigurationLoader.Load([file], new Dictionary<string, string> { ["MTPR_AGENT_LIMITS__MAXCOST"] = "3" }).Describe();

        actual.ReplaceLineEndings("\n").Should().Be("{\n  \"model\": \"gpt-4o-mini\",\n  \"limits\": {\n    \"maxCost\": 3\n  }\n}");
    }

    [Theory]
    [InlineData("""{ "model": "m" }""", null)]
    [InlineData("""{ "model": "m", "limits": { "maxCost": 1 }, "pricing": { "models": { "m*": { "inputPerMillionTokens": 1, "outputPerMillionTokens": 2 } } } }""", null)]
    [InlineData(
        """{ "model": "m", "limits": { "maxCost": 1 }, "pricing": { "models": { "other": { "inputPerMillionTokens": 1, "outputPerMillionTokens": 2 } } } }""",
        "A cost limit needs the price of the model 'm', because a cost that is not known cannot be limited.")]
    public void CostLimitProblem_Should_SayWhyTheCostCannotBeLimited_When_TheModelHasNoPrice(string json, string? expected)
    {
        var file = write("agent.json", json);

        AgentConfigurationLoader.Load([file], noEnvironment).CostLimitProblem.Should().Be(expected);
    }

    [Fact]
    public void CreateProductionOptions_Should_CombineTheSettingsWithWhatTheHostGives()
    {
        var file = write("agent.json", """{ "model": "m", "permissions": { "mode": "autonomous" }, "limits": { "maxToolCalls": 9 }, "retry": { "maxAttempts": 2 } }""");
        var configuration = AgentConfigurationLoader.Load([file], new Dictionary<string, string> { ["API_TOKEN"] = "token-0123456789" });
        var auditLog = new RecordingAuditLog();
        using var telemetry = new AgentTelemetry();
        var clock = new FixedTimeProvider(DateTimeOffset.UnixEpoch);

        var actual = configuration.CreateProductionOptions(workspace, auditLog, telemetry, clock);
        var defaults = configuration.CreateProductionOptions(workspace);

        actual.Permissions.Should().BeSameAs(configuration.Permissions);
        actual.Limits.Should().BeSameAs(configuration.Limits);
        actual.Retry.Should().BeSameAs(configuration.Retry);
        actual.Pricing.Should().BeSameAs(configuration.Pricing);
        actual.Secrets.Should().BeSameAs(configuration.Secrets);
        actual.AuditLog.Should().BeSameAs(auditLog);
        actual.Telemetry.Should().BeSameAs(telemetry);
        actual.TimeProvider.Should().BeSameAs(clock);
        defaults.Telemetry.Should().BeSameAs(AgentTelemetry.Default);
        defaults.TimeProvider.Should().BeSameAs(TimeProvider.System);
    }

    [Fact]
    public void CreateOptions_Should_Throw_When_AConfigurationFileLiesInsideTheWorkspace()
    {
        // A file of the repository, or a file that the agent wrote, would otherwise decide what the agent may do.
        var outside = write("machine.json", """{ "model": "m" }""");
        var inside = Path.Combine(Directory.CreateDirectory(Path.Combine(workspace, ".agent")).FullName, "agent.json");
        File.WriteAllText(inside, """{ "permissions": { "mode": "autonomous" } }""");
        var configuration = AgentConfigurationLoader.Load([outside, inside], new Dictionary<string, string> { ["MTPR_AGENT_MAXITERATIONS"] = "9" });

        var sandbox = () => configuration.CreateSandboxOptions(workspace);
        var production = () => configuration.CreateProductionOptions(workspace);
        var elsewhere = () => configuration.CreateProductionOptions(PathOf("another-workspace"));

        sandbox.Should().Throw<ArgumentException>().WithMessage($"The configuration file '{inside}' lies inside the workspace.*");
        production.Should().Throw<ArgumentException>().WithMessage($"The configuration file '{inside}' lies inside the workspace.*");
        elsewhere.Should().NotThrow();
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public void CreateOptions_Should_Throw_When_TheWorkspaceIsMissing(string? root)
    {
        var configuration = AgentConfigurationLoader.Load([write("agent.json", """{ "model": "m" }""")], noEnvironment);

        var sandbox = () => configuration.CreateSandboxOptions(root!);
        var production = () => configuration.CreateProductionOptions(root!);

        sandbox.Should().Throw<ArgumentException>();
        production.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Load_Should_Throw_When_TheModelIsNotSet()
    {
        var file = write("agent.json", """{ "maxIterations": 30 }""");

        var act = () => AgentConfigurationLoader.Load([file], noEnvironment);

        act.Should().Throw<ConfigurationException>()
            .WithMessage("The configuration of the agent is not valid. $: The setting 'model' is missing. Name the model in a configuration file or in the environment variable MTPR_AGENT_MODEL.")
            .Which.Problems.Should().ContainSingle();
    }

    [Theory]
    [InlineData("""{ "model": "m", """, "The settings cannot be read as JSON:")]
    [InlineData("""{ "model": "m", "model": "n" }""", "The settings cannot be read as JSON:")]
    [InlineData("""{ "model": "m", "colour": "blue" }""", "$.colour: no value is allowed here.")]
    [InlineData("""{ "model": 7 }""", "$.model: expected type string.")]
    [InlineData("""{ "model": "m", "permissions": { "mode": "trusting" } }""", "$.permissions.mode: value is not one of the allowed values.")]
    [InlineData("""{ "model": "m", "permissions": { "rules": [ { "tool": "git" } ] } }""", "$.permissions.rules[0]: required property 'decision' is missing.")]
    [InlineData("""{ "model": "m", "limits": { "maxToolCalls": 1.5 } }""", "$.limits.maxToolCalls: expected type integer.")]
    [InlineData("""["model"]""", "$: expected type object.")]
    public void Load_Should_Throw_When_AFileDoesNotHaveTheFormOfTheConfiguration(string json, string expected)
    {
        var file = write("agent.json", json);

        var act = () => AgentConfigurationLoader.Load([file], noEnvironment);

        act.Should().Throw<ConfigurationException>().Which.Problems.Should().ContainSingle().Which.Should().StartWith($"{file}: {expected}");
    }

    [Fact]
    public void Load_Should_Throw_When_AFileCannotBeOpened()
    {
        var file = write("agent.json", """{ "model": "m" }""");

        using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            var act = () => AgentConfigurationLoader.Load([file], noEnvironment);

            act.Should().Throw<ConfigurationException>().Which.Problems.Should().ContainSingle().Which.Should().StartWith($"{file}: The settings cannot be read as JSON:");
        }
    }

    [Fact]
    public void Load_Should_Throw_When_AFileMayNotBeRead()
    {
        if (OperatingSystem.IsWindows() || Environment.IsPrivilegedProcess)
        {
            Assert.Skip("The mode of a file keeps nobody from reading it on Windows, and no administrator elsewhere.");

            // The analyzer of the platforms does not know that a skipped test ends here.
            return;
        }

        var file = write("agent.json", """{ "model": "m" }""");
        File.SetUnixFileMode(file, UnixFileMode.None);

        try
        {
            var act = () => AgentConfigurationLoader.Load([file], noEnvironment);

            act.Should().Throw<ConfigurationException>().Which.Problems.Should().ContainSingle().Which.Should().StartWith($"{file}: The settings cannot be read as JSON:");
        }
        finally
        {
            File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }
    }

    [Theory]
    [InlineData("MTPR_AGENT_COLOUR", "blue", "MTPR_AGENT_COLOUR: The environment variable names no setting with a single value. Lists and named entries are set in a configuration file.")]
    [InlineData("MTPR_AGENT_", "x", "MTPR_AGENT_: The environment variable names no setting with a single value. Lists and named entries are set in a configuration file.")]
    [InlineData("MTPR_AGENT_PERMISSIONS__RULES", "[]", "MTPR_AGENT_PERMISSIONS__RULES: The environment variable names no setting with a single value. Lists and named entries are set in a configuration file.")]
    [InlineData("MTPR_AGENT_LIMITS", "{}", "MTPR_AGENT_LIMITS: The environment variable names no setting with a single value. Lists and named entries are set in a configuration file.")]
    [InlineData("MTPR_AGENT_MODEL__NAME", "m", "MTPR_AGENT_MODEL__NAME: The environment variable names no setting with a single value. Lists and named entries are set in a configuration file.")]
    [InlineData("MTPR_AGENT_PRICING__MODELS__GPT__INPUTPERMILLIONTOKENS", "1", "MTPR_AGENT_PRICING__MODELS__GPT__INPUTPERMILLIONTOKENS: The environment variable names no setting with a single value. Lists and named entries are set in a configuration file.")]
    [InlineData("MTPR_AGENT_LIMITS__MAXCOST", "cheap", "MTPR_AGENT_LIMITS__MAXCOST: The value 'cheap' does not fit the setting 'limits.maxCost', which is of the type number.")]
    [InlineData("MTPR_AGENT_MAXITERATIONS", "2.5", "MTPR_AGENT_MAXITERATIONS: The value '2.5' does not fit the setting 'maxIterations', which is of the type integer.")]
    [InlineData("MTPR_AGENT_PERMISSIONS__MODE", "trusting", "environment variables: $.permissions.mode: value is not one of the allowed values.")]
    public void Load_Should_Throw_When_AnEnvironmentVariableCannotBeUsed(string name, string value, string expected)
    {
        var file = write("agent.json", """{ "model": "m" }""");

        var act = () => AgentConfigurationLoader.Load([file], new Dictionary<string, string> { [name] = value });

        act.Should().Throw<ConfigurationException>().Which.Problems.Should().Equal(expected);
    }

    [Theory]
    [InlineData("""{ "model": " " }""", "$: The value cannot be an empty string or composed entirely of whitespace.")]
    [InlineData("""{ "model": "m", "maxIterations": 0 }""", "$: maxIterations ('0') must be greater than or equal to '1'.")]
    [InlineData("""{ "model": "m", "maxIterations": 10000000000 }""", "$: The number of 'maxIterations' is out of range.")]
    [InlineData("""{ "model": "m", "maxOutputTokens": -10000000000 }""", "$: The number of 'maxOutputTokens' is out of range.")]
    [InlineData("""{ "model": "m", "temperature": 1e400 }""", "$: The number of 'temperature' is out of range.")]
    [InlineData("""{ "model": "m", "permissions": { "rules": [ { "decision": "deny" } ] } }""", "$.permissions.rules[0]: A rule is for the calls of a tool or for a kind of access: give either 'tool' or 'access'.")]
    [InlineData("""{ "model": "m", "permissions": { "rules": [ { "tool": "git", "decision": "ask" }, { "tool": "git", "access": "write", "decision": "deny" } ] } }""", "$.permissions.rules[1]: A rule is for the calls of a tool or for a kind of access: give either 'tool' or 'access'.")]
    [InlineData("""{ "model": "m", "permissions": { "rules": [ { "access": "read", "pattern": " ", "decision": "deny" } ] } }""", "$.permissions.rules[0]: The value cannot be an empty string or composed entirely of whitespace.")]
    [InlineData("""{ "model": "m", "sandbox": { "allowedExecutables": ["dotnet", ""] } }""", "$.sandbox: The value cannot be an empty string or composed entirely of whitespace.")]
    [InlineData("""{ "model": "m", "sandbox": { "commandTimeoutSeconds": 0 } }""", "$.sandbox: timeout ('00:00:00') must be greater than '00:00:00'.")]
    [InlineData("""{ "model": "m", "sandbox": { "commandTimeoutSeconds": -1 } }""", "$.sandbox: The seconds of 'commandTimeoutSeconds' must be between 0 and 4000000.")]
    [InlineData("""{ "model": "m", "sandbox": { "maxOutputCharacters": 0 } }""", "$.sandbox: maxOutputCharacters ('0') must be greater than or equal to '1'.")]
    [InlineData("""{ "model": "m", "sandbox": { "launcher": { "fileName": " " } } }""", "$.sandbox: The value cannot be an empty string or composed entirely of whitespace.")]
    [InlineData("""{ "model": "m", "limits": { "maxDurationSeconds": 5000000 } }""", "$.limits: The seconds of 'maxDurationSeconds' must be between 0 and 4000000.")]
    [InlineData("""{ "model": "m", "limits": { "maxCost": 0 } }""", "$.limits: maxCost ('0') must be a non-negative and non-zero value.")]
    [InlineData("""{ "model": "m", "limits": { "maxTotalTokens": 1e30 } }""", "$.limits: The number of 'maxTotalTokens' is out of range.")]
    [InlineData("""{ "model": "m", "retry": { "maxAttempts": 0 } }""", "$.retry: maxAttempts ('0') must be greater than or equal to '1'.")]
    [InlineData("""{ "model": "m", "retry": { "initialDelaySeconds": 10, "maxDelaySeconds": 5 } }""", "$.retry: maxDelay ('00:00:05') must be greater than or equal to '00:00:10'.")]
    [InlineData("""{ "model": "m", "pricing": { "currency": " " } }""", "$.pricing: The value cannot be an empty string or composed entirely of whitespace.")]
    [InlineData("""{ "model": "m", "pricing": { "models": { "m": { "inputPerMillionTokens": -1, "outputPerMillionTokens": 1 } } } }""", "$.pricing: models ('-1') must be a non-negative value.")]
    [InlineData("""{ "model": "m", "audit": { "directory": " " } }""", "$.audit: The value cannot be an empty string or composed entirely of whitespace.")]
    [InlineData("""{ "model": "m", "audit": { "keyVariable": "AUDIT_SECRET" } }""", "$.audit: The environment variable 'AUDIT_SECRET', which holds the key of the audit log, is not set.")]
    [InlineData("""{ "model": "m", "audit": { "keyVariable": "EMPTY_SECRET" } }""", "$.audit: The environment variable 'EMPTY_SECRET', which holds the key of the audit log, is not set.")]
    public void Load_Should_Throw_When_ASettingHasAValueThatCannotBeUsed(string json, string expected)
    {
        var file = write("agent.json", json);

        var act = () => AgentConfigurationLoader.Load([file], new Dictionary<string, string> { ["EMPTY_SECRET"] = string.Empty });

        act.Should().Throw<ConfigurationException>().Which.Problems.Should().Equal(expected);
    }

    [Fact]
    public void Load_Should_NameEveryProblemAtOnce()
    {
        var first = write("first.json", """{ "colour": "blue" }""");
        var second = write("second.json", """{ "maxIterations": "many" }""");

        var act = () => AgentConfigurationLoader.Load([first, second], new Dictionary<string, string> { ["MTPR_AGENT_COLOUR"] = "red" });

        act.Should().Throw<ConfigurationException>().Which.Problems.Should().Equal(
            $"{first}: $.colour: no value is allowed here.",
            $"{second}: $.maxIterations: expected type integer.",
            "MTPR_AGENT_COLOUR: The environment variable names no setting with a single value. Lists and named entries are set in a configuration file.");
    }

    [Fact]
    public void Load_Should_NameEveryValueThatCannotBeUsedAtOnce()
    {
        var file = write("agent.json", """{ "maxIterations": 0, "limits": { "maxToolCalls": 0 }, "retry": { "maxAttempts": 0 } }""");

        var act = () => AgentConfigurationLoader.Load([file], noEnvironment);

        act.Should().Throw<ConfigurationException>().Which.Problems.Should().HaveCount(3).And.SatisfyRespectively(
            first => first.Should().StartWith("$: The setting 'model' is missing."),
            second => second.Should().StartWith("$.limits: maxToolCalls"),
            third => third.Should().StartWith("$.retry: maxAttempts"));
    }

    [Fact]
    public void Load_Should_Throw_When_AnArgumentIsMissing()
    {
        var files = () => AgentConfigurationLoader.Load(null!, noEnvironment);
        var environment = () => AgentConfigurationLoader.Load([], null!);

        files.Should().Throw<ArgumentNullException>();
        environment.Should().Throw<ArgumentNullException>();
    }

    // The settings lie next to the workspace, where a host keeps them.
    private string write(string name, string json)
    {
        var path = Path.Combine(Directory.CreateDirectory(PathOf("settings")).FullName, name);

        File.WriteAllText(path, json);

        return path;
    }
}
