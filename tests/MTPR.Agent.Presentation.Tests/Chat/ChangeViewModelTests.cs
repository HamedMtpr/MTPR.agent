using MTPR.Agent.Client;
using MTPR.Agent.Presentation.Chat;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Presentation.Tests.Chat;

public sealed class ChangeViewModelTests : UnitTest
{
    private const string difference = "@@ -1 +1 @@\n-Hello\n+Good day\n";

    [Fact]
    public void Change_Should_SayWhatHappenedToTheFile_AndShowItsLinesWhenTheUserWantsThem()
    {
        ChangeViewModel change = new(new("src/Greeter.cs", "modified", 1, 1, difference), isExpanded: false);
        List<string?> raised = [];

        change.PropertyChanged += (_, changed) => raised.Add(changed.PropertyName);

        change.Verb.Should().Be("Modified");
        change.Path.Should().Be("src/Greeter.cs");
        change.Size.Should().Be("+1 -1");
        change.Remark.Should().BeEmpty();
        change.IsExpanded.Should().BeFalse();
        change.Lines.Should().BeEmpty();

        change.IsExpanded = true;

        change.Lines.Select(line => line.Text).Should().Equal("@@ -1 +1 @@", "Hello", "Good day");
        raised.Should().Equal(nameof(ChangeViewModel.IsExpanded), nameof(ChangeViewModel.Lines));
    }

    [Fact]
    public void Change_Should_SayWhereAFileWasBefore()
    {
        ChangeViewModel change = new(new("src/Greeting.cs", "renamed", 0, 0, "") { OldPath = "src/Greeter.cs" }, isExpanded: true);

        change.Verb.Should().Be("Renamed");
        change.Path.Should().Be("src/Greeter.cs \u2192 src/Greeting.cs");
        change.Lines.Should().BeEmpty();
    }

    [Theory]
    [InlineData("modified", null, "The difference of this file cannot be shown.")]
    [InlineData("added", "", "The file is empty.")]
    [InlineData("deleted", "", "The file is empty.")]
    [InlineData("renamed", "", "The content of the file stays the same.")]
    [InlineData("modified", difference, "")]
    public void Remark_Should_SayWhyThereAreNoLines(string type, string? lines, string expected) =>
        new ChangeViewModel(new("src/Greeter.cs", type, 0, 0, lines), isExpanded: true).Remark.Should().Be(expected);

    [Theory]
    [InlineData(2, true)]
    [InlineData(3, false)]
    public void Of_Should_ShowOnlyTheNamesOfManyFiles(int files, bool expected)
    {
        var changes = ChangeViewModel.Of([.. Enumerable.Range(1, files).Select(number => new ChangeInfo($"{number}.cs", "added", 1, 0, difference))], mostExpanded: 2);

        changes.Should().HaveCount(files).And.OnlyContain(change => change.IsExpanded == expected);
    }
}
