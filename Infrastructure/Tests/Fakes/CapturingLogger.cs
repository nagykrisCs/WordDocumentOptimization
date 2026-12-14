using Microsoft.Extensions.Logging;
using WordOptimization.Application.Abstractions;
using WordOptimization.Infrastructure.Logging;

namespace WordOptimization.Infrastructure.Tests.Fakes;

/// <summary>An ILogger that renders every message (template + arguments, exception text) into <see cref="Lines"/>.</summary>
internal sealed class CapturingLogger<T> : ILogger<T>
{
    public List<string> Lines { get; } = [];

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        // Everything a sink could write: rendered message, raw property values and the exception.
        var text = formatter(state, exception);
        if (state is IEnumerable<KeyValuePair<string, object?>> properties)
            text += " | " + string.Join(" | ", properties.Select(p => $"{p.Key}={p.Value}"));
        if (exception is not null)
            text += " | " + exception;
        Lines.Add(text);
    }

    public string All => string.Join(Environment.NewLine, Lines);
}

/// <summary>Shared log: the real <see cref="AppLogger{T}"/> (with redaction) over one capturing logger per type.</summary>
internal sealed class LogCapture
{
    private readonly List<Func<string>> _sources = [];

    public IAppLogger<T> For<T>()
    {
        var inner = new CapturingLogger<T>();
        _sources.Add(() => inner.All);
        return new AppLogger<T>(inner);
    }

    public string All => string.Join(Environment.NewLine, _sources.Select(s => s()));
}
