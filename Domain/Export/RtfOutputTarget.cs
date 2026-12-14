using WordOptimization.Common;

namespace WordOptimization.Domain.Export;

public sealed class RtfOutputTarget(string path) : OutputTarget(path, AppConstants.RtfExtension)
{
    public override string FormatName => "RTF";

    public override OutputTarget WithPath(string newPath) => new RtfOutputTarget(newPath);
}
