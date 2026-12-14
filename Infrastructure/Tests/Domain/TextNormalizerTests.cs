using WordOptimization.Domain.Text;
using Xunit;

namespace WordOptimization.Infrastructure.Tests.Domain;

public class TextNormalizerTests
{
    [Theory]
    [InlineData("Időkimutatási lista", "idokimutatasi lista")]
    [InlineData("IDŐKIMUTATÁSI LISTA", "idokimutatasi lista")]
    [InlineData("Idõkimutatási lista", "idokimutatasi lista")]                     // ő exported as õ (code page 1252)
    [InlineData("Ido\u030Bkimutata\u0301si lista", "idokimutatasi lista")]          // decomposed accents (NFD)
    [InlineData("Ügyintéző : ASHU/QMM", "ugyintezo : ashu/qmm")]
    [InlineData("Űrlap ÁÉÍÓÖŐÚÜŰ áéíóöőúüű", "urlap aeiooouuu aeiooouuu")]
    public void Removes_accents_and_case(string input, string expected)
    {
        Assert.Equal(expected, TextNormalizer.Normalize(input));
    }

    [Theory]
    [InlineData("  Időkimutatási \t  lista \r", "idokimutatasi lista")]
    [InlineData("Időkimutatási\u00A0lista", "idokimutatasi lista")]                // non-breaking space
    [InlineData("Időkimutatási\u2007\u202Flista", "idokimutatasi lista")]          // other Unicode spaces
    [InlineData("Idő\u00ADkimutatási lis\u200Bta", "idokimutatasi lista")]         // soft hyphen, zero-width space
    [InlineData("\fIdőkimutatási lista\r\a", "idokimutatasi lista")]               // page break, cell mark
    [InlineData("Dolgozó\t:\t12345678", "dolgozo : 12345678")]
    public void Collapses_whitespace_and_control_characters(string input, string expected)
    {
        Assert.Equal(expected, TextNormalizer.Normalize(input));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("\r")]
    [InlineData(" \t\u00A0\f\r\a")]
    public void Blank_input_becomes_empty(string? input)
    {
        Assert.Equal(string.Empty, TextNormalizer.Normalize(input));
    }
}
