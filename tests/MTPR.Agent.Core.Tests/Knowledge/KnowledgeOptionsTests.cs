using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Tests.TestDoubles;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Knowledge;

public sealed class KnowledgeOptionsTests : UnitTest
{
    [Fact]
    public void Constructor_Should_UseDefaults()
    {
        var actual = new KnowledgeOptions();

        actual.KnowledgeDirectories.Should().BeEmpty();
        actual.MemoryFile.Should().BeNull();
        actual.RetrieveKnowledgeForTask.Should().BeFalse();
        actual.MaxIndexedFiles.Should().Be(KnowledgeOptions.DefaultMaxIndexedFiles);
        actual.MaxFileBytes.Should().Be(KnowledgeOptions.DefaultMaxFileBytes);
        actual.MaxContextCharactersPerSource.Should().Be(KnowledgeOptions.DefaultMaxContextCharactersPerSource);
        actual.MaxContextCharacters.Should().Be(KnowledgeOptions.DefaultMaxContextCharacters);
        actual.MaxMemoryEntries.Should().Be(KnowledgeOptions.DefaultMaxMemoryEntries);
        actual.MaxRetrievedSections.Should().Be(KnowledgeOptions.DefaultMaxRetrievedSections);
        actual.TimeProvider.Should().BeSameAs(TimeProvider.System);
    }

    [Fact]
    public void Constructor_Should_KeepGivenValues_AndMakePathsAbsolute()
    {
        var time = new FixedTimeProvider(KnowledgeTestData.Today);
        var memoryFile = Path.Combine("state", "memory.json");

        var actual = new KnowledgeOptions(
            ["handbook", "wiki"],
            memoryFile,
            retrieveKnowledgeForTask: true,
            maxIndexedFiles: 1,
            maxFileBytes: 2,
            maxContextCharactersPerSource: 3,
            maxContextCharacters: 4,
            maxMemoryEntries: 5,
            maxRetrievedSections: 6,
            timeProvider: time);

        actual.KnowledgeDirectories.Should().Equal(Path.GetFullPath("handbook"), Path.GetFullPath("wiki"));
        actual.MemoryFile.Should().Be(Path.GetFullPath(memoryFile));
        actual.RetrieveKnowledgeForTask.Should().BeTrue();
        actual.MaxIndexedFiles.Should().Be(1);
        actual.MaxFileBytes.Should().Be(2);
        actual.MaxContextCharactersPerSource.Should().Be(3);
        actual.MaxContextCharacters.Should().Be(4);
        actual.MaxMemoryEntries.Should().Be(5);
        actual.MaxRetrievedSections.Should().Be(6);
        actual.TimeProvider.Should().BeSameAs(time);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Constructor_Should_Throw_When_KnowledgeDirectoryIsBlank(string directory)
    {
        var act = () => new KnowledgeOptions([directory]);

        act.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Constructor_Should_Throw_When_MemoryFileIsBlank(string memoryFile)
    {
        var act = () => new KnowledgeOptions(memoryFile: memoryFile);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Constructor_Should_Throw_When_LimitIsNotPositive()
    {
        var limits = new Dictionary<string, Func<KnowledgeOptions>>
        {
            ["maxIndexedFiles"] = () => new KnowledgeOptions(maxIndexedFiles: 0),
            ["maxFileBytes"] = () => new KnowledgeOptions(maxFileBytes: 0),
            ["maxContextCharactersPerSource"] = () => new KnowledgeOptions(maxContextCharactersPerSource: 0),
            ["maxContextCharacters"] = () => new KnowledgeOptions(maxContextCharacters: 0),
            ["maxMemoryEntries"] = () => new KnowledgeOptions(maxMemoryEntries: 0),
            ["maxRetrievedSections"] = () => new KnowledgeOptions(maxRetrievedSections: 0)
        };

        foreach (var (parameter, create) in limits)
        {
            create.Should().Throw<ArgumentOutOfRangeException>().WithParameterName(parameter);
        }
    }

    [Fact]
    public void Constructor_Should_AcceptTheSmallestLimits()
    {
        var actual = new KnowledgeOptions(
            maxIndexedFiles: 1,
            maxFileBytes: 1,
            maxContextCharactersPerSource: 1,
            maxContextCharacters: 1,
            maxMemoryEntries: 1,
            maxRetrievedSections: 1);

        actual.MaxIndexedFiles.Should().Be(1);
        actual.MaxFileBytes.Should().Be(1);
        actual.MaxContextCharactersPerSource.Should().Be(1);
        actual.MaxContextCharacters.Should().Be(1);
        actual.MaxMemoryEntries.Should().Be(1);
        actual.MaxRetrievedSections.Should().Be(1);
    }
}
