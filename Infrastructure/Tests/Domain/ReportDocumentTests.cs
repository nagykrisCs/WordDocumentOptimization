using WordOptimization.Domain.Documents;
using Xunit;

namespace WordOptimization.Infrastructure.Tests.Domain;

public class ReportDocumentTests
{
    private static DocumentParagraph Paragraph(int index, int start, string text) =>
        new(index, new TextRange(start, start + text.Length), text, false);

    [Fact]
    public void Rejects_paragraphs_out_of_order()
    {
        Assert.Throws<ArgumentException>(() => new ReportDocument([Paragraph(1, 0, "a\r"), Paragraph(0, 2, "b\r")], []));
    }

    [Fact]
    public void Rejects_overlapping_paragraphs()
    {
        Assert.Throws<ArgumentException>(() => new ReportDocument([Paragraph(0, 0, "abc\r"), Paragraph(1, 2, "d\r")], []));
    }

    [Theory]
    [InlineData("\f\r", false, true, true)]
    [InlineData("\r", true, false, false)]
    [InlineData("Vége\f\r", false, false, true)]
    [InlineData("\fIdőkimutatási lista\r", false, true, false)]
    [InlineData(" \t\u00A0\r\a", true, false, false)]
    public void Paragraph_break_detection(string text, bool isBlank, bool startsWithBreak, bool endsWithBreak)
    {
        var paragraph = Paragraph(0, 0, text);

        Assert.Equal(isBlank, paragraph.IsBlank);
        Assert.Equal(startsWithBreak, paragraph.StartsWithPageBreak);
        Assert.Equal(endsWithBreak, paragraph.EndsWithPageBreak);
    }

    [Fact]
    public void Content_start_skips_leading_break()
    {
        Assert.Equal(11, Paragraph(0, 10, "\fIdőkimutatási lista\r").ContentStart);
    }

    [Fact]
    public void TextRange_rejects_end_before_start()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new TextRange(5, 4));
    }

    [Fact]
    public void EmployeeId_must_be_eight_digits()
    {
        Assert.Throws<ArgumentException>(() => new WordOptimization.Domain.Reports.EmployeeId("1234567"));
        Assert.Equal("12345678", new WordOptimization.Domain.Reports.EmployeeId("12345678").Value);
    }
}
