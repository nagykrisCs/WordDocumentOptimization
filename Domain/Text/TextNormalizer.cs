using System.Globalization;
using System.Text;

namespace WordOptimization.Domain.Text;

/// <summary>
/// Produces a comparison-only form of text, so that recognition survives what RTF export and
/// Word do to it. The original text is never changed. Normalization:
/// <list type="bullet">
/// <item>control characters (paragraph/cell marks, page breaks, tabs) and all Unicode spaces become one space;</item>
/// <item>invisible characters (soft hyphen, zero-width space, ...) are removed;</item>
/// <item>accents are removed, so "ő", "õ" (wrong code page), "ö" and a decomposed "o + ̋" all become "o";</item>
/// <item>whitespace is collapsed and trimmed; everything is lower case.</item>
/// </list>
/// Example: "Időkimutatási   lista\r" → "idokimutatasi lista".
/// </summary>
public static class TextNormalizer
{
    public static string Normalize(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return string.Empty;

        string decomposed = text.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        bool pendingSpace = false;

        foreach (char c in decomposed)
        {
            UnicodeCategory category = CharUnicodeInfo.GetUnicodeCategory(c);

            if (category is UnicodeCategory.NonSpacingMark or UnicodeCategory.Format)
                continue;                               // accents, soft hyphen, zero-width characters

            if (char.IsWhiteSpace(c) || char.IsControl(c))
            {
                pendingSpace = builder.Length > 0;
                continue;
            }

            if (pendingSpace)
            {
                builder.Append(' ');
                pendingSpace = false;
            }
            builder.Append(char.ToLowerInvariant(c));
        }

        return builder.ToString();
    }
}
