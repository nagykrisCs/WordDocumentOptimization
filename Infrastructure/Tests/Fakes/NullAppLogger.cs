using WordOptimization.Application.Abstractions;

namespace WordOptimization.Infrastructure.Tests.Fakes;

internal sealed class NullAppLogger<T> : IAppLogger<T>
{
    public void Information(string messageTemplate, params object?[] args) { }
    public void Warning(string messageTemplate, params object?[] args) { }
    public void Error(Exception? exception, string messageTemplate, params object?[] args) { }
}
