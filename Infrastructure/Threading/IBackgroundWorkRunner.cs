namespace WordOptimization.Infrastructure.Threading;

/// <summary>Runs work off the UI thread (an STA thread in production, inline in tests).</summary>
public interface IBackgroundWorkRunner
{
    Task<T> RunAsync<T>(Func<T> work);
}
