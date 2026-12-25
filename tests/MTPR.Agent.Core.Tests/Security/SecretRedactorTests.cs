using MTPR.Agent.Core.Security;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Security;

public sealed class SecretRedactorTests : UnitTest
{
    [Fact]
    public void Redact_Should_ReplaceEverySecret()
    {
        var redactor = new SecretRedactor(["sk-live-1234567890", "p@ssw0rd-of-the-db"]);

        var actual = redactor.Redact("key=sk-live-1234567890; again sk-live-1234567890; db=p@ssw0rd-of-the-db.");

        actual.Should().Be("key=[secret removed]; again [secret removed]; db=[secret removed].");
        redactor.Count.Should().Be(2);
    }

    [Fact]
    public void Redact_Should_ReplaceASecretThatContainsAnotherOne_AsAWhole()
    {
        var redactor = new SecretRedactor(["token-abcdefgh", "prefix-token-abcdefgh-suffix"]);

        redactor.Redact("value: prefix-token-abcdefgh-suffix").Should().Be("value: [secret removed]");
    }

    [Fact]
    public void Redact_Should_CompareWithCase()
    {
        new SecretRedactor(["SecretValue123"]).Redact("secretvalue123 SecretValue123").Should().Be("secretvalue123 [secret removed]");
    }

    [Fact]
    public void Constructor_Should_IgnoreValuesThatAreTooShortToBeSecrets()
    {
        var redactor = new SecretRedactor(["1234567", "  12345678  ", null!, "12345678", " "]);

        redactor.Count.Should().Be(1);
        redactor.Redact("1234567 and 12345678").Should().Be("1234567 and [secret removed]");
    }

    [Fact]
    public void RedactLines_Should_ReplaceEveryLineOfASecret_WhereAMarkStandsBetweenThem()
    {
        var redactor = new SecretRedactor(["-----BEGIN KEY-----\r\nMIIEvQIBADANBg\r\nshort\r\n-----END KEY-----", "sk-live-1234567890"]);
        const string difference = "@@ -0,0 +1,5 @@\n+-----BEGIN KEY-----\n+MIIEvQIBADANBg\n+short\n+-----END KEY-----\n+key: sk-live-1234567890";

        // The secret as a whole does not occur in the difference. A line that is too short to be a secret stays, as a short secret does.
        redactor.Redact(difference).Should().Contain("MIIEvQIBADANBg");
        redactor.RedactLines(difference).Should().Be(
            "@@ -0,0 +1,5 @@\n+[secret removed]\n+[secret removed]\n+short\n+[secret removed]\n+key: [secret removed]");
    }

    [Fact]
    public void None_Should_ChangeNothing()
    {
        SecretRedactor.None.Count.Should().Be(0);
        SecretRedactor.None.Redact("nothing to hide").Should().Be("nothing to hide");
        SecretRedactor.None.RedactLines("nothing to hide").Should().Be("nothing to hide");
    }

    [Fact]
    public void FromEnvironment_Should_TakeTheValuesOfTheVariablesWhoseNamesLookLikeSecrets()
    {
        Dictionary<string, string> environment = new()
        {
            ["GAPGPT_API_KEY"] = "key-0123456789",
            ["github_token"] = "ghp-0123456789",
            ["Db_Password"] = "pass-0123456789",
            ["CLIENT_SECRET"] = "secret-0123456789",
            ["PATH"] = "/usr/local/bin:/usr/bin",
            ["KEYBOARD"] = "us",
            ["HOME"] = "/home/someone"
        };

        var redactor = SecretRedactor.FromEnvironment(environment);

        redactor.Count.Should().Be(4);
        redactor.Redact("key-0123456789 ghp-0123456789 pass-0123456789 secret-0123456789 /usr/local/bin:/usr/bin us")
            .Should().Be("[secret removed] [secret removed] [secret removed] [secret removed] /usr/local/bin:/usr/bin us");
    }

    [Fact]
    public void FromEnvironment_Should_UseTheGivenPatterns()
    {
        Dictionary<string, string> environment = new() { ["MY_LICENSE"] = "license-0123456789", ["API_KEY"] = "key-0123456789" };

        var redactor = SecretRedactor.FromEnvironment(environment, ["*LICENSE*"]);

        redactor.Redact("license-0123456789 key-0123456789").Should().Be("[secret removed] key-0123456789");
    }

    [Fact]
    public void Members_Should_Throw_When_AnArgumentIsMissing()
    {
        var secrets = () => new SecretRedactor(null!);
        var environment = () => SecretRedactor.FromEnvironment(null!);
        var text = () => SecretRedactor.None.Redact(null!);
        var lines = () => SecretRedactor.None.RedactLines(null!);

        secrets.Should().Throw<ArgumentNullException>();
        environment.Should().Throw<ArgumentNullException>();
        text.Should().Throw<ArgumentNullException>();
        lines.Should().Throw<ArgumentNullException>();
    }
}
