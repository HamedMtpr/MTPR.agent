using MTPR.Agent.Core.Abstractions.Repositories;
using MTPR.Agent.Core.Abstractions.Coding;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Models.Repositories;
using MTPR.Agent.Core.Policies;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Policies;
public sealed class VerifiedChangesCompletionCriteriaTests : UnitTest, IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "mtpr-criteria-" + Guid.NewGuid().ToString("N"));
    private readonly ISolutionParser solutionParser = Substitute.For<ISolutionParser>();
    private readonly IProjectParser projectParser = Substitute.For<IProjectParser>();
    private readonly VerifiedChangesCompletionCriteria criteria;
    private readonly CodingSession session = new();
    public VerifiedChangesCompletionCriteriaTests()
    {
        projectParser.ParseAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).
            Returns(call => new ProjectInfo(call.ArgAt<string>(1), "P", [], "Library", false, [], [], []));
        criteria = new("/repo", solutionParser, projectParser);
    }

    [Theory]
    [InlineData("staged")]
    [InlineData("working")]
    [InlineData("committed")]
    [InlineData("untracked")]
    [InlineData("unchanged")]
    public async Task GetUnmetAsync_ChecksReviewedWorkspaceState(string changedPart)
    {
        var reviewed = new ReviewChangeInput("staged", "working", [new UntrackedReviewFile("file", "YQ==")], "committed");
        var current = new ReviewChangeInput(
            changedPart == "staged" ? "different" : "staged",
            changedPart == "working" ? "different" : "working",
            [new UntrackedReviewFile("file", changedPart == "untracked" ? "Yg==" : "YQ==")],
            changedPart == "committed" ? "different" : "committed");
        var collector = Substitute.For<IReviewChangeInputCollector>();
        collector.CollectAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(current);
        session.RecordBuild(true);
        session.RecordTests(true, 1);
        session.SetReview(new ReviewReport([], "Reviewed.", ChangeInput: reviewed));
        var sut = new VerifiedChangesCompletionCriteria(root, solutionParser, projectParser, reviewInputCollector: collector);

        var unmet = await sut.GetUnmetAsync(session, TestContext.Current.CancellationToken);

        if (changedPart == "unchanged")
        {
            unmet.Should().BeEmpty();
        }
        else
        {
            unmet.Should().ContainSingle().Which.Should().Contain("differ from the reviewed input");
        }
    }

    [Fact]
    public async Task GetUnmetAsync_WhenReviewInputMissingOrCannotBeRead_BlocksCompletion()
    {
        var collector = Substitute.For<IReviewChangeInputCollector>();
        collector.CollectAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<ReviewChangeInput>(new InvalidOperationException()));
        session.RecordBuild(true);
        session.RecordTests(true, 1);
        var sut = new VerifiedChangesCompletionCriteria(root, solutionParser, projectParser, reviewInputCollector: collector);
        session.SetReview(new ReviewReport([], "Reviewed."));
        var missing = await sut.GetUnmetAsync(session, TestContext.Current.CancellationToken);
        session.SetReview(new ReviewReport([], "Reviewed.", ChangeInput: new ReviewChangeInput("", "", [])));
        var unavailable = await sut.GetUnmetAsync(session, TestContext.Current.CancellationToken);

        missing.Should().ContainSingle().Which.Should().Contain("does not contain");
        unavailable.Should().ContainSingle().Which.Should().Contain("could not be verified");
    }

    [Fact]
    public async Task GetUnmetAsync_Should_BlockIncompleteReview()
    {
        session.RecordBuild(true);
        session.RecordTests(true, 1);
        session.SetReview(new ReviewReport([], "Reviewed.", ["Independent reviewer unavailable"]));

        var actual = await criteria.GetUnmetAsync(session, TestContext.Current.CancellationToken);

        actual.Should().ContainSingle().Which.Should().Contain("Independent reviewer unavailable");
    }

    [Fact]
    public async Task GetUnmetAsync_Should_ReportErrorsAlongsideIncompleteReview()
    {
        session.RecordBuild(true);
        session.RecordTests(true, 1);
        session.SetReview(new ReviewReport(
            [new ReviewIssue(ReviewSeverity.Error, ReviewCategory.CodeQuality, "Error")],
            "Review incomplete.", ["Missing input"]));

        var actual = await criteria.GetUnmetAsync(session, TestContext.Current.CancellationToken);

        actual.Should().HaveCount(2);
        actual.Should().Contain(message => message.Contains("Missing input"));
        actual.Should().Contain(message => message.Contains("1 error"));
    }

    [Fact]
    public async Task GetUnmetAsync_Should_ReturnBuildAndTests_When_NothingRan()
    {
        session.SetReview(new ReviewReport([], "Reviewed."));
        var actual = await criteria.GetUnmetAsync(session, TestContext.Current.CancellationToken);
        actual.Should().HaveCount(2);
        actual[0].Should().Contain("build");
        actual[1].Should().Contain("tests");
    }

    [Fact]
    public async Task GetUnmetAsync_Should_ReturnEmpty_When_BuildAndTestsPassed()
    {
        session.RecordBuild(true);
        session.RecordTests(true, 1);
        session.SetReview(new ReviewReport([], "Reviewed."));
        var actual = await criteria.GetUnmetAsync(session, TestContext.Current.CancellationToken);
        actual.Should().BeEmpty();
    }

    [Fact]
    public async Task GetUnmetAsync_Should_ReturnUnmet_When_NoTestWasExecuted()
    {
        session.RecordBuild(true);
        session.RecordTests(true, 0);
        session.SetReview(new ReviewReport([], "Reviewed."));
        var actual = await criteria.GetUnmetAsync(session, TestContext.Current.CancellationToken);
        actual.Should().ContainSingle().Which.Should().Contain("at least one test");
    }

    [Fact]
    public async Task GetUnmetAsync_Should_ReturnUnmet_When_TargetsDiffer()
    {
        session.RecordBuild(true, "App.csproj");
        session.RecordTests(true, 1, "Other.csproj");
        session.SetReview(new ReviewReport([], "Reviewed."));
        var actual = await criteria.GetUnmetAsync(session, TestContext.Current.CancellationToken);
        actual.Should().ContainSingle().Which.Should().Contain("same target");
    }

    [Fact]
    public async Task GetUnmetAsync_Should_ReturnUnmet_When_BuildCoveredWholeWorkspaceAndTestsRanOnProject()
    {
        session.RecordBuild(true);
        session.RecordTests(true, 1, "Other.csproj");
        session.SetReview(new ReviewReport([], "Reviewed."));
        var actual = await criteria.GetUnmetAsync(session, TestContext.Current.CancellationToken);
        actual.Should().ContainSingle().Which.Should().Contain("same target");
    }

    [Fact]
    public async Task GetUnmetAsync_Should_ReturnEmpty_When_TargetsMatch()
    {
        session.RecordBuild(true, "App.csproj");
        session.RecordTests(true, 1, "App.csproj");
        session.SetReview(new ReviewReport([], "Reviewed."));
        var actual = await criteria.GetUnmetAsync(session, TestContext.Current.CancellationToken);
        actual.Should().BeEmpty();
    }

    [Fact]
    public async Task GetUnmetAsync_Should_AcceptTheSameTarget_WhenOnePathStartsWithDot()
    {
        createRootFiles("tests/Shop.Tests/Shop.Tests.csproj");

        var actual = await verifyAsync("./tests/Shop.Tests/Shop.Tests.csproj", "tests/Shop.Tests/Shop.Tests.csproj");

        actual.Should().BeEmpty();
    }

    [Fact]
    public async Task GetUnmetAsync_Should_AcceptTheSameTarget_WhenASeparatorIsRepeated()
    {
        createRootFiles("tests/Shop.Tests/Shop.Tests.csproj");

        var actual = await verifyAsync("tests/Shop.Tests/Shop.Tests.csproj", "tests//Shop.Tests/Shop.Tests.csproj");

        actual.Should().BeEmpty();
    }

    [Theory]
    [InlineData("Shop.Tests.csproj", "./Shop.Tests.csproj")]
    [InlineData(@"tests\Shop.Tests\Shop.Tests.csproj", "tests/Shop.Tests/Shop.Tests.csproj")]
    [InlineData("tests/Shop.Tests/Shop.Tests.csproj", "tests/Other/../Shop.Tests/./Shop.Tests.csproj")]
    public async Task GetUnmetAsync_Should_AcceptTheSameTarget_AlsoWhenNoFileHasItsPath(string built, string tested)
    {
        var actual = await verifyAsync(built, tested);

        actual.Should().BeEmpty();
    }

    [Fact]
    public async Task GetUnmetAsync_Should_FollowTheFileSystem_WhenOnlyTheCaseOfATargetDiffers()
    {
        createRootFiles("tests/Shop.Tests/Shop.Tests.csproj");
        const string otherCase = "TESTS/shop.tests/Shop.Tests.csproj";

        var actual = await verifyAsync("tests/Shop.Tests/Shop.Tests.csproj", otherCase);

        // Where the file system finds the file by both paths, they are one target. Where it does not, the second path names no file at all.
        actual.Should().HaveCount(File.Exists(Path.Combine(root, otherCase)) ? 0 : 1);
    }

    [Fact]
    public async Task GetUnmetAsync_Should_TellTwoProjectsApart_WhenOnlyTheCaseOfTheirPathsDiffers()
    {
        await TestDirectory.CreateCaseSensitiveAsync(root, TestContext.Current.CancellationToken);
        createRootFiles("tests/Shop.Tests/Shop.Tests.csproj", "TESTS/shop.tests/Shop.Tests.csproj");

        var actual = await verifyAsync("tests/Shop.Tests/Shop.Tests.csproj", "TESTS/shop.tests/Shop.Tests.csproj");

        actual.Should().Equal(
            "The tests ran on 'TESTS/shop.tests/Shop.Tests.csproj' but the build covered 'tests/Shop.Tests/Shop.Tests.csproj'. Build and test the same target.");
    }

    [Fact]
    public async Task GetUnmetAsync_Should_NotTakeTheWholeWorkspaceForItsOnlySolution()
    {
        createRootFiles("Shop.slnx");

        var actual = await verifyAsync(string.Empty, "Shop.slnx");

        // The command without a target finds the solution by itself today, and something else as soon as a second one lies next to it.
        actual.Should().Equal("The tests ran on 'Shop.slnx' but the build covered 'the whole workspace'. Build and test the same target.");
    }

    [Fact]
    public async Task GetUnmetAsync_Should_TellALinkFromWhatItLeadsTo()
    {
        createRootFiles("tests/Shop.Tests/Shop.Tests.csproj");
        var link = Path.Combine(root, "link");
        await DirectoryLink.CreateAsync(link, Path.Combine(root, "tests", "Shop.Tests"), TestContext.Current.CancellationToken);

        try
        {
            var actual = await verifyAsync("tests/Shop.Tests/Shop.Tests.csproj", "link/Shop.Tests.csproj");

            // MSBuild finds what a project refers to from the path that it was given, so the project behind a link can be another build.
            actual.Should().Equal(
                "The tests ran on 'link/Shop.Tests.csproj' but the build covered 'tests/Shop.Tests/Shop.Tests.csproj'. Build and test the same target.");
        }
        finally
        {
            DirectoryLink.Delete(link);
        }
    }

    [Theory]
    [InlineData("./src/App/App.csproj")]
    [InlineData("src//App/App.csproj")]
    [InlineData(@"src\App\App.csproj")]
    [InlineData("src/Other/../App/App.csproj")]
    public async Task GetUnmetAsync_Should_FindTheProjectOfTheTarget_HoweverTheTargetIsWritten(string target)
    {
        createRootFiles("src/App/App.csproj");
        session.RecordChange("src/App/View.razor");

        var actual = await verifyAsync(target);

        actual.Should().BeEmpty();
    }

    [Theory]
    [InlineData("./src/App/Program.cs")]
    [InlineData("src//App/Program.cs")]
    [InlineData(@"src\App\Program.cs")]
    [InlineData("src/Other/../App/Program.cs")]
    public async Task GetUnmetAsync_Should_FindAChangedSource_HoweverItsPathIsWritten(string changed)
    {
        createRootFiles("src/App/App.csproj", "src/App/Program.cs");

        var actual = await verifySourcesAsync([changed], "src/App/App.csproj", "src/App/Program.cs");

        actual.Should().BeEmpty();
    }

    [Fact]
    public async Task GetUnmetAsync_Should_FollowTheFileSystem_WhenOnlyTheCaseOfAChangedPathDiffers()
    {
        createRootFiles("src/App/App.csproj", "src/App/Program.cs");
        const string otherCase = "SRC/app/Program.cs";

        var actual = await verifySourcesAsync([otherCase], "src/App/App.csproj", "src/App/Program.cs");

        actual.Should().HaveCount(File.Exists(Path.Combine(root, otherCase)) ? 0 : 1);
    }

    [Fact]
    public async Task GetUnmetAsync_Should_RejectAChangedSource_WhenOnlyTheFileWithAnotherCaseIsCompiled()
    {
        await TestDirectory.CreateCaseSensitiveAsync(root, TestContext.Current.CancellationToken);
        createRootFiles("src/App/App.csproj", "src/App/Program.cs", "src/App/program.cs");

        var actual = await verifySourcesAsync(["src/App/Program.cs"], "src/App/App.csproj", "src/App/program.cs");

        actual.Should().ContainSingle().Which.Should().Contain("does not cover the changed paths: src/App/Program.cs.");
    }

    [Fact]
    public async Task GetUnmetAsync_Should_RejectAFileOfAnotherProject_WhenOnlyTheCaseOfItsPathDiffers()
    {
        await TestDirectory.CreateCaseSensitiveAsync(root, TestContext.Current.CancellationToken);
        createRootFiles("src/App/App.csproj", "SRC/app/App.csproj");
        session.RecordChange("SRC/app/View.razor");

        var actual = await verifyAsync("src/App/App.csproj");

        actual.Should().ContainSingle().Which.Should().Contain("does not cover the changed paths: SRC/app/View.razor.");
    }

    [Fact]
    public async Task GetUnmetAsync_Should_RejectAFileOfAReferencedProject_WhenOnlyTheProjectWithAnotherCaseIsCompiled()
    {
        await TestDirectory.CreateCaseSensitiveAsync(root, TestContext.Current.CancellationToken);
        createRootFiles("src/App/App.csproj", "SRC/app/App.csproj", "tests/App.Tests.csproj");

        var actual = await verifySourcesAsync(
            ["SRC/app/App.csproj", "tests/Tests.cs"],
            "tests/App.Tests.csproj",
            "src/App/Kept.cs", "tests/Tests.cs");

        actual.Should().ContainSingle().Which.Should().Contain("does not cover the changed paths: SRC/app/App.csproj.");
    }

    [Fact]
    public async Task GetUnmetAsync_Should_FollowTheFileSystem_WhenAProjectNamesItsReferenceInAnotherCase()
    {
        createRootFiles("src/App/App.csproj", "tests/App.Tests.csproj");

        // MSBuild names the sources of a referenced project by the path that the reference has in the project file.
        var actual = await verifySourcesAsync(
            ["src/App/App.csproj", "tests/Tests.cs"],
            "tests/App.Tests.csproj",
            "SRC/app/Kept.cs", "tests/Tests.cs");

        actual.Should().HaveCount(File.Exists(Path.Combine(root, "SRC/app/App.csproj")) ? 0 : 1);
    }

    [Fact]
    public async Task GetUnmetAsync_Should_NameAChangedPathOnce_HoweverOftenAndHoweverItWasWritten()
    {
        createRootFiles("src/App/App.csproj", "src/Other/Other.csproj");
        session.RecordChange("src/Other/View.razor");
        session.RecordChange("./src/Other/View.razor");
        session.RecordChange(@"src\Other\View.razor");

        var actual = await verifyAsync("src/App/App.csproj");

        actual.Should().ContainSingle().Which.Should().StartWith(
            "The target 'src/App/App.csproj' does not cover the changed paths: src/Other/View.razor. Build and test a target that contains them");
    }

    [Theory]
    [InlineData("../shared/Linked.cs")]
    [InlineData("//server/share/Linked.cs")]
    public async Task GetUnmetAsync_Should_NotCountASourceOutsideTheWorkspace_ForTheProjectInItsRoot(string compiled)
    {
        createRootFiles("App.csproj", "tests/App.Tests.csproj");

        var actual = await verifySourcesAsync(["App.csproj", "tests/Tests.cs"], "tests/App.Tests.csproj", "tests/Tests.cs", compiled);

        // A package brings sources of its own. Nothing says that the target compiles the project in the root as well.
        actual.Should().ContainSingle().Which.Should().Contain("does not cover the changed paths: App.csproj.");
    }

    [Theory]
    [InlineData("../outside/App.cs")]
    [InlineData("../outside/View.razor")]
    [InlineData("//server/share/View.razor")]
    public async Task GetUnmetAsync_Should_RejectAChangeOutsideTheWorkspace_AlsoForTheProjectInItsRoot(string changed)
    {
        createRootFiles("App.csproj");

        var actual = await verifySourcesAsync([changed], "App.csproj", "Program.cs");

        actual.Should().ContainSingle().Which.Should().Contain("does not cover the changed paths: ").And.Contain(Path.GetFileName(changed));
    }

    [Fact]
    public async Task GetUnmetAsync_Should_TakeAChangedPathThatNoFileCanHave_ForASourceThatIsGone()
    {
        createRootFiles("App.csproj");
        var tooLong = $"{new string('a', 40_000)}.cs";

        // The model names such a path, the call fails, and a call that failed may have changed something.
        var actual = await verifySourcesAsync(["src/\0.cs", tooLong], "App.csproj", "Program.cs");

        actual.Should().BeEmpty();
    }

    [Fact]
    public async Task GetUnmetAsync_Should_NameWorkspace_When_TestsRanOnWholeWorkspace()
    {
        session.RecordBuild(true, "App.csproj");
        session.RecordTests(true, 1);
        session.SetReview(new ReviewReport([], "Reviewed."));
        var actual = await criteria.GetUnmetAsync(session, TestContext.Current.CancellationToken);
        actual.Should().ContainSingle().Which.Should().Contain("the whole workspace");
    }

    [Fact]
    public async Task GetUnmetAsync_Should_ReturnTests_When_TestsFailed()
    {
        session.RecordBuild(true);
        session.RecordTests(false, 1);
        session.SetReview(new ReviewReport([], "Reviewed."));
        var actual = await criteria.GetUnmetAsync(session, TestContext.Current.CancellationToken);
        actual.Should().ContainSingle().Which.Should().Contain("tests");
    }

    [Fact]
    public async Task GetUnmetAsync_Should_ReturnBoth_When_ChangeInvalidatedResults()
    {
        session.RecordBuild(true);
        session.RecordTests(true, 1);
        session.RecordChange();
        session.SetReview(new ReviewReport([], "Reviewed."));
        var actual = await criteria.GetUnmetAsync(session, TestContext.Current.CancellationToken);
        actual.Should().HaveCount(2);
    }

    [Fact]
    public async Task GetUnmetAsync_Should_ReturnEmpty_When_ChangesAreInsideTargetDirectory()
    {
        session.RecordChange("src/App/Program.razor");
        session.RecordChange("src/App");
        session.RecordBuild(true, "src/App/App.csproj");
        session.RecordTests(true, 1, "src/App/App.csproj");
        session.SetReview(new ReviewReport([], "Reviewed."));
        var actual = await criteria.GetUnmetAsync(session, TestContext.Current.CancellationToken);
        actual.Should().BeEmpty();
    }

    [Fact]
    public async Task GetUnmetAsync_Should_ReturnEmpty_When_TargetIsInWorkspaceRoot()
    {
        stubSolution("App.slnx", "src/App/App.csproj");
        session.RecordChange("src/App/Program.razor");
        session.RecordChange("README.md");
        session.RecordBuild(true, "App.slnx");
        session.RecordTests(true, 1, "App.slnx");
        session.SetReview(new ReviewReport([], "Reviewed."));
        var actual = await criteria.GetUnmetAsync(session, TestContext.Current.CancellationToken);
        actual.Should().BeEmpty();
    }

    [Fact]
    public async Task GetUnmetAsync_Should_ReturnUnmet_When_ChangeLocationIsUnknownAndTargetIsSolution()
    {
        stubSolution("App.slnx", "src/App/App.csproj");
        session.RecordChange();
        session.RecordBuild(true, "App.slnx");
        session.RecordTests(true, 1, "App.slnx");
        session.SetReview(new ReviewReport([], "Reviewed."));
        var actual = await criteria.GetUnmetAsync(session, TestContext.Current.CancellationToken);
        actual.Should().ContainSingle().Which.Should().Contain("(unknown location)");
    }

    [Fact]
    public async Task GetUnmetAsync_Should_ReturnUnmet_When_ChangeIsOutsideTargetDirectory()
    {
        session.RecordChange("src/Other/Program.razor");
        session.RecordChange("src/Other/Program.razor");
        session.RecordBuild(true, "src/App/App.csproj");
        session.RecordTests(true, 1, "src/App/App.csproj");
        session.SetReview(new ReviewReport([], "Reviewed."));
        var actual = await criteria.GetUnmetAsync(session, TestContext.Current.CancellationToken);
        actual.Should().ContainSingle().Which.Should().Contain("src/Other/Program.razor").And.NotContain("(unknown");
    }

    [Fact]
    public async Task GetUnmetAsync_Should_ReturnUnmet_When_ChangeLocationIsUnknownAndTargetIsProject()
    {
        session.RecordChange();
        session.RecordBuild(true, "src/App/App.csproj");
        session.RecordTests(true, 1, "src/App/App.csproj");
        session.SetReview(new ReviewReport([], "Reviewed."));
        var actual = await criteria.GetUnmetAsync(session, TestContext.Current.CancellationToken);
        actual.Should().ContainSingle().Which.Should().Contain("(unknown location)");
    }

    [Fact]
    public async Task GetUnmetAsync_Should_Throw_When_SessionIsNull()
    {
        var act = () => criteria.GetUnmetAsync(null!, TestContext.Current.CancellationToken);
        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GetUnmetAsync_Should_UseEvaluatedCompileItems_When_EvaluatorIsConfigured(bool includesFile)
    {
        createRootFiles("src/App/App.csproj", "src/Shared.cs");
        var evaluator = Substitute.For<ICompiledSourceEvaluator>();
        IReadOnlySet<string> files = includesFile ? new HashSet<string> { "src/Shared.cs" } : new HashSet<string>();
        evaluator.EvaluateAsync(root, "src/App/App.csproj", Arg.Any<CancellationToken>()).Returns(files);
        session.RecordChange("src/Shared.cs");
        session.RecordBuild(true, "src/App/App.csproj");
        session.RecordTests(true, 1, "src/App/App.csproj");
        session.SetReview(new ReviewReport([], "Reviewed."));
        var actual = await new VerifiedChangesCompletionCriteria(root, solutionParser, projectParser, evaluator).
            GetUnmetAsync(session, TestContext.Current.CancellationToken);
        actual.Should().HaveCount(includesFile ? 0 : 1);
    }

    [Theory]
    [InlineData("src/App/Removed.cs", "src/App/App.csproj", "", true)]
    [InlineData(@"src\App\Removed.cs", "src/App/App.csproj", "", true)]
    [InlineData("src/App/Removed.cs", "tests/App.Tests/App.Tests.csproj", "tests/App.Tests/Tests.cs;src/App/Kept.cs", true)]
    [InlineData("src/App/Deep/Removed.cs", "tests/App.Tests/App.Tests.csproj", "src/App/Kept.cs", true)]
    [InlineData("src/App/Removed.cs", "tests/App.Tests/App.Tests.csproj", "tests/App.Tests/Tests.cs;src/Application/Kept.cs", false)]
    [InlineData("src/App/Removed.cs", "tests/App.Tests/App.Tests.csproj", "src/App/Nested/Kept.cs", false)]
    [InlineData("src/App/Removed.cs", "tests/App.Tests/App.Tests.csproj", "", false)]
    [InlineData("Removed.cs", "tests/App.Tests/App.Tests.csproj", "tests/App.Tests/Tests.cs;Kept.cs", true)]
    [InlineData("Removed.cs", "tests/App.Tests/App.Tests.csproj", "tests/App.Tests/Tests.cs", false)]
    [InlineData("Removed.cs", "tests/App.Tests/App.Tests.csproj", "", false)]
    public async Task GetUnmetAsync_Should_AcceptADeletedSource_When_TheTargetStillCompilesTheProjectThatOwnedIt(
        string deleted,
        string target,
        string compiled,
        bool expected)
    {
        // A deleted or moved file is in no compile item any more, so its project tells whether the target verifies the code without it.
        createRootFiles("Root.csproj", "src/App/App.csproj", "src/App/Nested/Nested.csproj", "tests/App.Tests/App.Tests.csproj");
        var evaluator = Substitute.For<ICompiledSourceEvaluator>();
        IReadOnlySet<string> files = compiled.Split(';', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.OrdinalIgnoreCase);
        evaluator.EvaluateAsync(root, target, Arg.Any<CancellationToken>()).Returns(files);
        session.RecordChange(deleted);
        session.RecordBuild(true, target);
        session.RecordTests(true, 1, target);
        session.SetReview(new ReviewReport([], "Reviewed."));

        var actual = await new VerifiedChangesCompletionCriteria(root, solutionParser, projectParser, evaluator).
            GetUnmetAsync(session, TestContext.Current.CancellationToken);

        actual.Should().HaveCount(expected ? 0 : 1);
    }

    [Theory]
    [InlineData("Directory.Packages.props", "tests/App.Tests/App.Tests.csproj", true)]
    [InlineData("Directory.Build.props", "tests/App.Tests/App.Tests.csproj", true)]
    [InlineData("directory.build.targets", "tests/App.Tests/App.Tests.csproj", true)]
    [InlineData("tests/Directory.Build.props", "tests/App.Tests/App.Tests.csproj", true)]
    [InlineData("tests/App.Tests/Directory.Build.props", "tests/App.Tests/App.Tests.csproj", true)]
    [InlineData("src/Directory.Build.props", "tests/App.Tests/App.Tests.csproj", false)]
    [InlineData("Common.props", "tests/App.Tests/App.Tests.csproj", false)]
    public async Task GetUnmetAsync_Should_AcceptAFileThatProjectsInherit_When_AProjectOfTheTargetLiesInOrBelowItsFolder(
        string changed,
        string target,
        bool expected)
    {
        // MSBuild imports the Directory files into every project below them, so a version that is defined centrally is built with the target.
        createRootFiles("src/App/App.csproj", "tests/App.Tests/App.Tests.csproj");
        session.RecordChange(changed);

        var actual = await verifyAsync(target);

        actual.Should().HaveCount(expected ? 0 : 1);
    }

    [Theory]
    [InlineData("src/App/App.csproj", "src/App/Kept.cs;tests/App.Tests/Tests.cs", true)]
    [InlineData("src/App/Resources.resx", "src/App/Kept.cs;tests/App.Tests/Tests.cs", true)]
    [InlineData("src/Other/Other.csproj", "src/App/Kept.cs;tests/App.Tests/Tests.cs", false)]
    [InlineData("src/App/App.csproj", "tests/App.Tests/Tests.cs", false)]
    public async Task GetUnmetAsync_Should_AcceptAFileOfAReferencedProject_When_TheTargetCompilesThatProject(string changed, string compiled, bool expected)
    {
        // A package version that is changed in the project file of a library is verified by the test project that builds the library.
        createRootFiles("src/App/App.csproj", "src/Other/Other.csproj", "tests/App.Tests/App.Tests.csproj", "tests/App.Tests/Tests.cs");
        var evaluator = Substitute.For<ICompiledSourceEvaluator>();
        IReadOnlySet<string> files = compiled.Split(';').ToHashSet(StringComparer.OrdinalIgnoreCase);
        evaluator.EvaluateAsync(root, "tests/App.Tests/App.Tests.csproj", Arg.Any<CancellationToken>()).Returns(files);
        session.RecordChange(changed);
        session.RecordChange("tests/App.Tests/Tests.cs");
        session.RecordBuild(true, "tests/App.Tests/App.Tests.csproj");
        session.RecordTests(true, 1, "tests/App.Tests/App.Tests.csproj");
        session.SetReview(new ReviewReport([], "Reviewed."));

        var actual = await new VerifiedChangesCompletionCriteria(root, solutionParser, projectParser, evaluator).
            GetUnmetAsync(session, TestContext.Current.CancellationToken);

        actual.Should().HaveCount(expected ? 0 : 1);
    }

    [Fact]
    public async Task GetUnmetAsync_Should_NotAcceptAFileOfAReferencedProject_When_NoSourceWasEvaluated()
    {
        createRootFiles("src/App/App.csproj", "tests/App.Tests/App.Tests.csproj");
        session.RecordChange("src/App/App.csproj");

        var actual = await verifyAsync("tests/App.Tests/App.Tests.csproj");

        // Without a changed source nothing is evaluated, so only the projects of the target itself are known to be built.
        actual.Should().ContainSingle().Which.Should().Contain("does not cover the changed paths: src/App/App.csproj");
    }

    [Theory]
    [InlineData("src/App/Removed.cs", true)]
    [InlineData("other/Removed.cs", false)]
    public async Task GetUnmetAsync_Should_JudgeADeletedSourceByItsFolder_When_NoProjectOwnsIt(string deleted, bool expected)
    {
        createRootFiles("README.md");
        var evaluator = Substitute.For<ICompiledSourceEvaluator>();
        evaluator.EvaluateAsync(root, "src/App/App.csproj", Arg.Any<CancellationToken>()).Returns(new HashSet<string>());
        session.RecordChange(deleted);
        session.RecordBuild(true, "src/App/App.csproj");
        session.RecordTests(true, 1, "src/App/App.csproj");
        session.SetReview(new ReviewReport([], "Reviewed."));

        var actual = await new VerifiedChangesCompletionCriteria(root, solutionParser, projectParser, evaluator).
            GetUnmetAsync(session, TestContext.Current.CancellationToken);

        actual.Should().HaveCount(expected ? 0 : 1);
    }

    [Theory]
    [InlineData("App.csproj")]
    [InlineData("App.slnx")]
    public async Task GetUnmetAsync_Should_RejectSourceChange_When_NoEvaluatorIsConfigured(string target)
    {
        session.RecordChange("Program.cs");
        session.RecordBuild(true, target);
        session.RecordTests(true, 1, target);
        session.SetReview(new ReviewReport([], "Reviewed."));
        var actual = await criteria.GetUnmetAsync(session, TestContext.Current.CancellationToken);
        actual.Should().ContainSingle().Which.Should().Contain("no evaluator is configured");
    }

    [Fact]
    public async Task GetUnmetAsync_Should_ReturnUnmet_When_CompileEvaluationFails()
    {
        createRootFiles("App.csproj", "Program.cs");
        var evaluator = Substitute.For<ICompiledSourceEvaluator>();
        evaluator.EvaluateAsync(root, "App.csproj", Arg.Any<CancellationToken>()).Returns(Task.FromResult<IReadOnlySet<string>?>(null));
        session.RecordChange("Program.cs");
        session.RecordBuild(true, "App.csproj");
        session.RecordTests(true, 1, "App.csproj");
        session.SetReview(new ReviewReport([], "Reviewed."));
        var actual = await new VerifiedChangesCompletionCriteria(root, solutionParser, projectParser, evaluator).
            GetUnmetAsync(session, TestContext.Current.CancellationToken);
        actual.Should().ContainSingle().Which.Should().Contain("could not be evaluated");
    }

    [Fact]
    public async Task GetUnmetAsync_Should_ReturnUnmet_When_EvaluatingSolutionSource()
    {
        createRootFiles("App.slnx", "Program.cs");
        var evaluator = Substitute.For<ICompiledSourceEvaluator>();
        session.RecordChange("Program.cs");
        session.RecordBuild(true, "App.slnx");
        session.RecordTests(true, 1, "App.slnx");
        session.SetReview(new ReviewReport([], "Reviewed."));
        var actual = await new VerifiedChangesCompletionCriteria(root, solutionParser, projectParser, evaluator).
            GetUnmetAsync(session, TestContext.Current.CancellationToken);
        actual.Should().ContainSingle().Which.Should().Contain("explicit project");
    }

    [Theory]
    [InlineData("Program.cs")]
    [InlineData("obj/App.assets.cache")]
    public async Task GetUnmetAsync_Should_InvalidateVerification_And_RecordNoChange_When_EvaluationChangesWorkspace(string written)
    {
        createRootFiles("App.csproj", "Program.cs", "obj/App.assets.cache");
        var evaluator = Substitute.For<ICompiledSourceEvaluator>();
        evaluator.EvaluateAsync(root, "App.csproj", Arg.Any<CancellationToken>()).Returns(_ =>
        {
            File.WriteAllText(Path.Combine(root, written), "changed");
            return Task.FromResult<IReadOnlySet<string>?>(new HashSet<string> { "Program.cs" });
        });
        var run = new TestRunRecord(ChangesBefore: 1, "App.csproj", string.Empty, Succeeded: true, TestCount: 1, []);
        session.RecordChange("Program.cs");
        session.RecordBuild(true, "App.csproj");
        session.RecordTests(true, 1, "App.csproj");
        session.RecordTestRun(run, []);
        session.SetReview(new ReviewReport([], "Reviewed."));
        var actual = await new VerifiedChangesCompletionCriteria(root, solutionParser, projectParser, evaluator).
            GetUnmetAsync(session, TestContext.Current.CancellationToken);
        actual.Should().ContainSingle().Which.Should().Contain("changed the workspace");
        session.Build.Should().Be(VerificationState.NotRun);
        session.Review.Should().BeNull();

        // The task changed one file. What happened to the workspace around the evaluation is no change of the task, and no fix either.
        session.ChangedPaths.Should().Equal("Program.cs");
        session.HasChangedSince(run).Should().BeFalse();
    }

    [Fact]
    public async Task GetUnmetAsync_Should_InvalidateVerification_When_WorkspaceCannotBeInspectedBeforeEvaluation()
    {
        var evaluator = Substitute.For<ICompiledSourceEvaluator>();
        session.RecordChange("Program.cs");
        session.RecordBuild(true, "App.csproj");
        session.RecordTests(true, 1, "App.csproj");
        session.SetReview(new ReviewReport([], "Reviewed."));
        var actual = await new VerifiedChangesCompletionCriteria(root, solutionParser, projectParser, evaluator).
            GetUnmetAsync(session, TestContext.Current.CancellationToken);
        actual.Should().ContainSingle().Which.Should().Contain("could not be inspected");

        // Nothing was evaluated, and a change at an unknown place would keep the task from ever completing.
        session.ChangedPaths.Should().Equal("Program.cs");
        session.Build.Should().Be(VerificationState.NotRun);
        await evaluator.DidNotReceiveWithAnyArgs().EvaluateAsync(default!, default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task GetUnmetAsync_Should_InvalidateVerification_When_WorkspaceCannotBeInspectedAfterEvaluation()
    {
        createRootFiles("App.csproj", "Program.cs");
        var evaluator = Substitute.For<ICompiledSourceEvaluator>();
        evaluator.EvaluateAsync(root, "App.csproj", Arg.Any<CancellationToken>()).Returns(_ =>
        {
            Directory.Delete(root, recursive: true);
            return Task.FromResult<IReadOnlySet<string>?>(new HashSet<string> { "Program.cs" });
        });
        session.RecordChange("Program.cs");
        session.RecordBuild(true, "App.csproj");
        session.RecordTests(true, 1, "App.csproj");
        session.SetReview(new ReviewReport([], "Reviewed."));
        var actual = await new VerifiedChangesCompletionCriteria(root, solutionParser, projectParser, evaluator).
            GetUnmetAsync(session, TestContext.Current.CancellationToken);
        actual.Should().ContainSingle().Which.Should().Contain("changed the workspace");
        session.ChangedPaths.Should().Equal("Program.cs");
        session.Build.Should().Be(VerificationState.NotRun);
    }

    [Fact]
    public async Task GetUnmetAsync_Should_ReturnUnmet_When_ChangeIsOutsideSolutionProjects()
    {
        stubSolution("App.slnx", "src/App/App.csproj");
        session.RecordChange("src/Other/Program.razor");
        session.RecordBuild(true, "App.slnx");
        session.RecordTests(true, 1, "App.slnx");
        session.SetReview(new ReviewReport([], "Reviewed."));
        var actual = await criteria.GetUnmetAsync(session, TestContext.Current.CancellationToken);
        actual.Should().ContainSingle().Which.Should().Contain("src/Other/Program.razor");
    }

    [Fact]
    public async Task GetUnmetAsync_Should_ReturnUnmet_When_DefaultTargetIsAmbiguous()
    {
        session.RecordChange("src/App/Program.cs");
        session.RecordBuild(true);
        session.RecordTests(true, 1);
        session.SetReview(new ReviewReport([], "Reviewed."));
        var actual = await criteria.GetUnmetAsync(session, TestContext.Current.CancellationToken);
        actual.Should().ContainSingle().Which.Should().Contain("ambiguous");
    }

    [Fact]
    public async Task GetUnmetAsync_Should_ReturnUnmet_When_WorkspaceRootHasTwoProjects()
    {
        createRootFiles("A.csproj", "B.csproj");
        session.RecordChange("Program.cs");
        session.RecordBuild(true);
        session.RecordTests(true, 1);
        session.SetReview(new ReviewReport([], "Reviewed."));
        var actual = await new VerifiedChangesCompletionCriteria(root, solutionParser, projectParser).
            GetUnmetAsync(session, TestContext.Current.CancellationToken);
        actual.Should().ContainSingle().Which.Should().Contain("ambiguous");
    }

    [Fact]
    public async Task GetUnmetAsync_Should_ReturnEmpty_When_WorkspaceRootHasSingleProject()
    {
        createRootFiles("App.csproj", "notes.txt");
        session.RecordChange("src/Program.razor");
        session.RecordBuild(true);
        session.RecordTests(true, 1);
        session.SetReview(new ReviewReport([], "Reviewed."));
        var actual = await new VerifiedChangesCompletionCriteria(root, solutionParser, projectParser).
            GetUnmetAsync(session, TestContext.Current.CancellationToken);
        actual.Should().BeEmpty();
    }

    [Fact]
    public async Task GetUnmetAsync_Should_ReturnUnmet_When_ChangeBelongsToNestedProject()
    {
        createRootFiles("src/App/App.csproj", "src/App/Tests/Tests.csproj");
        stubCompileRemoves("src/App/Tests/Tests.csproj");
        session.RecordChange("src/App/Tests/CalculatorTests.razor");
        var actual = await verifyAsync("src/App/App.csproj");
        actual.Should().ContainSingle().Which.Should().Contain("src/App/Tests/CalculatorTests.razor");
    }

    [Fact]
    public async Task GetUnmetAsync_Should_ReturnEmpty_When_NearestProjectIsTheTarget()
    {
        createRootFiles("src/App/App.csproj", "src/App/Deep/Folder/Program.razor");
        session.RecordChange("src/App/Deep/Folder/Program.razor");
        var actual = await verifyAsync("src/App/App.csproj");
        actual.Should().BeEmpty();
    }


    [Fact]
    public async Task GetUnmetAsync_Should_ReturnEmpty_When_FileIsNotCode()
    {
        createRootFiles("src/App/App.csproj", "src/Tests/Tests.csproj");
        session.RecordChange("src/Tests/notes.md");
        var actual = await verifyAsync("src/App/App.csproj");
        actual.Should().BeEmpty();
    }

    [Fact]
    public async Task GetUnmetAsync_Should_ReturnEmpty_When_OtherProjectInSameFolderBuildsTheFile()
    {
        createRootFiles("src/A.csproj", "src/B.csproj");
        session.RecordChange("src/Program.razor");
        var actual = await verifyAsync("src/B.csproj");
        actual.Should().BeEmpty();
    }

    [Fact]
    public async Task GetUnmetAsync_Should_ReturnUnmet_When_NonCompiledFileBelongsToOtherProject()
    {
        createRootFiles("src/Tests/Tests.csproj");
        stubCompileRemoves("src/Tests/Tests.csproj", "**");
        session.RecordChange("src/Tests/View.razor");
        var actual = await verifyAsync("src/App/App.csproj");
        actual.Should().ContainSingle();
    }

    [Fact]
    public async Task GetUnmetAsync_Should_ReturnUnmet_When_ReviewNotPerformed()
    {
        session.RecordBuild(true);
        session.RecordTests(true, 1);
        var actual = await criteria.GetUnmetAsync(session, TestContext.Current.CancellationToken);
        actual.Should().ContainSingle().Which.Should().Contain("reviewed");
    }

    [Fact]
    public async Task GetUnmetAsync_Should_ReturnEmpty_When_ReviewPassedWithNoErrors()
    {
        var report = new ReviewReport([], "No issues found.");
        session.RecordBuild(true);
        session.RecordTests(true, 1);
        session.SetReview(report);
        var actual = await criteria.GetUnmetAsync(session, TestContext.Current.CancellationToken);
        actual.Should().BeEmpty();
    }

    [Fact]
    public async Task GetUnmetAsync_Should_ReturnEmpty_When_ReviewHasOnlyWarnings()
    {
        var report = new ReviewReport(
            [new ReviewIssue(ReviewSeverity.Warning, ReviewCategory.CodeQuality, "Warning")],
            "Found 1 warning(s).");
        session.RecordBuild(true);
        session.RecordTests(true, 1);
        session.SetReview(report);
        var actual = await criteria.GetUnmetAsync(session, TestContext.Current.CancellationToken);
        actual.Should().BeEmpty();
    }

    [Fact]
    public async Task GetUnmetAsync_Should_ReturnUnmet_When_ReviewHasErrors()
    {
        var report = new ReviewReport(
            [
                new ReviewIssue(ReviewSeverity.Error, ReviewCategory.TestCoverage, "Error 1"),
                new ReviewIssue(ReviewSeverity.Error, ReviewCategory.CodeQuality, "Error 2")
            ],
            "Found 2 error(s).");
        session.RecordBuild(true);
        session.RecordTests(true, 1);
        session.SetReview(report);
        var actual = await criteria.GetUnmetAsync(session, TestContext.Current.CancellationToken);
        actual.Should().ContainSingle().Which.Should().Contain("2 error(s)");
    }
    public void Dispose()
    {
        if (Directory.Exists(root))
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private void createRootFiles(params string[] names)
    {
        Directory.CreateDirectory(root);
        foreach (var name in names)
        {
            var path = Path.Combine(root, name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, string.Empty);
        }
    }

    private Task<IReadOnlyList<string>> verifyAsync(string target) => verifyAsync(target, target);

    private async Task<IReadOnlyList<string>> verifyAsync(string built, string tested)
    {
        session.RecordBuild(true, built);
        session.RecordTests(true, 1, tested);
        session.SetReview(new ReviewReport([], "Reviewed."));
        return await new VerifiedChangesCompletionCriteria(root, solutionParser, projectParser).
            GetUnmetAsync(session, TestContext.Current.CancellationToken);
    }

    private async Task<IReadOnlyList<string>> verifySourcesAsync(string[] changed, string target, params string[] compiled)
    {
        // Whoever evaluates the project chooses how its set compares two names, so the criteria may not rely on it.
        IReadOnlySet<string> files = compiled.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var evaluator = Substitute.For<ICompiledSourceEvaluator>();
        evaluator.EvaluateAsync(root, target, Arg.Any<CancellationToken>()).Returns(files);

        foreach (var path in changed)
        {
            session.RecordChange(path);
        }

        session.RecordBuild(true, target);
        session.RecordTests(true, 1, target);
        session.SetReview(new ReviewReport([], "Reviewed."));
        return await new VerifiedChangesCompletionCriteria(root, solutionParser, projectParser, evaluator).
            GetUnmetAsync(session, TestContext.Current.CancellationToken);
    }

    private void stubCompileRemoves(string project, params string[] patterns) =>
        projectParser.
            ParseAsync(root, project, Arg.Any<CancellationToken>()).
            Returns(new ProjectInfo(project, "P", [], "Library", false, [], [], patterns));

    private void stubSolution(string path, params string[] projects) =>
        solutionParser.
            ParseAsync("/repo", path, Arg.Any<CancellationToken>()).
            Returns(new SolutionInfo(path, projects));
}
