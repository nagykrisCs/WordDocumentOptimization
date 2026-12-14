using WordOptimization.Domain.Export;
using Xunit;

namespace WordOptimization.Infrastructure.Tests.Domain;

public class OutputTargetsTests
{
    [Fact]
    public void Both_produces_rtf_and_pdf_with_the_same_name()
    {
        var targets = OutputTargets.For(ExportFormat.Both, Path.Combine("out", "Sheets_optimized.rtf"));

        Assert.Collection(targets,
            t => { Assert.IsType<RtfOutputTarget>(t); Assert.EndsWith("Sheets_optimized.rtf", t.FilePath); },
            t => { Assert.IsType<PdfOutputTarget>(t); Assert.EndsWith("Sheets_optimized.pdf", t.FilePath); });
    }

    [Fact]
    public void Extension_is_corrected_to_match_the_format()
    {
        var target = Assert.Single(OutputTargets.For(ExportFormat.Pdf, "Sheets.rtf"));

        Assert.Equal("Sheets.pdf", target.FilePath);
        Assert.Equal("PDF", target.FormatName);
    }
}
