namespace WordOptimization.Domain.Exceptions;

public sealed class InvalidReportHeaderException : DomainException
{
    public InvalidReportHeaderException(int titleOccurrence, string reason)
        : base($"The header of report title #{titleOccurrence} (\"Időkimutatási lista\") is not valid: {reason}. " +
               "Nothing was changed.")
    {
        TitleOccurrence = titleOccurrence;
        Reason = reason;
    }

    /// <summary>1-based count of the title occurrence in the document.</summary>
    public int TitleOccurrence { get; }
    public string Reason { get; }
}
