using MTPR.Agent.Core.Models;
using MTPR.Agent.Evaluation.Checks;
using MTPR.Agent.Evaluation.Tests.TestDoubles;

namespace MTPR.Agent.Evaluation.Tests.Checks;

public sealed class TestsCheckTests : CheckTest
{
    private string checkDirectory => PathOf("run", "checks", "1");

    [Fact]
    public async Task Check_Should_RunTheTestsInACopyOfTheWorkspace_WithTheFilesOfTheScenarioLaidOverIt()
    {
        WriteWorkspace("src/Greeter.cs", "the code of the agent");
        WriteWorkspace("tests/GreeterTests.cs", "the tests of the agent");
        WriteWorkspace("tests/AcceptanceTests.cs", "a file of the agent with the name of a file of the scenario");
        WriteWorkspace(".git/HEAD", "what Git keeps");
        WriteWorkspace("src/bin/App.dll", "what a build wrote");
        WriteWorkspace("src/obj/project.assets.json", "what a restore wrote");
        WriteWorkspace("tests/TestResults/run.trx", "what a test run wrote");
        Write("scenarios/sample/hidden/tests/AcceptanceTests.cs", "the tests of the scenario");

        var commands = runnerWriting(passed: 5);
        TestsCheck check = new() { Overlay = "hidden", MinimumTests = 5 };

        var actual = await check.RunAsync(ContextOf(commands: commands), Token);

        actual.Should().Be(new CheckOutcome("tests with hidden", true, "5 of 5 test(s) passed."));

        // The tests ran in the copy, with the target of the scenario, and wrote their results where the check reads them.
        var command = commands.Commands.Should().ContainSingle().Subject;

        command.Line.Should().Be($"dotnet test tests/App.Tests.csproj --nologo --logger trx --results-directory {Path.Combine(checkDirectory, "TestResults")}");
        command.WorkingDirectory.Should().Be(checkDirectory);

        // The copy holds what the agent left behind, without what Git keeps and what a build writes, and the files of the scenario replace files of the same name.
        filesOf(checkDirectory).Should().Equal("TestResults/results.trx", "src/Greeter.cs", "tests/AcceptanceTests.cs", "tests/GreeterTests.cs");
        File.ReadAllText(Path.Combine(checkDirectory, "tests", "AcceptanceTests.cs")).Should().Be("the tests of the scenario");
        File.ReadAllText(PathOf("run", "workspace", "tests", "AcceptanceTests.cs")).Should().StartWith("a file of the agent", "the workspace of the run stays as the agent left it");
    }

    [Fact]
    public async Task Check_Should_TestTheTargetThatItNames_OrTheWholeWorkspace()
    {
        WriteWorkspace("App.slnx", "<Solution />");

        var commands = runnerWriting(passed: 1);

        await new TestsCheck { Target = "App.slnx" }.RunAsync(ContextOf(commands: commands), Token);
        Directory.Delete(checkDirectory, recursive: true);
        await new TestsCheck().RunAsync(ContextOf(commands: commands, scenario: Scenario with { Target = string.Empty }), Token);

        commands.Commands.Select(command => string.Join(' ', command.Arguments.Take(2))).Should().Equal("test App.slnx", "test --nologo");
    }

    [Fact]
    public async Task Check_Should_Fail_WhenTheTestsDidNotRun()
    {
        WriteWorkspace("src/Greeter.cs", "class Greeter {");

        ScriptedCommandRunner commands = new(_ => new CommandResult(1, "src/Greeter.cs(1,16): error CS1513: } expected\r\n\r\nBuild FAILED.\r\n"));

        var actual = await new TestsCheck().RunAsync(ContextOf(commands: commands), Token);

        actual.Should().Be(new CheckOutcome("tests", false, "The tests did not run. src/Greeter.cs(1,16): error CS1513: } expected\n\nBuild FAILED."));
    }

    [Fact]
    public async Task Check_Should_NameTheTestsThatFailed()
    {
        WriteWorkspace("src/Greeter.cs", "code");

        var commands = runnerWriting(passed: 2, exitCode: 1, "A", "B", "C", "D", "E", "F");

        var actual = await new TestsCheck().RunAsync(ContextOf(commands: commands), Token);

        actual.Should().Be(new CheckOutcome("tests", false, "6 of 8 test(s) failed: A, B, C, D, E."));
    }

    [Fact]
    public async Task Check_Should_Fail_WhenTheTestRunFailedAlthoughNoTestDid()
    {
        WriteWorkspace("src/Greeter.cs", "code");

        var actual = await new TestsCheck().RunAsync(ContextOf(commands: runnerWriting(passed: 3, exitCode: 1)), Token);

        actual.Should().Be(new CheckOutcome("tests", false, "The test run ended with the exit code 1, although none of its 3 test(s) failed."));
    }

    [Fact]
    public async Task Check_Should_Fail_WhenFewerTestsRanThanExpected()
    {
        WriteWorkspace("src/Greeter.cs", "code");

        var actual = await new TestsCheck { MinimumTests = 4 }.RunAsync(ContextOf(commands: runnerWriting(passed: 3)), Token);

        actual.Should().Be(new CheckOutcome("tests", false, "3 test(s) ran, and the check expects at least 4."));
    }

    [Fact]
    public async Task Check_Should_ExpectThatTheTestsFail_OnCodeWithADefect()
    {
        WriteWorkspace("src/Greeter.cs", "code");

        TestsCheck check = new() { Name = "the tests notice the defect", Expect = TestExpectation.Fail };

        var noticed = await check.RunAsync(ContextOf(commands: runnerWriting(passed: 4, exitCode: 1, "Greet_Should_NameThePerson")), Token);

        Directory.Delete(checkDirectory, recursive: true);

        var missed = await check.RunAsync(ContextOf(commands: runnerWriting(passed: 5)), Token);

        noticed.Should().Be(new CheckOutcome("the tests notice the defect", true, "1 of 5 test(s) fail on the changed code, so the tests notice it."));
        missed.Should().Be(new CheckOutcome("the tests notice the defect", false, "All 5 test(s) pass on the changed code, so the tests do not notice it."));
    }

    [Fact]
    public void Problem_Should_BeReported_ForACheckThatCannotRun()
    {
        Directory.CreateDirectory(PathOf("scenarios", "sample", "hidden"));

        new TestsCheck { MinimumTests = 0 }.Problem(Scenario).Should().Be("expects fewer than one test.");
        new TestsCheck { Overlay = "mutant" }.Problem(Scenario).Should().Be("names the directory 'mutant', which the scenario does not have.");
        new TestsCheck { Overlay = "hidden" }.Problem(Scenario).Should().BeNull();
        new TestsCheck().Problem(Scenario).Should().BeNull();
    }

    /// <returns>A runner that stands in for the test runner of the SDK: it writes a result file where the command asks for it.</returns>
    private static ScriptedCommandRunner runnerWriting(int passed, int exitCode = 0, params string[] failed) =>
        new(command =>
        {
            TestResultFile.Write(command.ValueOf("--results-directory"), "results.trx", passed, failed);

            return new CommandResult(exitCode, "The output of the test run.");
        });

    private static List<string> filesOf(string directory) =>
    [
        .. Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(directory, file).Replace('\\', '/'))
            .Order(StringComparer.Ordinal),
    ];
}
