using WordOptimization.Common;

namespace WordOptimization.Domain.Documents;

/// <summary>Value object: a half-open character range [Start, End) inside a document.</summary>
public readonly record struct TextRange
{
    public TextRange(int start, int end)
    {
        Guard.NotNegative(start);
        if (end < start)
            throw new ArgumentOutOfRangeException(nameof(end), end, "End must not be before Start.");

        Start = start;
        End = end;
    }

    public int Start { get; }
    public int End { get; }
    public int Length => End - Start;
    public bool IsEmpty => Length == 0;
}
