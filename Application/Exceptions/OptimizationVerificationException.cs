using WordOptimization.Common.Exceptions;

namespace WordOptimization.Application.Exceptions;

/// <summary>After applying the page breaks, re-reading the document did not give the expected result.</summary>
public sealed class OptimizationVerificationException(string details)
    : WordOptimizationException($"The result could not be verified, so no file was saved: {details}");
