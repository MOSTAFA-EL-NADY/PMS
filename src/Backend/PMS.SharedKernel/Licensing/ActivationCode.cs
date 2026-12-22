using System.Security.Cryptography;
using System.Text;

namespace PMS.SharedKernel.Licensing;

/// <summary>
/// The code a shop reads off its PC and sends to the seller to get a license: three short hashes of
/// the machine (Windows' machine id, the motherboard, the system drive), a version byte and a
/// checksum, in Crockford base32 groups of five ("PMS1-ABCDE-…"). Nothing in it can be turned back
/// into the machine's identifiers. A license matches when <see cref="LicenseRules.RequiredMatches"/>
/// of the three hashes match, so replacing one part of the PC doesn't stop the shop.
/// </summary>
public sealed record ActivationCode(IReadOnlyList<string> ComponentHashes)
{
    public const string Prefix = "PMS1";
    public const int ComponentCount = 3;
    public const int HashBytes = 8;
    private const byte Version = 1;
    private const int ChecksumBytes = 2;
    private const int GroupLength = 5;
    private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

    /// <summary>Hashes raw machine identifiers (in a fixed order) into a code.</summary>
    public static ActivationCode FromComponents(IReadOnlyList<string> rawComponents)
    {
        if (rawComponents.Count != ComponentCount)
            throw new ArgumentException($"Exactly {ComponentCount} machine components are needed.", nameof(rawComponents));
        return new ActivationCode(rawComponents.Select(HashComponent).ToList());
    }

    public static string HashComponent(string raw)
    {
        var normalized = (raw ?? string.Empty).Trim().ToUpperInvariant();
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes("pms-machine:" + normalized));
        return Convert.ToHexString(hash, 0, HashBytes);
    }

    public override string ToString()
    {
        var body = new List<byte> { Version };
        foreach (var hash in ComponentHashes) body.AddRange(Convert.FromHexString(hash));
        var checksum = SHA256.HashData(body.ToArray());
        body.AddRange(checksum.Take(ChecksumBytes));
        var encoded = Base32(body.ToArray());
        var groups = Enumerable.Range(0, (encoded.Length + GroupLength - 1) / GroupLength)
            .Select(i => encoded.Substring(i * GroupLength, Math.Min(GroupLength, encoded.Length - i * GroupLength)));
        return Prefix + "-" + string.Join("-", groups);
    }

    /// <summary>Reads a code typed or pasted by a person: case, spaces and dashes don't matter.</summary>
    public static bool TryParse(string? text, out ActivationCode? code)
    {
        code = null;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var cleaned = new string(text.Where(c => !char.IsWhiteSpace(c) && c != '-').ToArray()).ToUpperInvariant();
        if (!cleaned.StartsWith(Prefix, StringComparison.Ordinal)) return false;
        var bytes = FromBase32(cleaned[Prefix.Length..]);
        var expected = 1 + ComponentCount * HashBytes + ChecksumBytes;
        if (bytes is null || bytes.Length < expected || bytes[0] != Version) return false;
        var body = bytes.Take(1 + ComponentCount * HashBytes).ToArray();
        var checksum = SHA256.HashData(body).Take(ChecksumBytes);
        if (!checksum.SequenceEqual(bytes.Skip(body.Length).Take(ChecksumBytes))) return false;
        code = new ActivationCode(Enumerable.Range(0, ComponentCount)
            .Select(i => Convert.ToHexString(body, 1 + i * HashBytes, HashBytes)).ToList());
        return true;
    }

    private static string Base32(byte[] data)
    {
        var sb = new StringBuilder();
        int buffer = 0, bits = 0;
        foreach (var b in data)
        {
            buffer = (buffer << 8) | b;
            bits += 8;
            while (bits >= 5)
            {
                sb.Append(Alphabet[(buffer >> (bits - 5)) & 31]);
                bits -= 5;
            }
        }
        if (bits > 0) sb.Append(Alphabet[(buffer << (5 - bits)) & 31]);
        return sb.ToString();
    }

    private static byte[]? FromBase32(string text)
    {
        var bytes = new List<byte>();
        int buffer = 0, bits = 0;
        foreach (var raw in text)
        {
            var c = raw switch { 'O' => '0', 'I' or 'L' => '1', _ => raw };
            var value = Alphabet.IndexOf(c);
            if (value < 0) return null;
            buffer = (buffer << 5) | value;
            bits += 5;
            if (bits >= 8)
            {
                bytes.Add((byte)((buffer >> (bits - 8)) & 0xFF));
                bits -= 8;
            }
        }
        return bytes.ToArray();
    }
}
