using System.Runtime.CompilerServices;

namespace WordOptimization.Common;

/// <summary>Argument checks used to protect invariants (encapsulation) in constructors.</summary>
public static class Guard
{
    public static T NotNull<T>(T? value, [CallerArgumentExpression(nameof(value))] string? name = null)
        where T : class
        => value ?? throw new ArgumentNullException(name);

    public static string NotNullOrWhiteSpace(string? value, [CallerArgumentExpression(nameof(value))] string? name = null)
        => string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException("Value must not be empty.", name)
            : value;

    public static int NotNegative(int value, [CallerArgumentExpression(nameof(value))] string? name = null)
        => value < 0 ? throw new ArgumentOutOfRangeException(name, value, "Value must not be negative.") : value;

    public static int Positive(int value, [CallerArgumentExpression(nameof(value))] string? name = null)
        => value <= 0 ? throw new ArgumentOutOfRangeException(name, value, "Value must be positive.") : value;
}
