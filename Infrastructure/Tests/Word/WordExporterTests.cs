using WordOptimization.Domain.Export;
using WordOptimization.Infrastructure.Word;
using Xunit;

namespace WordOptimization.Infrastructure.Tests.Word;

public class WordExporterTests
{
    private readonly WordExporter[] _exporters = [new WordRtfExporter(), new WordPdfExporter()];

    [Fact]
    public void Each_target_is_handled_by_exactly_its_own_exporter()
    {
        foreach (OutputTarget target in OutputTargets.For(ExportFormat.Both, "out.rtf"))
        {
            var exporter = Assert.Single(_exporters, e => e.CanExport(target));
            Assert.Equal(target is PdfOutputTarget, exporter is WordPdfExporter);
        }
    }
}
