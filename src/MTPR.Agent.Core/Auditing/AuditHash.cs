using System.Security.Cryptography;
using System.Text;

namespace MTPR.Agent.Core.Auditing;

/// <summary>
/// The form of a line of the audit log that both the writer and the verifier rely on: a line ends with the hash of everything before it.
/// </summary>
internal static class AuditHash
{
    public const string Separator = ",\"hash\":\"";
    public const string End = "\"}";

    /// <returns>
    /// The hash of the text as lower-case hexadecimal digits. With a key the hash can only be calculated by someone who has the key.
    /// </returns>
    public static string Of(string text, byte[]? key)
    {
        var content = Encoding.UTF8.GetBytes(text);

        return Convert.ToHexStringLower(key is null ? SHA256.HashData(content) : HMACSHA256.HashData(key, content));
    }
}
