using System.Globalization;
using System.Text;

namespace PMS.Application.Common.Pagination;

/// <summary>
/// Where a bulk list stopped: the last row's id and, for lists ordered by a value (money tied up in
/// stock), that value. Sent to the client as an opaque base64url string; nothing secret in it, the
/// tenant filter still applies to whatever it points at.
/// </summary>
public readonly record struct CursorKey(Guid Id, decimal? Value = null)
{
    private const char Separator = '|';

    public string Encode()
    {
        var text = Value is { } v ? $"{v.ToString(CultureInfo.InvariantCulture)}{Separator}{Id:N}" : Id.ToString("N");
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(text)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    /// <summary>Null decodes to "start at the beginning"; anything else must be a cursor this API made.</summary>
    public static bool TryDecode(string? cursor, out CursorKey? key)
    {
        key = null;
        if (cursor is null) return true;
        try
        {
            var base64 = cursor.Replace('-', '+').Replace('_', '/');
            base64 = base64.PadRight(base64.Length + (4 - base64.Length % 4) % 4, '=');
            var text = Encoding.UTF8.GetString(Convert.FromBase64String(base64));
            var parts = text.Split(Separator);
            switch (parts.Length)
            {
                case 1 when Guid.TryParseExact(parts[0], "N", out var id):
                    key = new CursorKey(id);
                    return true;
                case 2 when decimal.TryParse(parts[0], NumberStyles.Number, CultureInfo.InvariantCulture, out var value)
                            && Guid.TryParseExact(parts[1], "N", out var id):
                    key = new CursorKey(id, value);
                    return true;
                default:
                    return false;
            }
        }
        catch (FormatException)
        {
            return false;
        }
    }

    /// <summary>The decoded cursor of a request whose validator already accepted it.</summary>
    public static CursorKey? Of(string? cursor) => TryDecode(cursor, out var key) ? key : null;
}
