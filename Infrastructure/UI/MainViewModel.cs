using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Options;
using WordOptimization.Application.Abstractions;
using WordOptimization.Application.Dtos;
using WordOptimization.Application.Settings;
using WordOptimization.Application.UseCases;
using WordOptimization.Common;
using WordOptimization.Domain.Export;
using WordOptimization.Domain.Reports;
using WordOptimization.Infrastructure.Threading;
using WordOptimization.Infrastructure.UI.Errors;
using WordOptimization.Infrastructure.UI.Services;

namespace WordOptimization.Infrastructure.UI;

public enum AppScreen
{
    Main,
    Working,
    Result,
    Error
}

/// <summary>
/// The whole UI flow: pick a file → Indítás → progress → result or error. No Word, file or dialog code here:
/// everything goes through the use case and small services, so it is unit-testable.
/// Never logs file names or exception messages (they may contain names or employee numbers).
/// </summary>
public sealed partial class MainViewModel : ObservableObject
{
    private readonly OptimizeDocumentUseCase _optimizeDocument;
    private readonly IUserSettingsStore _settingsStore;
    private readonly IDialogService _dialogs;
    private readonly IShellService _shell;
    private readonly IBackgroundWorkRunner _runner;
    private readonly ErrorTranslator _errors;
    private readonly UiOptions _ui;
    private readonly StartupOptions _startup;
    private readonly TimeProvider _time;
    private readonly IAppLogger<MainViewModel> _logger;

    private UserSettings _settings = new();
    private CancellationTokenSource? _cancellation;
    private OptimizationStep? _lastStep;
    private bool _closeAfterRun;
    private bool _initialized;

    public MainViewModel(
        OptimizeDocumentUseCase optimizeDocument,
        IUserSettingsStore settingsStore,
        IDialogService dialogs,
        IShellService shell,
        IBackgroundWorkRunner runner,
        ErrorTranslator errors,
        IOptions<UiOptions> ui,
        StartupOptions startup,
        TimeProvider time,
        IAppLogger<MainViewModel> logger)
    {
        _optimizeDocument = optimizeDocument;
        _settingsStore = settingsStore;
        _dialogs = dialogs;
        _shell = shell;
        _runner = runner;
        _errors = errors;
        _ui = ui.Value;
        _startup = startup;
        _time = time;
        _logger = logger;
    }

    /// <summary>Raised when the window may close (after a running job was cancelled and finished).</summary>
    public event EventHandler? CloseRequested;

    public string VersionText => $"Verzió {AppVersion.Current}";
    public string SupportContact => _ui.EffectiveSupportContact;

    // ---- state ---------------------------------------------------------------------------------

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsMain), nameof(IsWorking))]
    [NotifyCanExecuteChangedFor(nameof(StartCommand), nameof(BrowseCommand), nameof(CancelCommand), nameof(RetryCommand), nameof(RetryFailedCommand))]
    private AppScreen _screen = AppScreen.Main;

    public bool IsMain => Screen == AppScreen.Main;
    public bool IsWorking => Screen == AppScreen.Working;

    private IReadOnlyList<string> _selectedFiles = [];

    /// <summary>Full paths of the files to process, in order. Several files are processed one after the other.</summary>
    public IReadOnlyList<string> SelectedFiles
    {
        get => _selectedFiles;
        private set
        {
            _selectedFiles = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasFile));
            OnPropertyChanged(nameof(SelectedFileName));
            OnPropertyChanged(nameof(SelectedFilesList));
            StartCommand.NotifyCanExecuteChanged();
            RetryCommand.NotifyCanExecuteChanged();
        }
    }

    /// <summary>The single selected file (tests and tooltips); null when none or several are selected.</summary>
    public string? SelectedFilePath => SelectedFiles.Count == 1 ? SelectedFiles[0] : null;

    public bool HasFile => SelectedFiles.Count > 0;

    public string SelectedFileName => SelectedFiles.Count switch
    {
        0 => "Nincs kiválasztott fájl",
        1 => Path.GetFileName(SelectedFiles[0]),
        _ => $"{SelectedFiles.Count} fájl kiválasztva – sorban egymás után készülnek el"
    };

    /// <summary>All selected file names, one per line (shown as a tooltip).</summary>
    public string SelectedFilesList => string.Join(Environment.NewLine, SelectedFiles.Select(Path.GetFileName));

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRtf), nameof(IsPdf), nameof(IsBoth))]
    private ExportFormat _selectedFormat = ExportFormat.Rtf;

    // RadioButtons bind to these: simpler (and keyboard friendly) than a converter.
    public bool IsRtf { get => SelectedFormat == ExportFormat.Rtf; set { if (value) SelectedFormat = ExportFormat.Rtf; } }
    public bool IsPdf { get => SelectedFormat == ExportFormat.Pdf; set { if (value) SelectedFormat = ExportFormat.Pdf; } }
    public bool IsBoth { get => SelectedFormat == ExportFormat.Both; set { if (value) SelectedFormat = ExportFormat.Both; } }

    /// <summary>A short note under the main content (e.g. "Ez nem RTF fájl…"). Shown on every screen.</summary>
    [ObservableProperty]
    private string? _infoMessage;

    [ObservableProperty]
    private int _progressPercent;

    [ObservableProperty]
    private string _progressText = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CancelCommand))]
    private bool _isCancelling;

    [ObservableProperty]
    private string _resultHeadline = string.Empty;

    [ObservableProperty]
    private string? _resultComparison;

    [ObservableProperty]
    private string? _resultNote;

    public ObservableCollection<string> ResultFiles { get; } = [];

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    private string _errorDetails = string.Empty;

    [ObservableProperty]
    private bool _showErrorDetails;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RetryCommand))]
    private bool _canRetry;

    // ---- lifecycle -----------------------------------------------------------------------------

    /// <summary>Called once when the window is shown.</summary>
    public void Initialize()
    {
        if (_initialized)
            return;
        _initialized = true;

        _settings = _settingsStore.Load();
        SelectedFormat = Enum.IsDefined(_settings.LastFormat) ? _settings.LastFormat : ExportFormat.Rtf;

        if (!_settings.DesktopShortcutOffered)
        {
            _settings.DesktopShortcutOffered = true;
            SaveSettings();
            if (_dialogs.Confirm("Szeretnél egy parancsikont az Asztalra, hogy legközelebb könnyen megtaláld a programot?"))
                TryShell(_shell.CreateDesktopShortcut, "Nem sikerült létrehozni a parancsikont az Asztalon.");
        }

        if (_startup.FilePaths.Count > 0)
            LoadFiles(_startup.FilePaths);
    }

    /// <summary>Window closing. False = keep the window open (a job is being cancelled first).</summary>
    public bool TryClose()
    {
        if (Screen != AppScreen.Working)
            return true;

        _closeAfterRun = true;
        RequestCancel();
        return false;
    }

    // ---- file selection ------------------------------------------------------------------------

    public bool CanAcceptFiles => Screen != AppScreen.Working;

    /// <summary>
    /// Drag &amp; drop, "Tallózás…" and the command line. Every existing .rtf file is taken (in the given order);
    /// anything else is skipped and explained. If nothing usable is left, the previous selection stays.
    /// </summary>
    public void LoadFiles(IReadOnlyList<string> paths)
    {
        if (!CanAcceptFiles || paths.Count == 0)
            return;

        var rtfs = paths
            .Where(p => string.Equals(Path.GetExtension(p), AppConstants.RtfExtension, StringComparison.OrdinalIgnoreCase) && !Directory.Exists(p))
            .ToList();

        if (rtfs.Count == 0)
        {
            InfoMessage = "Ez nem RTF fájl. Az SAP-ból mentett .rtf fájlt húzd ide, vagy kattints a „Tallózás…” gombra.";
            return;
        }

        var existing = rtfs.Where(File.Exists)
            .Select(Path.GetFullPath)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (existing.Count == 0)
        {
            InfoMessage = "A fájl nem található. Lehet, hogy áthelyezték vagy törölték.";
            return;
        }

        SelectedFiles = existing;
        InfoMessage = null;
        Screen = AppScreen.Main;
        _settings.LastFolder = Path.GetDirectoryName(existing[0]);
        SaveSettings();

        // Duplicates are not "skipped": only non-RTF and missing files count.
        int skipped = paths.Count - rtfs.Count + rtfs.Count(p => !File.Exists(p));
        if (skipped > 0)
            InfoMessage = $"{skipped} fájl kimaradt, mert nem RTF vagy nem található. A többi ({existing.Count}) ki van választva.";
    }

    private bool CanBrowse() => Screen != AppScreen.Working;

    [RelayCommand(CanExecute = nameof(CanBrowse))]
    private void Browse()
    {
        string? folder = HasFile ? Path.GetDirectoryName(SelectedFiles[0]) : _settings.LastFolder;
        if (_dialogs.PickInputFiles(folder) is { Count: > 0 } paths)
            LoadFiles(paths);
    }

    partial void OnSelectedFormatChanged(ExportFormat value)
    {
        if (!_initialized || _settings.LastFormat == value)
            return;
        _settings.LastFormat = value;
        SaveSettings();
    }

    // ---- run -----------------------------------------------------------------------------------

    private bool CanStart() => Screen == AppScreen.Main && HasFile;

    [RelayCommand(CanExecute = nameof(CanStart))]
    private Task StartAsync() => RunAsync();

    private bool CanRetryRun() => Screen == AppScreen.Error && CanRetry && HasFile;

    [RelayCommand(CanExecute = nameof(CanRetryRun))]
    private Task RetryAsync() => RunAsync();

    /// <summary>The result of one input file in a run.</summary>
    private sealed record FileOutcome(string InputPath, OptimizeDocumentResponse? Response, FriendlyError? Error, string? Details);

    /// <summary>Processes the selected files one after the other. A failing file does not stop the others.</summary>
    private async Task RunAsync()
    {
        var files = SelectedFiles.ToList();
        ExportFormat format = SelectedFormat;
        using var cancellation = new CancellationTokenSource();
        _cancellation = cancellation;
        _lastStep = null;
        IsCancelling = false;
        InfoMessage = null;
        ShowProgress(new OptimizationProgress(OptimizationStep.CheckingFile, 0), 0, files.Count);
        Screen = AppScreen.Working;

        var outcomes = new List<FileOutcome>();
        bool cancelled = false;
        SynchronizationContext? ui = SynchronizationContext.Current;
        try
        {
            for (int index = 0; index < files.Count; index++)
            {
                if (cancellation.IsCancellationRequested) { cancelled = true; break; }

                int current = index;
                _lastStep = null;
                // Progress arrives on the worker thread; hand it to the UI thread (if there is one).
                var progress = new CallbackProgress<OptimizationProgress>(p =>
                {
                    _lastStep = p.Step;
                    if (ui is null) ShowProgress(p, current, files.Count);
                    else ui.Post(_ => ShowProgress(p, current, files.Count), null);
                });

                var request = new OptimizeDocumentRequest(files[index], format);
                try
                {
                    OptimizeDocumentResponse response = await _runner.RunAsync(
                        () => _optimizeDocument.Execute(request, progress, cancellation.Token));
                    outcomes.Add(new FileOutcome(files[index], response, null, null));
                }
                catch (OperationCanceledException)
                {
                    _logger.Information("Optimization cancelled by the user at step {Step} (file {Number} of {Count})",
                        _lastStep, index + 1, files.Count);
                    cancelled = true;
                    break;
                }
                catch (Exception ex)
                {
                    FriendlyError error = _errors.Translate(ex);
                    // Kind, step and position only: the exception goes through the redacting logger, never its raw message.
                    _logger.Error(ex, "Optimization failed ({Kind}) at step {Step} (file {Number} of {Count})",
                        error.Kind, _lastStep, index + 1, files.Count);
                    string details = DiagnosticReport.Build(ex, error.Kind, _lastStep?.ToString(), _time.GetLocalNow());
                    outcomes.Add(new FileOutcome(files[index], null, error, details));
                }
            }
        }
        finally
        {
            _cancellation = null;
            IsCancelling = false;
        }

        ShowOutcome(files, outcomes, cancelled);

        if (_closeAfterRun)
            CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    private void ShowOutcome(IReadOnlyList<string> files, IReadOnlyList<FileOutcome> outcomes, bool cancelled)
    {
        if (outcomes.Count == 0)
        {
            Screen = AppScreen.Main;
            InfoMessage = "Megszakítva. Nem jött létre új fájl.";
            return;
        }

        if (files.Count == 1)
        {
            FileOutcome only = outcomes[0];
            if (only.Response is { } response) ShowResult(response);
            else ShowError(only.Error!, only.Details!);
            return;
        }

        ShowBatchResult(files, outcomes, cancelled);
    }

    private void ShowError(FriendlyError error, string details)
    {
        ErrorMessage = error.Message;
        CanRetry = error.CanRetry;
        ErrorDetails = details;
        ShowErrorDetails = false;
        Screen = AppScreen.Error;
    }

    private bool CanCancel() => Screen == AppScreen.Working && !IsCancelling;
    [RelayCommand(CanExecute = nameof(CanCancel))]
    private void Cancel() => RequestCancel();

    private void RequestCancel()
    {
        if (_cancellation is null || IsCancelling)
            return;
        IsCancelling = true;
        ProgressText = "Megszakítás… A Word befejezi az aktuális lépést, majd bezárul.";
        _cancellation.Cancel();
    }

    private void ShowProgress(OptimizationProgress progress, int fileIndex, int fileCount)
    {
        if (Screen != AppScreen.Working && progress.Step != OptimizationStep.CheckingFile)
            return;
        ProgressPercent = (fileIndex * 100 + progress.Percent) / Math.Max(1, fileCount);
        if (!IsCancelling)
            ProgressText = fileCount > 1
                ? $"{fileIndex + 1}. fájl a {fileCount}-ból: {Describe(progress)}"
                : Describe(progress);
    }

    internal static string Describe(OptimizationProgress p) =>
        p.Part == OutputPart.Managers && p.Step != OptimizationStep.CheckingFile ? "Vezetők fájlja: " + DescribeStep(p) : DescribeStep(p);

    private static string DescribeStep(OptimizationProgress p) => p.Step switch
    {
        OptimizationStep.CheckingFile => "Fájl ellenőrzése…",
        OptimizationStep.OpeningFile => "Fájl megnyitása…",
        OptimizationStep.FindingEmployees => "Dolgozók keresése…",
        OptimizationStep.EmployeesFound => $"{p.EmployeeCount} dolgozó megtalálva…",
        OptimizationStep.SeparatingManagers => "Vezetők külön választása…",
        OptimizationStep.InsertingPageBreaks => $"Oldaltörések beillesztése ({p.EmployeeCount} dolgozó)…",
        OptimizationStep.Verifying => "Ellenőrzés: minden dolgozó külön oldalon kezdődik?…",
        OptimizationStep.SavingRtf => "RTF mentése…",
        OptimizationStep.SavingPdf => "PDF mentése…",
        OptimizationStep.Finishing => "Befejezés…",
        _ => "Feldolgozás…"
    };

    // ---- result --------------------------------------------------------------------------------

    /// <summary>True when the result belongs to exactly one input file ("Fájl megnyitása" makes sense).</summary>
    [ObservableProperty]
    private bool _isSingleResult;

    /// <summary>Some files of a batch failed: show "Részletek az IT-nak" and "Hibás fájlok újra" on the result screen.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RetryFailedCommand))]
    private bool _hasResultErrors;

    private IReadOnlyList<IReadOnlyList<string>> _savedFileGroups = [];
    private IReadOnlyList<string> _failedInputs = [];

    private void ShowResult(OptimizeDocumentResponse response)
    {
        ReportPeriod period = response.Period;
        ResultHeadline = "✔ Kész: " + Counts(response) + ", mindegyik külön oldalon.";

        int? previousCount = RunHistory.CountFor(_settings, period.Previous());
        ResultComparison = previousCount is { } count ? $"Előző hónap ({period.Previous()}): {count} dolgozó" : null;
        ResultNote = ReviewNote(response, "Érdemes ránézni ezekre a lapokra (sorszám a fájlban): ");

        _savedFileGroups = FileGroups(response).ToList();
        _failedInputs = [];
        HasResultErrors = false;
        IsSingleResult = true;
        ResultFiles.Clear();
        foreach (string file in response.SavedFiles)
            ResultFiles.Add(Path.GetFileName(file));

        Remember(response);
        SaveSettings();
        Screen = AppScreen.Result;
    }

    private void ShowBatchResult(IReadOnlyList<string> files, IReadOnlyList<FileOutcome> outcomes, bool cancelled)
    {
        var succeeded = outcomes.Where(o => o.Response is not null).ToList();
        var failed = outcomes.Where(o => o.Error is not null).ToList();
        int employees = succeeded.Sum(o => o.Response!.TotalReportCount);

        ResultHeadline = failed.Count == 0 && !cancelled
            ? $"✔ Kész: {files.Count} fájl, összesen {employees} dolgozó, mindegyik külön oldalon."
            : $"{succeeded.Count} / {files.Count} fájl készült el.";
        ResultComparison = null;

        ResultFiles.Clear();
        foreach (FileOutcome outcome in outcomes)
        {
            string name = Path.GetFileName(outcome.InputPath);
            ResultFiles.Add(outcome.Response is { } r
                ? $"✔ {string.Join(", ", r.SavedFiles.Select(Path.GetFileName))} ({Counts(r)})"
                : $"✖ {name}: {outcome.Error!.Message}");
        }
        foreach (string notDone in files.Skip(outcomes.Count))
            ResultFiles.Add($"– {Path.GetFileName(notDone)}: nem készült el (megszakítva)");

        var notes = succeeded
            .Select(o => ReviewNote(o.Response!, $"Érdemes ránézni: {Path.GetFileName(o.InputPath)} – lapok: "))
            .OfType<string>()
            .ToList();
        if (cancelled)
            notes.Add("Megszakítva: az elkészült fájlok megmaradtak, a többi nem készült el.");
        ResultNote = notes.Count > 0 ? string.Join(Environment.NewLine, notes) : null;

        _savedFileGroups = succeeded.SelectMany(o => FileGroups(o.Response!)).ToList();
        _failedInputs = failed.Select(o => o.InputPath).ToList();
        HasResultErrors = failed.Count > 0;
        IsSingleResult = succeeded.Count == 1;
        ErrorDetails = string.Join(Environment.NewLine + Environment.NewLine,
            failed.Select(o => $"--- {outcomes.ToList().IndexOf(o) + 1}. fájl ---{Environment.NewLine}{o.Details}"));
        ShowErrorDetails = false;

        foreach (FileOutcome outcome in succeeded)
            Remember(outcome.Response!);
        SaveSettings();
        Screen = AppScreen.Result;
    }

    /// <summary>History holds only "period → employee count", and only when the period came from the document.</summary>
    private void Remember(OptimizeDocumentResponse response)
    {
        if (response.PeriodFromDocument)
            RunHistory.Record(_settings, response.Period, response.TotalReportCount);
    }

    /// <summary>"137 dolgozó + 6 vezető külön fájlban", or just "137 dolgozó" without a managers' file.</summary>
    internal static string Counts(OptimizeDocumentResponse r) =>
        !r.HasManagerFile ? $"{r.ReportCount} dolgozó"
        : r.ReportCount == 0 ? $"{r.ManagerReportCount} vezető (külön fájlban)"
        : $"{r.ReportCount} dolgozó + {r.ManagerReportCount} vezető külön fájlban";

    private static string? ReviewNote(OptimizeDocumentResponse r, string prefix)
    {
        var parts = new List<string>();
        if (r.ReportsToReview.Count > 0)
            parts.Add(string.Join(", ", r.ReportsToReview.Select(n => n + ".")));
        if (r.ManagerReportsToReview.Count > 0)
            parts.Add("vezetők fájljában " + string.Join(", ", r.ManagerReportsToReview.Select(n => n + ".")));
        return parts.Count > 0 ? prefix + string.Join("; ", parts) : null;
    }

    /// <summary>The files of one output (RTF and/or PDF of the same name): the main file and the managers' file are two groups.</summary>
    private static IEnumerable<IReadOnlyList<string>> FileGroups(OptimizeDocumentResponse r) =>
        r.SavedFiles.GroupBy(f => Path.ChangeExtension(f, null), StringComparer.OrdinalIgnoreCase).Select(g => (IReadOnlyList<string>)g.ToList());

    /// <summary>The PDF if there is one (opens/prints the same way everywhere), otherwise the RTF.</summary>
    private static string? Preferred(IReadOnlyList<string> savedFiles) =>
        savedFiles.FirstOrDefault(f => f.EndsWith(AppConstants.PdfExtension, StringComparison.OrdinalIgnoreCase))
        ?? savedFiles.FirstOrDefault();

    private IEnumerable<string> PreferredFiles => _savedFileGroups.Select(Preferred).OfType<string>();

    [RelayCommand]
    private void OpenFile()
    {
        if (PreferredFiles.FirstOrDefault() is { } file)
            TryShell(() => _shell.OpenFile(file), "Nem sikerült megnyitni a fájlt. Nyisd meg a mappát, és kattints rá duplán.");
    }

    [RelayCommand]
    private void OpenFolder()
    {
        if (PreferredFiles.FirstOrDefault() is { } file)
            TryShell(() => _shell.ShowInFolder(file), "Nem sikerült megnyitni a mappát.");
    }

    /// <summary>Prints every file of the run (one per input).</summary>
    [RelayCommand]
    private void Print()
    {
        foreach (string file in PreferredFiles.ToList())
            TryShell(() => _shell.Print(file), "Nem sikerült elindítani a nyomtatást. Nyisd meg a fájlt, és nyomtasd onnan.");
    }

    private bool CanRetryFailed() => HasResultErrors && Screen == AppScreen.Result;

    /// <summary>Runs again only the files that failed in the batch.</summary>
    [RelayCommand(CanExecute = nameof(CanRetryFailed))]
    private Task RetryFailedAsync()
    {
        SelectedFiles = _failedInputs.ToList();
        return RunAsync();
    }

    /// <summary>Back to the start screen for the next file(s).</summary>
    [RelayCommand]
    private void NewFile()
    {
        SelectedFiles = [];
        InfoMessage = null;
        Screen = AppScreen.Main;
    }

    // ---- error details & help ------------------------------------------------------------------

    [RelayCommand]
    private void ToggleDetails() => ShowErrorDetails = !ShowErrorDetails;

    [RelayCommand]
    private void CopyDetails() =>
        InfoMessage = _dialogs.CopyToClipboard(ErrorDetails)
            ? "A részleteket a vágólapra másoltam. Illeszd be egy e-mailbe (Ctrl+V)."
            : "A másolás nem sikerült. Jelöld ki a szöveget, és nyomj Ctrl+C-t.";

    [RelayCommand]
    private void Help()
    {
        string url = _ui.EffectiveHelpUrl;
        if (!string.IsNullOrWhiteSpace(url) && _shell.IsNetworkAvailable() && _shell.TryOpenUrl(url))
            return;
        _dialogs.ShowHelp(HelpText.Build(SupportContact));
    }

    // ---- helpers -------------------------------------------------------------------------------

    private void TryShell(Action action, string failureMessage)
    {
        try
        {
            action();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.Warning("Shell action failed ({ErrorType})", ex.GetType().Name);
            InfoMessage = failureMessage;
        }
    }

    private void SaveSettings()
    {
        try { _settingsStore.Save(_settings); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.Warning("Settings could not be saved ({ErrorType})", ex.GetType().Name);
        }
    }

    /// <summary>Like <see cref="Progress{T}"/> but without capturing a context (we post to the UI ourselves).</summary>
    private sealed class CallbackProgress<T>(Action<T> handler) : IProgress<T>
    {
        public void Report(T value) => handler(value);
    }
}
