namespace WordOptimization.Infrastructure.Rtf;

/// <summary>
/// The file is not shaped like the SAP export the fast mode understands; the Word method is used instead.
/// The message is a fixed description (never document text), so it may be logged.
/// </summary>
internal sealed class RtfNotSupportedException(string reason) : Exception(reason);
