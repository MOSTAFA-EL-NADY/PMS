namespace PMS.Domain.Common;

/// <summary>
/// EAN-13 arithmetic, and the shape of the tenant's own (internal) barcodes:
/// <see cref="InternalPrefix"/> + a <see cref="InternalSequenceDigits"/>-digit sequence + the check
/// digit. GS1 keeps prefixes 200–299 for in-store use, so an internal code never clashes with a
/// supplier's barcode.
/// </summary>
public static class Ean13
{
    public const int Length = 13;
    public const string InternalPrefix = "200";
    public const int InternalSequenceDigits = 9;

    /// <summary>Largest sequence an internal barcode can carry.</summary>
    public static readonly long MaxInternalSequence = (long)Math.Pow(10, InternalSequenceDigits) - 1;

    /// <summary>The check digit of the first 12 digits (weights 1, 3, 1, 3… from the left).</summary>
    public static int CheckDigit(string twelveDigits)
    {
        ArgumentNullException.ThrowIfNull(twelveDigits);
        if (twelveDigits.Length != Length - 1 || !twelveDigits.All(char.IsAsciiDigit))
            throw new ArgumentException("Expected exactly 12 digits.", nameof(twelveDigits));
        var sum = 0;
        for (var i = 0; i < twelveDigits.Length; i++)
            sum += (twelveDigits[i] - '0') * (i % 2 == 0 ? 1 : 3);
        return (10 - sum % 10) % 10;
    }

    /// <summary>Whether <paramref name="code"/> is 13 digits with a correct check digit.</summary>
    public static bool IsValid(string? code)
        => code is { Length: Length }
           && code.All(char.IsAsciiDigit)
           && CheckDigit(code[..(Length - 1)]) == code[^1] - '0';

    /// <summary>The internal barcode for sequence <paramref name="sequence"/> (1…<see cref="MaxInternalSequence"/>).</summary>
    public static string Internal(long sequence)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(sequence, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(sequence, MaxInternalSequence);
        var body = InternalPrefix + sequence.ToString(System.Globalization.CultureInfo.InvariantCulture).PadLeft(InternalSequenceDigits, '0');
        return body + CheckDigit(body);
    }
}
