using Xunit;

namespace WordOptimization.Infrastructure.Tests.Word;

/// <summary>A [Fact] that only runs where Microsoft Word is installed (skipped elsewhere, e.g. on a build server).</summary>
public sealed class WordFactAttribute : FactAttribute
{
    public WordFactAttribute()
    {
        if (!IsWordAvailable())
            Skip = "Microsoft Word is not installed on this machine.";
    }

    private static bool IsWordAvailable() =>
        OperatingSystem.IsWindows() && Type.GetTypeFromProgID("Word.Application") is not null;
}
