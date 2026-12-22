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
    public static LicensePayload? Verify(string? text, ECDsa publicKey) => Check(text, publicKey).Payload;

    /// <summary>
    /// Reads a license and says why it fails: not a license at all (<see cref="LicenseCheck.NotALicense"/>),
    /// or a well-formed license whose signature isn't this key's (<see cref="LicenseCheck.WrongKey"/>:
    /// made with another private key, or changed after signing). The text is cleaned first
    /// (<see cref="Clean"/>), so a byte-order mark, line breaks or spaces from a copy, an editor or
    /// another encoding don't matter.
    /// </summary>
    public static LicenseCheckResult Check(string? text, ECDsa publicKey)
    {
        var cleaned = Clean(text);
        if (cleaned is null) return new(LicenseCheck.NotALicense, null);
        byte[] bytes, signature;
        try
        {
            var envelope = JsonSerializer.Deserialize<Envelope>(cleaned, Json);
            if (envelope is null || string.IsNullOrEmpty(envelope.Payload) || string.IsNullOrEmpty(envelope.Signature))
                return new(LicenseCheck.NotALicense, null);
            bytes = Convert.FromBase64String(envelope.Payload);
            signature = Convert.FromBase64String(envelope.Signature);
        }
        catch (Exception e) when (e is JsonException or FormatException or ArgumentException or NotSupportedException)
        {
            return new(LicenseCheck.NotALicense, null);
        }

        try
        {
            if (!publicKey.VerifyData(bytes, signature, HashAlgorithmName.SHA256))
                return new(LicenseCheck.WrongKey, null);
            var payload = JsonSerializer.Deserialize<LicensePayload>(bytes, Json);
            return payload is null ? new(LicenseCheck.NotALicense, null) : new(LicenseCheck.Valid, payload);
        }
        catch (Exception e) when (e is JsonException or CryptographicException or ArgumentException or NotSupportedException)
        {
            return new(LicenseCheck.WrongKey, null);
        }
    }

    /// <summary>
    /// The license's own text, without what a copy or an editor may add: a byte-order mark, NUL
    /// characters (UTF-16 read as UTF-8), whitespace and line breaks anywhere (the file holds only
    /// base64 and JSON names, which have none), and anything before its first <c>{</c> or after its
    /// last <c>}</c>. Null when nothing like a license is left.
    /// </summary>
    public static string? Clean(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var kept = new StringBuilder(text.Length);
        foreach (var c in text)
            if (!char.IsWhiteSpace(c) && c != '\uFEFF' && c != '\0' && c != '\u200B') kept.Append(c);
        var compact = kept.ToString();
        var start = compact.IndexOf('{', StringComparison.Ordinal);
        var end = compact.LastIndexOf('}');
        return start < 0 || end <= start ? null : compact[start..(end + 1)];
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

public enum LicenseCheck
{
    Valid,
    /// <summary>The text isn't a license file (or is cut short).</summary>
    NotALicense,
    /// <summary>A license file, but its signature isn't this key's: another key made it, or it was changed.</summary>
    WrongKey,
}

public sealed record LicenseCheckResult(LicenseCheck Outcome, LicensePayload? Payload);

/// <summary>
/// The seller's public key, compiled into the app (and into <c>tools/PMS.LicenseTool</c>, which
/// refuses to sign with a private key that doesn't match it): a license file can't point the app
/// at another key. The matching private key stays offline with the seller. To change keys:
/// <c>PMS.LicenseTool keygen</c>, paste the new public key here, rebuild and reinstall.
/// </summary>
public static class PmsLicenseKey
{
    public const string PublicPem = """
        -----BEGIN PUBLIC KEY-----
        MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAE5VJJOUx59rCMGVXcj1qn42UDXZRx
        RIN8rOIfHq6KSyeZMavY8dVnB/1ZS9n9rP3vdfgjRn8ZRrh0g6vPLmEYvA==
        -----END PUBLIC KEY-----
        """;

    /// <summary>True when the private key is the one whose public key is compiled into PMS.</summary>
    public static bool Matches(ECDsa privateKey)
    {
        using var embedded = LicenseFile.ImportPem(PublicPem);
        return embedded.ExportSubjectPublicKeyInfo().AsSpan().SequenceEqual(privateKey.ExportSubjectPublicKeyInfo());
    }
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
