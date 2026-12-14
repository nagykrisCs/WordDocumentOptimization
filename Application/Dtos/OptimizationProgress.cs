namespace WordOptimization.Application.Dtos;

public enum OptimizationStep
{
    CheckingFile,
    OpeningFile,
    FindingEmployees,
    EmployeesFound,
    SeparatingManagers,
    InsertingPageBreaks,
    Verifying,
    SavingRtf,
    SavingPdf,
    Finishing
}

/// <summary>Which output file is being made: everyone (or everyone but the managers), or the managers' file.</summary>
public enum OutputPart
{
    Main,
    Managers
}

/// <param name="Percent">0–100, for the progress bar.</param>
/// <param name="EmployeeCount">Number of employee reports, once known.</param>
/// <param name="Part">The file being made when the managers are saved separately.</param>
public sealed record OptimizationProgress(OptimizationStep Step, int Percent, int? EmployeeCount = null, OutputPart Part = OutputPart.Main);
