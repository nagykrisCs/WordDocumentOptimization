using WordOptimization.Application.Settings;

namespace WordOptimization.Application.Abstractions;

/// <summary>Local per-user settings. Implementations never throw: a broken file means defaults.</summary>
public interface IUserSettingsStore
{
    UserSettings Load();
    void Save(UserSettings settings);
}
