using System.Security.Cryptography;
using System.Text;
using PMS.Application.Common.Desktop;

namespace PMS.Infrastructure.Desktop;

/// <summary>
/// The recovery key, kept in the protected secrets file: daily backups need it with nobody there to
/// type it. Shown as eight groups of four (e.g. <c>7K2Q-…</c>), compared ignoring case and dashes.
/// </summary>
public sealed class RecoveryKeyStore : IRecoveryKeyStore
{
    private const string Alphabet = "ABCDEFGHJKMNPQRSTVWXYZ23456789";
    private readonly DesktopSecretStore _secrets;

    public RecoveryKeyStore(DesktopSecretStore secrets) => _secrets = secrets;

    public string GetOrCreate() => _secrets.GetOrCreate(s => s.RecoveryKey, (s, v) => s.RecoveryKey = v, NewKey);

    public bool Matches(string candidate)
    {
        var stored = _secrets.Read(s => s.RecoveryKey);
        if (string.IsNullOrEmpty(stored)) return false;
        var a = Encoding.UTF8.GetBytes(RecoveryKeys.Normalize(stored));
        var b = Encoding.UTF8.GetBytes(RecoveryKeys.Normalize(candidate));
        return a.Length == b.Length && CryptographicOperations.FixedTimeEquals(a, b);
    }

    public void Replace(string key) => _secrets.Update(s => s.RecoveryKey = Format(RecoveryKeys.Normalize(key)));

    public static string NewKey()
    {
        // 32 characters from a 30-letter alphabet ≈ 157 bits: far beyond guessing, short enough to type.
        var chars = Enumerable.Range(0, 8 * RecoveryKeys.GroupLength)
            .Select(_ => Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)]).ToArray();
        return Format(new string(chars));
    }

    private static string Format(string normalized)
        => string.Join("-", Enumerable.Range(0, (normalized.Length + RecoveryKeys.GroupLength - 1) / RecoveryKeys.GroupLength)
            .Select(i => normalized.Substring(i * RecoveryKeys.GroupLength, Math.Min(RecoveryKeys.GroupLength, normalized.Length - i * RecoveryKeys.GroupLength))));
}
