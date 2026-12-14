namespace WordOptimization.Domain.Exceptions;

public sealed class NoReportsFoundException : DomainException
{
    public NoReportsFoundException()
        : base("No employee report (\"Időkimutatási lista\" followed by \"Dolgozó : <8 digits>\") was found " +
               "in the document. Nothing was changed.")
    {
    }
}
