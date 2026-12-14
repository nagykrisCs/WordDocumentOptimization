using System.Runtime.InteropServices;

namespace WordOptimization.Infrastructure.Threading;

/// <summary>
/// Standard fix for "Call was rejected by callee" (RPC_E_CALL_REJECTED / RPC_E_SERVERCALL_RETRYLATER):
/// while Word is busy (opening a big file, laying out pages, saving a PDF) it rejects incoming
/// automation calls. Without a message filter COM turns that into an error immediately; with this
/// filter the call is simply retried until Word is ready (up to <see cref="RetryTimeoutMs"/>).
/// Registered per STA thread, for the duration of the work.
/// </summary>
internal sealed class OleMessageFilter : IOleMessageFilter
{
    private const int RetryTimeoutMs = 5 * 60 * 1000;   // Word may be busy for minutes on a large document
    private const int RetryAfterMs = 250;
    private const int CancelCall = -1;
    private const int ServerCallIsHandled = 0;          // SERVERCALL_ISHANDLED
    private const int PendingMsgWaitDefProcess = 2;     // PENDINGMSG_WAITDEFPROCESS

    /// <summary>Registers the filter on the current STA thread; dispose to restore the previous one.</summary>
    public static IDisposable Register()
    {
        if (!OperatingSystem.IsWindows() || Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
            return new Registration(null, registered: false);

        int result = CoRegisterMessageFilter(new OleMessageFilter(), out IOleMessageFilter? previous);
        return new Registration(previous, registered: result == 0);
    }

    int IOleMessageFilter.HandleInComingCall(int dwCallType, IntPtr hTaskCaller, int dwTickCount, IntPtr lpInterfaceInfo) =>
        ServerCallIsHandled;

    /// <summary>Word said "busy" (reject type 1 = rejected, 2 = retry later): wait a bit and retry.</summary>
    int IOleMessageFilter.RetryRejectedCall(IntPtr hTaskCallee, int dwTickCount, int dwRejectType) =>
        dwRejectType is 1 or 2 && dwTickCount < RetryTimeoutMs ? RetryAfterMs : CancelCall;

    int IOleMessageFilter.MessagePending(IntPtr hTaskCallee, int dwTickCount, int dwPendingType) =>
        PendingMsgWaitDefProcess;

    [DllImport("ole32.dll")]
    private static extern int CoRegisterMessageFilter(IOleMessageFilter? newFilter, out IOleMessageFilter? oldFilter);

    private sealed class Registration(IOleMessageFilter? previous, bool registered) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed || !registered) return;
            _disposed = true;
            CoRegisterMessageFilter(previous, out _);
        }
    }
}

[ComImport]
[Guid("00000016-0000-0000-C000-000000000046")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IOleMessageFilter
{
    [PreserveSig]
    int HandleInComingCall(int dwCallType, IntPtr hTaskCaller, int dwTickCount, IntPtr lpInterfaceInfo);

    [PreserveSig]
    int RetryRejectedCall(IntPtr hTaskCallee, int dwTickCount, int dwRejectType);

    [PreserveSig]
    int MessagePending(IntPtr hTaskCallee, int dwTickCount, int dwPendingType);
}
