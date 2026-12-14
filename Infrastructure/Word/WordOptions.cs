namespace WordOptimization.Infrastructure.Word;

/// <summary>Bound from the "Word" section of appsettings.json.</summary>
public sealed class WordOptions
{
    public const string SectionName = "Word";

    /// <summary>Show the Word window while processing. Only for troubleshooting.</summary>
    public bool Visible { get; set; }
}
