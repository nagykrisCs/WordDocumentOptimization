using System.Text.Json;
using System.Text.Json.Serialization;
using WordOptimization.Application.Abstractions;
using WordOptimization.Application.Settings;

namespace WordOptimization.Infrastructure.Settings;

/// <summary>
/// Stores <see cref="UserSettings"/> as JSON in %LOCALAPPDATA%\WordOptimization\settings.json.
/// A missing or damaged file silently gives the defaults: settings are a convenience, never a reason to fail.
/// </summary>
public sealed class JsonUserSettingsStore(string filePath, IAppLogger<JsonUserSettingsStore> logger) : IUserSettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "WordOptimization", "settings.json");

    public string FilePath { get; } = filePath;

    public UserSettings Load()
    {
        try
        {
            if (!File.Exists(FilePath))
                return new UserSettings();
            return JsonSerializer.Deserialize<UserSettings>(File.ReadAllText(FilePath), JsonOptions) ?? new UserSettings();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            logger.Warning("Settings could not be read, defaults are used ({ErrorType})", ex.GetType().Name);
            return new UserSettings();
        }
    }

    public void Save(UserSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            string temporary = FilePath + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(settings, JsonOptions));
            File.Move(temporary, FilePath, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.Warning("Settings could not be saved ({ErrorType})", ex.GetType().Name);
        }
    }
}
