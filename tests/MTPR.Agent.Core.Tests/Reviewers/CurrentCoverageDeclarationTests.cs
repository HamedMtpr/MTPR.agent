using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Reviewers;
using MTPR.Agent.Core.Tests.Tools;

namespace MTPR.Agent.Core.Tests.Reviewers;

public sealed class CurrentCoverageDeclarationTests : WorkspaceTestBase
{
    private const string calculator = "public static class Calculator { public static int Add(int a, int b) => a + b; }";

    private const string shape = "public interface IShape { double Area(); }";

    private const string calculatorReport =
        "<coverage lines-valid=\"1\" lines-covered=\"1\" branches-valid=\"0\" branches-covered=\"0\"><packages><package><classes>"
        + "<class name=\"Calculator\" filename=\"src/Calculator.cs\"><lines><line number=\"1\" hits=\"1\" /></lines></class>"
        + "</classes></package></packages></coverage>";

    [Fact]
    public void Format_ReturnsEvidenceWhen_UncoveredChangedFilesDeclareNoExecutableCode()
    {
        var (session, changes) = arrange(
            ("src/Calculator.cs", calculator),
            ("src/IShape.cs", shape),
            ("src/Color.cs", "public enum Color { Red, Green }"),
            ("src/Size.CS", "public enum Size { Small, Large }"));

        var evidence = CurrentCoverageEvidence.Format(session, changes, Root);

        evidence.Should().Contain("\"changedFilesWithoutExecutableCode\":[\"src/Color.cs\",\"src/IShape.cs\",\"src/Size.CS\"]");
    }

    [Fact]
    public void Format_ListsNoFileWithoutExecutableCodeWhen_EveryChangedFileIsCovered()
    {
        var (session, changes) = arrange(("src/Calculator.cs", calculator));

        var evidence = CurrentCoverageEvidence.Format(session, changes, Root);

        evidence.Should().Contain("\"changedFilesWithoutExecutableCode\":[]");
    }

    [Theory]
    [InlineData("src/Subtractor.cs", "public static class Subtractor { public static int Subtract(int a, int b) => a - b; }")]
    [InlineData("src/Subtractor.CS", "public static class Subtractor { public static int Subtract(int a, int b) => a - b; }")]
    [InlineData("src/Broken.cs", "public interface IBroken {")]
    [InlineData("src/Conditional.cs", "#if DEBUG\npublic class Hidden { int F() => 1; }\n#endif")]
    [InlineData("src/Module.fs", "module Shapes")]
    [InlineData("src/Shape.vb", "Public Interface IShape\nEnd Interface")]
    public void Format_ThrowsWhen_UncoveredChangedFileMayDeclareExecutableCode(string file, string content)
    {
        // The interface needs no coverage, but it does not excuse the other uncovered file.
        var (session, changes) = arrange(("src/Calculator.cs", calculator), ("src/IShape.cs", shape), (file, content));

        var act = () => CurrentCoverageEvidence.Format(session, changes, Root);

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("Coverage is missing for one or more changed production files.");
    }

    private (CodingSession Session, ReviewChangeInput Changes) arrange(params (string Name, string Content)[] files)
    {
        Directory.CreateDirectory(PathOf("src"));
        foreach (var (name, content) in files)
        {
            File.WriteAllText(PathOf(name), content);
        }

        // The files are revealed only by the staged Git diff, as when they are changed outside the agent tools.
        var changes = new ReviewChangeInput(string.Concat(files.Select(file => $"diff --git a/{file.Name} b/{file.Name}\n")), "", []);
        var session = new CodingSession();
        session.RecordTests(true, 1);
        session.SetTestCoverage(new CoverageEvidence(changes, [calculatorReport]));

        return (session, changes);
    }
}
