using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using PMS.Application.Common.Desktop;

namespace PMS.Infrastructure.Desktop;

/// <summary>What a backup says about itself, readable without the key (it holds no shop data).</summary>
public sealed record BackupHeader
{
    public int Format { get; init; } = BackupCrypto.FormatVersion;
    public DateTime CreatedAt { get; init; }
    public string Kind { get; init; } = string.Empty;
    public string AppVersion { get; init; } = string.Empty;
    /// <summary>The newest database migration in the backup: a restore refuses one newer than the app.</summary>
    public string LastMigration { get; init; } = string.Empty;
}

/// <summary>The key was wrong, or the file was changed or cut short.</summary>
public sealed class BackupDecryptionException : Exception
{
    public BackupDecryptionException(string message) : base(message) { }
}

/// <summary>
/// A backup file (<c>.pmsbak</c>): <c>PMSBAK01</c>, the header (JSON, not secret but authenticated),
/// a salt, then the zip of the shop in 1 MiB chunks, each sealed with AES-256-GCM. The key comes
/// from the recovery key through PBKDF2-SHA256. Every chunk's nonce counts up and the last chunk is
/// marked, so a chunk that is changed, moved, dropped or cut off fails the check.
/// </summary>
public static class BackupCrypto
{
    public const int FormatVersion = 1;
    public const string Extension = ".pmsbak";
    private static readonly byte[] Magic = "PMSBAK01"u8.ToArray();
    private const int SaltBytes = 16;
    private const int NoncePrefixBytes = 4;
    private const int TagBytes = 16;
    private const int KeyBytes = 32;
    private const int Iterations = 210_000;
    private const int ChunkBytes = 1024 * 1024;
    private const int MaxHeaderBytes = 16 * 1024;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static async Task EncryptAsync(Stream plain, Stream output, BackupHeader header, string recoveryKey, CancellationToken ct)
    {
        var headerBytes = JsonSerializer.SerializeToUtf8Bytes(header, Json);
        var salt = RandomNumberGenerator.GetBytes(SaltBytes);
        var noncePrefix = RandomNumberGenerator.GetBytes(NoncePrefixBytes);
        var preamble = Preamble(headerBytes, salt, noncePrefix);
        await output.WriteAsync(preamble, ct);

        using var aes = new AesGcm(DeriveKey(recoveryKey, salt), TagBytes);
        var preambleHash = SHA256.HashData(preamble);
        var current = new byte[ChunkBytes];
        var next = new byte[ChunkBytes];
        var currentLength = await FillAsync(plain, current, ct);
        long index = 0;
        while (true)
        {
            var nextLength = currentLength == ChunkBytes ? await FillAsync(plain, next, ct) : 0;
            var final = nextLength == 0;
            var cipher = new byte[currentLength];
            var tag = new byte[TagBytes];
            aes.Encrypt(Nonce(noncePrefix, index), current.AsSpan(0, currentLength), cipher, tag, Aad(preambleHash, index, final));

            var lengthBytes = new byte[5];
            lengthBytes[0] = final ? (byte)1 : (byte)0;
            BinaryPrimitives.WriteInt32LittleEndian(lengthBytes.AsSpan(1), currentLength);
            await output.WriteAsync(lengthBytes, ct);
            await output.WriteAsync(cipher, ct);
            await output.WriteAsync(tag, ct);
            if (final) break;
            (current, next) = (next, current);
            currentLength = nextLength;
            index++;
        }
    }

    /// <summary>Reads only the header (lists, version checks). Null when the file isn't a backup.</summary>
    public static async Task<BackupHeader?> ReadHeaderAsync(Stream input, CancellationToken ct)
    {
        try
        {
            var (header, _, _, _) = await ReadPreambleAsync(input, ct);
            return header;
        }
        catch (BackupDecryptionException)
        {
            return null;
        }
    }

    public static async Task<BackupHeader> DecryptAsync(Stream input, Stream plain, string recoveryKey, CancellationToken ct)
    {
        var (header, preamble, salt, noncePrefix) = await ReadPreambleAsync(input, ct);
        using var aes = new AesGcm(DeriveKey(recoveryKey, salt), TagBytes);
        var preambleHash = SHA256.HashData(preamble);
        var lengthBytes = new byte[5];
        var tag = new byte[TagBytes];
        long index = 0;
        while (true)
        {
            if (await FillAsync(input, lengthBytes, ct) != lengthBytes.Length)
                throw new BackupDecryptionException("The backup is cut short.");
            var final = lengthBytes[0] == 1;
            var length = BinaryPrimitives.ReadInt32LittleEndian(lengthBytes.AsSpan(1));
            if (length is < 0 or > ChunkBytes) throw new BackupDecryptionException("The backup is damaged.");
            var cipher = new byte[length];
            if (await FillAsync(input, cipher, ct) != length || await FillAsync(input, tag, ct) != TagBytes)
                throw new BackupDecryptionException("The backup is cut short.");
            var clear = new byte[length];
            try
            {
                aes.Decrypt(Nonce(noncePrefix, index), cipher, tag, clear, Aad(preambleHash, index, final));
            }
            catch (AuthenticationTagMismatchException)
            {
                throw new BackupDecryptionException(index == 0 ? "Wrong recovery key." : "The backup is damaged.");
            }
            await plain.WriteAsync(clear, ct);
            if (final) return header;
            index++;
        }
    }

    private static async Task<(BackupHeader Header, byte[] Preamble, byte[] Salt, byte[] NoncePrefix)> ReadPreambleAsync(Stream input, CancellationToken ct)
    {
        var start = new byte[Magic.Length + 4];
        if (await FillAsync(input, start, ct) != start.Length || !start.AsSpan(0, Magic.Length).SequenceEqual(Magic))
            throw new BackupDecryptionException("Not a PMS backup.");
        var headerLength = BinaryPrimitives.ReadInt32LittleEndian(start.AsSpan(Magic.Length));
        if (headerLength is <= 0 or > MaxHeaderBytes) throw new BackupDecryptionException("Not a PMS backup.");
        var rest = new byte[headerLength + SaltBytes + NoncePrefixBytes];
        if (await FillAsync(input, rest, ct) != rest.Length) throw new BackupDecryptionException("Not a PMS backup.");

        BackupHeader? header;
        try { header = JsonSerializer.Deserialize<BackupHeader>(rest.AsSpan(0, headerLength), Json); }
        catch (JsonException) { header = null; }
        if (header is null || header.Format != FormatVersion) throw new BackupDecryptionException("Not a PMS backup.");

        var preamble = start.Concat(rest).ToArray();
        return (header, preamble, rest.AsSpan(headerLength, SaltBytes).ToArray(), rest.AsSpan(headerLength + SaltBytes).ToArray());
    }

    private static byte[] Preamble(byte[] header, byte[] salt, byte[] noncePrefix)
    {
        var length = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(length, header.Length);
        return [.. Magic, .. length, .. header, .. salt, .. noncePrefix];
    }

    private static byte[] DeriveKey(string recoveryKey, byte[] salt)
        => Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(RecoveryKeys.Normalize(recoveryKey)), salt, Iterations, HashAlgorithmName.SHA256, KeyBytes);

    private static byte[] Nonce(byte[] prefix, long index)
    {
        var nonce = new byte[12];
        prefix.CopyTo(nonce, 0);
        BinaryPrimitives.WriteInt64BigEndian(nonce.AsSpan(4), index);
        return nonce;
    }

    private static byte[] Aad(byte[] preambleHash, long index, bool final)
    {
        var aad = new byte[preambleHash.Length + 9];
        preambleHash.CopyTo(aad, 0);
        BinaryPrimitives.WriteInt64BigEndian(aad.AsSpan(preambleHash.Length), index);
        aad[^1] = final ? (byte)1 : (byte)0;
        return aad;
    }

    private static async Task<int> FillAsync(Stream stream, byte[] buffer, CancellationToken ct)
    {
        var total = 0;
        while (total < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(total), ct);
            if (read == 0) break;
            total += read;
        }
        return total;
    }

    public static byte[] Utf8(string text) => Encoding.UTF8.GetBytes(text);
}
