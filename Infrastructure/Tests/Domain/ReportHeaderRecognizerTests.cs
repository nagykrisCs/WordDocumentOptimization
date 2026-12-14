using WordOptimization.Domain.Exceptions;
using WordOptimization.Domain.Reports;
using WordOptimization.Infrastructure.Tests.Fakes;
using Xunit;

namespace WordOptimization.Infrastructure.Tests.Domain;

public class ReportHeaderRecognizerTests
{
    private readonly ReportHeaderRecognizer _recognizer = new();

    private IReadOnlyList<ReportHeader> Recognize(SapDocumentBuilder builder) =>
        _recognizer.Recognize(builder.Build().ToReportDocument());

    [Fact]
    public void Recognizes_every_report_with_its_header_fields()
    {
        var headers = Recognize(new SapDocumentBuilder().Report("10000001").Report("10000002").Report("10000003"));

        Assert.Equal(["10000001", "10000002", "10000003"], headers.Select(h => h.EmployeeId.Value));
        Assert.All(headers, h =>
        {
            Assert.Equal(new DateOnly(2026, 11, 30), h.PrintDate);
            Assert.Equal(1, h.PageNumber);
        });
    }

    [Theory]
    [InlineData("Időkimutatási lista", "Dolgozó : 12345678")]
    [InlineData("Időkimutatási   lista", "Dolgozó:12345678")]
    [InlineData("  Időkimutatási\tlista  ", "Dolgozó  :\t12345678   Nagy Péter")]
    [InlineData("Időkimutatási\u00A0lista", "Dolgozó\u00A0:\u00A012345678")]
    [InlineData("IDŐKIMUTATÁSI LISTA", "DOLGOZÓ : 12345678")]
    [InlineData("Időkimutatási lista            ASHU", "  Dolgozó : 12345678 ")]  // trailing fields on the title line
    public void Tolerates_inconsistent_whitespace_and_case(string title, string employeeLine)
    {
        var header = Assert.Single(Recognize(new SapDocumentBuilder().Header(employeeLine, title: title)));

        Assert.Equal("12345678", header.EmployeeId.Value);
    }

    [Theory]
    [InlineData("Idõkimutatási lista", "Dolgozó : 12345678")]                       // code page damage: õ instead of ő
    [InlineData("Ido\u030Bkimutata\u0301si lista", "Dolgozo\u0301 : 12345678")]    // decomposed accents
    [InlineData("Idokimutatasi lista", "Dolgozo : 12345678")]                       // accents lost entirely
    [InlineData("Időkimutatási lista", "Dolgozó : 12345678 Ősz Ödön Űrhajós")]
    public void Tolerates_hungarian_accent_variants(string title, string employeeLine)
    {
        var header = Assert.Single(Recognize(new SapDocumentBuilder().Header(employeeLine, title: title)));

        Assert.Equal("12345678", header.EmployeeId.Value);
    }

    [Fact]
    public void Dolgozo_alone_never_starts_a_report()
    {
        var builder = new SapDocumentBuilder()
            .Report("10000001")
            .Paragraph("Dolgozó : 87654321")                       // valid-looking line without a title
            .Paragraph("Dolgozó aláírása: ________")
            .Paragraph("Lásd az Időkimutatási lista mellékletét.");  // title phrase, but not at the start

        var header = Assert.Single(Recognize(builder));

        Assert.Equal("10000001", header.EmployeeId.Value);
    }

    [Theory]
    [InlineData("Dolgozó : 1234567", "\"1234567\"")]
    [InlineData("Dolgozó : 123456789", "\"123456789\"")]
    [InlineData("Dolgozó : 1234567A", "\"1234567a\"")]
    [InlineData("Dolgozó : ABCDEFGH", "\"abcdefgh\"")]
    [InlineData("Dolgozó : ", "\"\"")]
    public void Invalid_employee_identifier_is_rejected(string employeeLine, string expectedInMessage)
    {
        var ex = Assert.Throws<InvalidReportHeaderException>(() =>
            Recognize(new SapDocumentBuilder().Report("10000001").Header(employeeLine)));

        Assert.Equal(2, ex.TitleOccurrence);
        Assert.Contains(expectedInMessage, ex.Message);
        Assert.Contains("Nothing was changed", ex.Message);
    }

    [Fact]
    public void Missing_employee_line_is_rejected()
    {
        var builder = new SapDocumentBuilder().Paragraph(SapDocumentBuilder.Title).Paragraph("Ügyintéző : ASHU/QMM");

        var ex = Assert.Throws<InvalidReportHeaderException>(() => Recognize(builder));

        Assert.Contains("no \"Dolgozó", ex.Message);
    }

    [Fact]
    public void Employee_line_of_the_next_report_is_not_borrowed()
    {
        var builder = new SapDocumentBuilder()
            .Paragraph(SapDocumentBuilder.Title)      // title without its own employee line
            .Header("Dolgozó : 10000002");

        Assert.Throws<InvalidReportHeaderException>(() => Recognize(builder));
    }

    [Fact]
    public void Employee_line_further_than_the_search_depth_is_not_used()
    {
        var builder = new SapDocumentBuilder().Paragraph(SapDocumentBuilder.Title);
        for (int i = 0; i < 3; i++) builder.Paragraph($"line {i}");
        builder.Paragraph("Dolgozó : 12345678");

        Assert.Throws<InvalidReportHeaderException>(() =>
            new ReportHeaderRecognizer(headerSearchDepth: 3).Recognize(builder.Build().ToReportDocument()));
        Assert.Single(new ReportHeaderRecognizer(headerSearchDepth: 4).Recognize(builder.Build().ToReportDocument()));
    }

    [Fact]
    public void Header_inside_table_cells_is_recognized()
    {
        var builder = new SapDocumentBuilder().Table(SapDocumentBuilder.Title, "Oldal: 1", "Dolgozó : 12345678");

        Assert.Equal("12345678", Assert.Single(Recognize(builder)).EmployeeId.Value);
    }

    [Theory]
    [InlineData("Nyomt.dátum: 2026.02.30       Oldal: 1")]   // impossible date
    [InlineData("Oldal: 1")]                                  // no date at all
    public void Print_date_is_optional(string dateLine)
    {
        var builder = new SapDocumentBuilder()
            .Paragraph(SapDocumentBuilder.Title).Paragraph(dateLine).Paragraph("Dolgozó : 12345678");

        var header = Assert.Single(Recognize(builder));

        Assert.Null(header.PrintDate);
        Assert.Equal(1, header.PageNumber);
    }
}
