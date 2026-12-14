using WordOptimization.Common.Exceptions;
using WordOptimization.Domain.Layout;

namespace WordOptimization.Application.Exceptions;

/// <summary>Thrown only when <c>AbortOnLayoutWarnings</c> is enabled.</summary>
public sealed class LayoutVerificationException : WordOptimizationException
{
    public LayoutVerificationException(IReadOnlyList<LayoutWarning> warnings)
        : base("The layout check failed, so no file was saved:" + Environment.NewLine +
               string.Join(Environment.NewLine, warnings.Select(w => "- " + w.Message)))
    {
        Warnings = warnings;
    }

    public IReadOnlyList<LayoutWarning> Warnings { get; }
}
