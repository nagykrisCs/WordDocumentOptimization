using System.Text.RegularExpressions;

namespace WordOptimization.Domain.Reports;

/// <summary>Value object: the 8-digit SAP employee number ("Dolgozó : 12345678").</summary>
public sealed partial record EmployeeId
{
    public EmployeeId(string value)
    {
        if (value is null || !EightDigits().IsMatch(value))
            throw new ArgumentException("An employee identifier consists of exactly 8 digits.", nameof(value));
        Value = value;
    }

    public string Value { get; }

    public override string ToString() => Value;

    [GeneratedRegex(@"^\d{8}$")]
    private static partial Regex EightDigits();
}
