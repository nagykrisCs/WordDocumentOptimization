namespace WordOptimization.Infrastructure.Rtf;

internal enum RtfTokenKind
{
    GroupStart,
    GroupEnd,
    ControlWord,     // \word or \wordN (the delimiting space belongs to the token)
    ControlSymbol,   // \x, including \'hh
    Text,            // one character
    Binary           // \binN with its N raw bytes
}

/// <summary>One token of an RTF text: [Start, End) in the source, plus the parsed name and parameter.</summary>
internal readonly record struct RtfToken(RtfTokenKind Kind, int Start, int End, string Name = "", int? Parameter = null, char Character = '\0');

/// <summary>
/// Splits RTF (read as Latin-1, so every byte is one char) into tokens. Only what is needed for the
/// SAP export; it never changes the text, so writing the tokens back gives the same bytes.
/// </summary>
internal static class RtfTokenizer
{
    public static IEnumerable<RtfToken> Tokenize(string rtf)
    {
        int i = 0;
        while (i < rtf.Length)
        {
            char c = rtf[i];
            switch (c)
            {
                case '{':
                    yield return new RtfToken(RtfTokenKind.GroupStart, i, ++i);
                    break;

                case '}':
                    yield return new RtfToken(RtfTokenKind.GroupEnd, i, ++i);
                    break;

                case '\\':
                    yield return ReadControl(rtf, ref i);
                    break;

                default:
                    yield return new RtfToken(RtfTokenKind.Text, i, ++i, Character: c);
                    break;
            }
        }
    }

    private static RtfToken ReadControl(string rtf, ref int i)
    {
        int start = i++;
        if (i >= rtf.Length)
            return new RtfToken(RtfTokenKind.ControlSymbol, start, i, Character: '\\');

        if (!IsAsciiLetter(rtf[i]))
        {
            char symbol = rtf[i++];
            if (symbol == '\'' && i + 2 <= rtf.Length && IsHex(rtf[i]) && IsHex(rtf[i + 1]))
            {
                char value = (char)Convert.ToInt32(rtf.Substring(i, 2), 16);
                i += 2;
                return new RtfToken(RtfTokenKind.ControlSymbol, start, i, "'", Character: value);
            }
            return new RtfToken(RtfTokenKind.ControlSymbol, start, i, Character: symbol);
        }

        int nameStart = i;
        while (i < rtf.Length && IsAsciiLetter(rtf[i])) i++;
        string name = rtf[nameStart..i];

        int? parameter = null;
        int numberStart = i;
        if (i < rtf.Length && (rtf[i] == '-' || char.IsAsciiDigit(rtf[i])))
        {
            i++;
            while (i < rtf.Length && char.IsAsciiDigit(rtf[i])) i++;
            if (int.TryParse(rtf.AsSpan(numberStart, i - numberStart), out int value)) parameter = value;
        }
        if (i < rtf.Length && rtf[i] == ' ') i++;   // the delimiter is part of the control word

        if (name == "bin" && parameter is > 0)
        {
            i = Math.Min(rtf.Length, i + parameter.Value);
            return new RtfToken(RtfTokenKind.Binary, start, i, name, parameter);
        }
        return new RtfToken(RtfTokenKind.ControlWord, start, i, name, parameter);
    }

    private static bool IsAsciiLetter(char c) => c is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z');

    private static bool IsHex(char c) => char.IsAsciiHexDigit(c);
}
