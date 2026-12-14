using Microsoft.Extensions.Logging;
using WordOptimization.Application.Abstractions;
using WordOptimization.Common.Privacy;

namespace WordOptimization.Infrastructure.Logging;

/// <summary>
/// Adapter from the Application's logging port to Microsoft.Extensions.Logging (Serilog behind it).
/// Last line of defence for privacy: every text argument is redacted (8+ digit numbers, user profile
/// paths) and exceptions are never handed to the logger raw, only as <see cref="SafeExceptionText"/>.
/// </summary>
public sealed class AppLogger<T>(ILogger<T> logger) : IAppLogger<T>
{
#pragma warning disable CA2254 // The template is passed through from the caller on purpose.
    public void Information(string messageTemplate, params object?[] args) =>
        logger.LogInformation(messageTemplate, Sanitize(args));

    public void Warning(string messageTemplate, params object?[] args) =>
        logger.LogWarning(messageTemplate, Sanitize(args));

    public void Error(Exception? exception, string messageTemplate, params object?[] args)
    {
        if (exception is null)
        {
            logger.LogError(messageTemplate, Sanitize(args));
            return;
        }

        object?[] withError = [.. Sanitize(args), SafeExceptionText.Describe(exception)];
        logger.LogError(messageTemplate + Environment.NewLine + "{Error}", withError);
    }
#pragma warning restore CA2254

    private static object?[] Sanitize(object?[] args) =>
        args.Select(a => a switch
        {
            null => null,
            string s => PersonalDataRedactor.Redact(s),
            Enum or bool or int or long or double or decimal or DateTime or DateTimeOffset or TimeSpan => a,
            _ => PersonalDataRedactor.Redact(a.ToString())
        }).ToArray();
}
