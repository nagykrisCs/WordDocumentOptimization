using WordOptimization.Domain.Reports;

namespace WordOptimization.Application.Options;

/// <summary>
/// The managers (vezetők) whose reports are saved in a separate file ("…_vezetok_szeparalt").
/// To add or remove someone, change this list and build a new version.
/// Matching uses the SAP employee number only; it is never written to the log.
/// </summary>
public static class Managers
{
    public static ManagerRoster Roster { get; } = new(
        "36171294",   // Merkert Gerhard
        "33481786",   // Lénárt Péter Marcell
        "35917981",   // F.Kiss Zoltán Dávid
        "33845046",   // Szűcs Máté
        "33481919",   // Kosztelnik Árpád
        "33478549");  // Szilágyi Sándor
}
