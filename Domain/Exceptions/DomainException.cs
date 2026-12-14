using WordOptimization.Common.Exceptions;

namespace WordOptimization.Domain.Exceptions;

/// <summary>A business rule was violated: the document does not have the expected structure.</summary>
public abstract class DomainException : WordOptimizationException
{
    protected DomainException(string message) : base(message)
    {
    }
}
