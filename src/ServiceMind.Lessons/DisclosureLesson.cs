using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ServiceMind.Lessons;

internal static class DisclosureLesson
{
    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static string Encode(bool passed) =>
        Base64Url(JsonSerializer.SerializeToUtf8Bytes(
            new object[] { "fixed-lesson-salt", "trainingPassed", passed }));

    private static string Digest(string encoded) =>
        Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(encoded)));

    public static void Run()
    {
        var disclosed = Encode(true);
        var committedDigest = Digest(disclosed);
        Check.That(Digest(disclosed) == committedDigest, "Original disclosure did not match.");
        Check.That(Digest(Encode(false)) != committedDigest,
            "Changed value matched the commitment.");
        Console.WriteLine("Original disclosure matches its digest; changed value does not.");
    }
}
