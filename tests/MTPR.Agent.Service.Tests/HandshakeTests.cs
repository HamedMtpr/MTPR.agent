using System.Text.Json;
using MTPR.Agent.Client;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Service.Tests;

public sealed class HandshakeTests : UnitTest, IDisposable
{
    private static readonly TimeSpan longestWait = TimeSpan.FromMinutes(2);

    private static readonly ServiceHandshake handshake = new(ServiceProtocol.Version, new("http://127.0.0.1:5000/"), "the-secret");

    private readonly string root = Path.Combine(Path.GetTempPath(), "mtpr-handshake-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(root))
        {
            TestDirectory.Delete(root);
        }
    }

    [Fact]
    public void Handshake_Should_BeOneLineOfJson_ThatCanBeReadAgain()
    {
        var json = handshake.ToJson();

        json.Should().Be("""{"protocol":1,"address":"http://127.0.0.1:5000/","secret":"the-secret"}""");
        ServiceHandshake.Parse(json).Should().Be(handshake);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{"protocol":1,"secret":"the-secret"}""")]
    [InlineData("""{"protocol":1,"address":null,"secret":"the-secret"}""")]
    public void Parse_Should_RefuseTextThatIsNoHandshake(string json)
    {
        var act = () => ServiceHandshake.Parse(json);

        act.Should().Throw<FormatException>().WithMessage("The text is no handshake of the agent service.").WithInnerException<JsonException>();
    }

    [Theory]
    [InlineData("""{"protocol":2,"address":"http://127.0.0.1:5000/","secret":"the-secret"}""")]
    [InlineData("""{"protocol":1,"address":"http://127.0.0.1:5000/","secret":""}""")]
    [InlineData("null")]
    public void Parse_Should_RefuseAHandshakeOfAnotherVersion_OrWithoutASecret(string json)
    {
        var act = () => ServiceHandshake.Parse(json);

        act.Should().Throw<FormatException>().WithMessage("The text is no handshake of the version 1 of the protocol of the agent service.");
    }

    [Fact]
    public void EndpointFile_Should_KeepTheHandshake_UntilItsServiceRemovesIt()
    {
        var file = Path.Combine(root, "service", "endpoint.json");

        EndpointFile.Read(file).Should().BeNull();

        EndpointFile.Write(file, handshake);

        EndpointFile.Read(file).Should().Be(handshake);

        // Another service removes nothing, and neither does the service when the file holds what no service wrote.
        EndpointFile.Delete(file, handshake with { Secret = "another-secret" });
        File.Exists(file).Should().BeTrue();

        EndpointFile.Delete(file, handshake);
        File.Exists(file).Should().BeFalse();

        File.WriteAllText(file, "not json");
        EndpointFile.Delete(file, handshake);
        File.Exists(file).Should().BeTrue();

        var read = () => EndpointFile.Read(file);

        read.Should().Throw<FormatException>();

        // There is no handshake where there is no file, whether its directory is there or not.
        EndpointFile.Read(Path.Combine(root, "service", "other.json")).Should().BeNull();
        EndpointFile.Read(Path.Combine(root, "nowhere", "endpoint.json")).Should().BeNull();
    }

    [Fact]
    public void Read_Should_NotDisturbAServiceThatWritesTheFileAtTheSameMoment()
    {
        var file = Path.Combine(root, "endpoint.json");

        EndpointFile.Write(file, handshake);

        using FileStream writing = new(file, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);

        EndpointFile.Read(file).Should().Be(handshake);
    }

    [Fact]
    public void Delete_Should_LeaveAFileThatItCannotReadOrRemove()
    {
        var file = Path.Combine(root, "endpoint.json");

        EndpointFile.Write(file, handshake);

        using (FileStream held = new(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            // A service that stops goes on stopping, whatever another program does with the file.
            EndpointFile.Delete(file, handshake);
        }

        EndpointFile.Read(file).Should().Be(handshake);

        // A directory is no file of a service either.
        EndpointFile.Delete(root, handshake);
        Directory.Exists(root).Should().BeTrue();
    }

    [Fact]
    public async Task TakeTurn_Should_LetOneClientAtATimeLookForAService()
    {
        var token = TestContext.Current.CancellationToken;
        var file = Path.Combine(root, "service", "endpoint.json");
        var first = await EndpointFile.TakeTurnAsync(file, longestWait, token);
        var second = () => EndpointFile.TakeTurnAsync(file, TimeSpan.Zero, token);

        await second.Should().ThrowAsync<TimeoutException>();

        // The turn is a file of its own, so the service that the client starts can write the endpoint file meanwhile.
        EndpointFile.Write(file, handshake);
        EndpointFile.Read(file).Should().Be(handshake);
        File.Exists(file + ".lock").Should().BeTrue();

        first.Dispose();

        using var next = await EndpointFile.TakeTurnAsync(file, longestWait, token);
    }

    [Fact]
    public void EndpointFile_Should_LieInTheApplicationDataOfTheUser()
    {
        EndpointFile.DefaultPath.Should().EndWith(Path.Combine("MTPR.Agent", "Service", "endpoint.json"));
        Path.IsPathFullyQualified(EndpointFile.DefaultPath).Should().BeTrue();
    }

    [Fact]
    public async Task EndpointFile_Should_CheckItsArguments()
    {
        var writeWithoutPath = () => EndpointFile.Write(" ", handshake);
        var writeWithoutHandshake = () => EndpointFile.Write(Path.Combine(root, "endpoint.json"), null!);
        var readWithoutPath = () => EndpointFile.Read("");
        var deleteWithoutPath = () => EndpointFile.Delete(" ", handshake);
        var deleteWithoutHandshake = () => EndpointFile.Delete(Path.Combine(root, "endpoint.json"), null!);
        var turnWithoutPath = () => EndpointFile.TakeTurnAsync(" ", TimeSpan.Zero, TestContext.Current.CancellationToken);

        writeWithoutPath.Should().Throw<ArgumentException>();
        writeWithoutHandshake.Should().Throw<ArgumentNullException>();
        readWithoutPath.Should().Throw<ArgumentException>();
        deleteWithoutPath.Should().Throw<ArgumentException>();
        deleteWithoutHandshake.Should().Throw<ArgumentNullException>();
        await turnWithoutPath.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public void NameOf_Should_GiveTheNameOfAValueInCamelCase()
    {
        ServiceProtocol.NameOf(DayOfWeek.Monday).Should().Be("monday");
        ServiceProtocol.NameOf(StringComparison.OrdinalIgnoreCase).Should().Be("ordinalIgnoreCase");
    }

    [Fact]
    public void Task_Should_BeCreatedForEveryKind()
    {
        TaskRequest.Coding("Greet Ada.").Should().Be(new TaskRequest("coding", "Greet Ada."));
        TaskRequest.Engineering("Fix the bug.", "bugFix", "Sample.csproj", "fix").Should().Be(new TaskRequest("engineering", "Fix the bug.", "bugFix", "Sample.csproj", "fix"));
        TaskRequest.Continuation("fix").Should().Be(new TaskRequest("continuation", "", null, null, "fix"));
    }
}
