namespace WordOptimization.Domain.Documents;

/// <summary>Value object: the character range covered by a top-level Word table.</summary>
public sealed record DocumentTable(TextRange Range)
{
    public bool Contains(int position) => position >= Range.Start && position < Range.End;
}
