namespace WordOptimization.Infrastructure.Tests.Fakes;

/// <summary>A clock stuck at a given local date (UTC time zone, so "local" = UTC).</summary>
internal sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public FixedTimeProvider(int year, int month, int day) : this(new DateTimeOffset(year, month, day, 10, 0, 0, TimeSpan.Zero)) { }

    public override DateTimeOffset GetUtcNow() => now;
    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
}
