namespace PMS.Application.Common.Logging;

/// <summary>Text from outside (a browser) made safe to put in a log line.</summary>
public static class LogText
{
    /// <summary>
    /// Control characters become spaces, so the text can't fake extra lines in a plain-text log;
    /// line breaks are kept only where <paramref name="keepLineBreaks"/> (a stack trace).
    /// </summary>
    public static string? Clean(string? text, bool keepLineBreaks = false)
    {
        if (string.IsNullOrEmpty(text)) return text;
        var chars = text.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            var c = chars[i];
            if (keepLineBreaks && c == '\n') continue;
            if (char.IsControl(c)) chars[i] = ' ';
        }
        return new string(chars);
    }
}
