using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace PMS.SharedKernel.Licensing;

/// <summary>What a license says. Signed by the seller's private key; the app holds only the public key.</summary>
public sealed record LicensePayload
{
    public required string LicenseId { get; init; }
    /// <summary>The shop the license was issued to, as the seller typed it.</summary>
    public required string Customer { get; init; }
    /// <summary>The machine's component hashes (<see cref="ActivationCode.ComponentHashes"/>).</summary>
    public required IReadOnlyList<string> Machine { get; init; }
    public required DateTime IssuedAt { get; init; }
    /// <summary>Null: the license never expires (the default, decision 3 of the desktop plan).</summary>
    public DateTime? ExpiresAt { get; init; }
    public string Edition { get; init; } = LicenseRules.DesktopEdition;
}

/// <summary>
/// A license file: <c>{"payload": base64(JSON), "signature": base64(ECDSA P-256 / SHA-256)}</c>.
/// The signature covers the exact payload bytes, so nothing in it can be changed without the
/// seller's private key, which never leaves the seller's machine (<c>tools/PMS.LicenseTool</c>).
/// </summary>
public static class LicenseFile
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private sealed record Envelope(string Payload, string Signature);

    public static string Sign(LicensePayload payload, ECDsa privateKey)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(payload, Json);
        var signature = privateKey.SignData(bytes, HashAlgorithmName.SHA256);
        return JsonSerializer.Serialize(new Envelope(Convert.ToBase64String(bytes), Convert.ToBase64String(signature)), Json);
    }

    /// <summary>The payload when the text is a license signed by the key's owner; otherwise null.</summary>
    public static LicensePayload? Verify(string? text, ECDsa publicKey)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        try
        {
            var envelope = JsonSerializer.Deserialize<Envelope>(text, Json);
            if (envelope is null) return null;
            var bytes = Convert.FromBase64String(envelope.Payload);
            var signature = Convert.FromBase64String(envelope.Signature);
            if (!publicKey.VerifyData(bytes, signature, HashAlgorithmName.SHA256)) return null;
            return JsonSerializer.Deserialize<LicensePayload>(bytes, Json);
        }
        catch (Exception e) when (e is JsonException or FormatException or CryptographicException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    public static ECDsa ImportPem(string pem)
    {
        var key = ECDsa.Create();
        key.ImportFromPem(pem);
        return key;
    }

    public static string NewLicenseId() => Convert.ToHexString(RandomNumberGenerator.GetBytes(8));

    public static byte[] Utf8(string text) => Encoding.UTF8.GetBytes(text);
}

/// <summary>The rules a license is checked against.</summary>
public static class LicenseRules
{
    public const string DesktopEdition = "desktop";
    /// <summary>Two of the machine's three parts must match: one part can be replaced.</summary>
    public const int RequiredMatches = 2;

    public static int Matches(LicensePayload license, ActivationCode machine)
        => license.Machine.Zip(machine.ComponentHashes).Count(p => string.Equals(p.First, p.Second, StringComparison.OrdinalIgnoreCase));

    public static bool FitsMachine(LicensePayload license, ActivationCode machine)
        => license.Machine.Count == ActivationCode.ComponentCount && Matches(license, machine) >= RequiredMatches;
}
