namespace WordOptimization.Application.Abstractions;

/// <summary>Logging port. Never log attendance data, only file names, counts and errors.</summary>
public interface IAppLogger<T>
{
    void Information(string messageTemplate, params object?[] args);
    void Warning(string messageTemplate, params object?[] args);
    void Error(Exception? exception, string messageTemplate, params object?[] args);
}
