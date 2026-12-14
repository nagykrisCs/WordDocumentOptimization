namespace WordOptimization.Domain.Reports;

/// <summary>Value object: the month a time sheet list covers, written as "2026-10".</summary>
public readonly record struct ReportPeriod
{
    public ReportPeriod(int year, int month)
    {
        if (year is < 2000 or > 2100)
            throw new ArgumentOutOfRangeException(nameof(year), year, "Year must be between 2000 and 2100.");
        if (month is < 1 or > 12)
            throw new ArgumentOutOfRangeException(nameof(month), month, "Month must be between 1 and 12.");
        Year = year;
        Month = month;
    }

    public int Year { get; }
    public int Month { get; }

    public ReportPeriod Previous() => Month == 1 ? new ReportPeriod(Year - 1, 12) : new ReportPeriod(Year, Month - 1);

    public static ReportPeriod Of(DateOnly date) => new(date.Year, date.Month);

    /// <summary>Fallback when the document does not say: the list is made after the month it covers.</summary>
    public static ReportPeriod PreviousMonthOf(DateOnly today) => Of(today).Previous();

    public override string ToString() => $"{Year:D4}-{Month:D2}";
}
