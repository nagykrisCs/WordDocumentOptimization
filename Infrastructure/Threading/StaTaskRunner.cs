namespace WordOptimization.Infrastructure.Threading;

/// <summary>
/// Runs work on a new STA thread. Word COM automation needs STA, and running it off the
/// UI thread keeps the window responsive while Word works.
/// </summary>
public sealed class StaTaskRunner : IBackgroundWorkRunner
{
    public Task<T> RunAsync<T>(Func<T> work)
    {
        ArgumentNullException.ThrowIfNull(work);

        var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                // Retry COM calls that Word rejects while busy, instead of failing ("Call was rejected by callee").
                using (OleMessageFilter.Register())
                    completion.SetResult(work());
            }
            catch (Exception ex) { completion.SetException(ex); }
        })
        {
            IsBackground = true,
            Name = "Word automation (STA)"
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task;
    }
}
