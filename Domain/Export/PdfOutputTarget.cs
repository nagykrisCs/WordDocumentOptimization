using WordOptimization.Common;

namespace WordOptimization.Domain.Export;

public sealed class PdfOutputTarget(string path) : OutputTarget(path, AppConstants.PdfExtension)
{
    public override string FormatName => "PDF";

    public override OutputTarget WithPath(string newPath) => new PdfOutputTarget(newPath);
}
