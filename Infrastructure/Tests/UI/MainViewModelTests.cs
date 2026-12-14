using System.Text.RegularExpressions;
using WordOptimization.Application.Abstractions;
using WordOptimization.Application.Options;
using WordOptimization.Application.Settings;
using WordOptimization.Domain.Export;
using WordOptimization.Domain.Reports;
using WordOptimization.Infrastructure.Tests.Application;
using WordOptimization.Infrastructure.Tests.Fakes;
using WordOptimization.Infrastructure.Threading;
using WordOptimization.Infrastructure.UI;
using WordOptimization.Infrastructure.UI.Errors;
using WordOptimization.Infrastructure.UI.Services;
using Xunit;
using OptionsFactory = Microsoft.Extensions.Options.Options;

namespace WordOptimization.Infrastructure.Tests.UI;

public sealed class MainViewModelTests : IDisposable
{
    // The view model checks that a dropped file exists, so this one is real (and empty).
    private readonly string _folder = Directory.CreateTempSubdirectory("wo-vm").FullName;
    private readonly string _input;
    private readonly FakeFileSystem _fileSystem = new();
    private readonly FakeDialogs _dialogs = new();
    private readonly FakeShell _shell = new();
    private readonly InMemorySettingsStore _store = new();
    private readonly LogCapture _log = new();
    private readonly UiOptions _ui = new();
    private FakeDocument _document = OptimizeDocumentUseCaseTests.ThreeReports();
    private Action<OutputTarget>? _beforeExport;
    private ManagerRoster? _managers;
    private MainViewModel? _viewModel;

    public MainViewModelTests()
    {
        _input = Path.Combine(_folder, "lista.rtf");
        File.WriteAllText(_input, "");
        _fileSystem.WithFile(_input, @"{\rtf1}");
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private MainViewModel Create(string? startupFile = null)
    {
        var engine = new FakeDocumentEngine(_document, _fileSystem) { BeforeExport = t => _beforeExport?.Invoke(t) };
        var useCase = _managers is null
            ? OptimizeDocumentUseCaseTests.Create(_fileSystem, new OptimizationOptions(), new FixedTimeProvider(2026, 12, 5), engine)
            : ManagerSeparationTests.Create(_fileSystem, engine, _managers);
        _viewModel = new MainViewModel(useCase, _store, _dialogs, _shell, new InlineRunner(), new ErrorTranslator(),
            OptionsFactory.Create(_ui), new StartupOptions(startupFile is null ? [] : [startupFile]), new FixedTimeProvider(2026, 12, 5), _log.For<MainViewModel>());
        _viewModel.Initialize();
        return _viewModel;
    }

    private IEnumerable<string> OutputFiles => _fileSystem.Files.Where(f => !f.Equals(_input, StringComparison.OrdinalIgnoreCase));

    // ---- start-up --------------------------------------------------------------------------------

    [Fact]
    public void Desktop_shortcut_is_offered_only_on_first_launch()
    {
        _dialogs.ConfirmAnswer = true;
        Create();
        Create();

        Assert.Equal(1, _dialogs.ConfirmCount);
        Assert.Equal(1, _shell.ShortcutsCreated);
    }

    [Fact]
    public void Declining_the_shortcut_is_remembered_too()
    {
        Create();
        Create();

        Assert.Equal(1, _dialogs.ConfirmCount);
        Assert.Equal(0, _shell.ShortcutsCreated);
    }

    [Fact]
    public void File_dropped_on_the_exe_icon_is_selected()
    {
        var vm = Create(startupFile: _input);

        Assert.True(vm.HasFile);
        Assert.Equal("lista.rtf", vm.SelectedFileName);
        Assert.True(vm.StartCommand.CanExecute(null));
    }

    [Fact]
    public void Last_output_choice_and_folder_are_remembered()
    {
        var vm = Create();
        vm.LoadFiles([_input]);
        vm.SelectedFormat = ExportFormat.Both;

        var next = Create();

        Assert.Equal(ExportFormat.Both, next.SelectedFormat);
        Assert.True(next.IsBoth);
        Assert.Equal(_folder, _store.Settings.LastFolder);
    }

    // ---- file selection --------------------------------------------------------------------------

    [Fact]
    public void Non_rtf_file_gets_a_friendly_message_and_nothing_happens()
    {
        string docx = Path.Combine(_folder, "level.docx");
        File.WriteAllText(docx, "");
        var vm = Create();
        vm.LoadFiles([_input]);

        vm.LoadFiles([docx]);

        Assert.Equal(_input, vm.SelectedFilePath);    // previous choice kept
        Assert.Contains("nem RTF", vm.InfoMessage);
        Assert.Equal(AppScreen.Main, vm.Screen);
    }

    [Fact]
    public void Browse_starts_in_the_last_folder()
    {
        _store.Settings.LastFolder = _folder;
        _dialogs.FilesToPick = [_input];
        var vm = Create();

        vm.BrowseCommand.Execute(null);

        Assert.Equal(_folder, _dialogs.LastInitialFolder);
        Assert.Equal(_input, vm.SelectedFilePath);
    }

    [Fact]
    public void Start_needs_a_file() => Assert.False(Create().StartCommand.CanExecute(null));

    // ---- run ---------------------------------------------------------------------------------------

    [Fact]
    public async Task Successful_run_shows_the_result()
    {
        RunHistory.Record(_store.Settings, new ReportPeriod(2026, 10), 2);
        var vm = Create(_input);
        vm.SelectedFormat = ExportFormat.Both;

        await vm.StartCommand.ExecuteAsync(null);

        Assert.Equal(AppScreen.Result, vm.Screen);
        Assert.Equal("✔ Kész: 3 dolgozó, mindegyik külön oldalon.", vm.ResultHeadline);
        Assert.Equal("Előző hónap (2026-10): 2 dolgozó", vm.ResultComparison);
        Assert.Equal(["lista_szeparalt.rtf", "lista_szeparalt.pdf"], vm.ResultFiles);
        Assert.Equal(3, RunHistory.CountFor(_store.Settings, new ReportPeriod(2026, 11)));
        Assert.Equal(100, vm.ProgressPercent);
    }

    [Fact]
    public async Task Managers_file_is_shown_and_printed_too()
    {
        _document = ManagerSeparationTests.Document(true, "10000001", "90000002", "10000003");
        _managers = new ManagerRoster("90000002");
        var progress = new List<string>();
        var vm = Create(_input);
        vm.SelectedFormat = ExportFormat.Both;
        vm.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(vm.ProgressText)) progress.Add(vm.ProgressText); };

        await vm.StartCommand.ExecuteAsync(null);

        Assert.Equal("✔ Kész: 2 dolgozó + 1 vezető külön fájlban, mindegyik külön oldalon.", vm.ResultHeadline);
        Assert.Equal(["lista_szeparalt.rtf", "lista_szeparalt.pdf", "lista_vezetok_szeparalt.rtf", "lista_vezetok_szeparalt.pdf"], vm.ResultFiles);
        Assert.Contains("Vezetők külön választása…", progress);
        Assert.Contains("Vezetők fájlja: PDF mentése…", progress);
        Assert.Equal(3, RunHistory.CountFor(_store.Settings, new ReportPeriod(2026, 11)));

        vm.PrintCommand.Execute(null);
        Assert.Equal(
            ["print:" + Path.Combine(_folder, "lista_szeparalt.pdf"), "print:" + Path.Combine(_folder, "lista_vezetok_szeparalt.pdf")],
            _shell.Calls.Where(c => c.StartsWith("print:")));
    }

    [Fact]
    public async Task Result_buttons_prefer_the_pdf()
    {
        var vm = Create(_input);
        vm.SelectedFormat = ExportFormat.Both;
        await vm.StartCommand.ExecuteAsync(null);

        vm.OpenFileCommand.Execute(null);
        vm.OpenFolderCommand.Execute(null);
        vm.PrintCommand.Execute(null);

        Assert.All(_shell.Calls, c => Assert.EndsWith("lista_szeparalt.pdf", c));
        Assert.Equal(["open:", "folder:", "print:"], _shell.Calls.Select(c => c[..(c.IndexOf(':') + 1)]));
    }

    [Fact]
    public async Task Period_fallback_is_not_stored_in_history()
    {
        _document = OptimizeDocumentUseCaseTests.ThreeReports(period: null);
        var vm = Create(_input);

        await vm.StartCommand.ExecuteAsync(null);

        Assert.Equal(AppScreen.Result, vm.Screen);
        Assert.Null(vm.ResultNote);
        Assert.Empty(_store.Settings.History);
    }

    [Fact]
    public async Task Cancel_returns_to_the_start_screen_and_leaves_no_files()
    {
        var vm = Create(_input);
        vm.SelectedFormat = ExportFormat.Both;
        _beforeExport = _ => vm.CancelCommand.Execute(null);   // user presses "Mégse" while saving

        await vm.StartCommand.ExecuteAsync(null);

        Assert.Equal(AppScreen.Main, vm.Screen);
        Assert.Equal("Megszakítva. Nem jött létre új fájl.", vm.InfoMessage);
        Assert.Empty(OutputFiles);
    }

    [Fact]
    public async Task Closing_the_window_while_working_cancels_first()
    {
        var vm = Create(_input);
        bool closed = false;
        vm.CloseRequested += (_, _) => closed = true;
        _beforeExport = _ => Assert.False(vm.TryClose());

        await vm.StartCommand.ExecuteAsync(null);

        Assert.True(closed);
        Assert.Empty(OutputFiles);
    }

    [Fact]
    public async Task Failure_shows_a_friendly_error_with_safe_details()
    {
        _document = new SapDocumentBuilder().Paragraph("Valami egészen más dokumentum 12345678").Build();
        var vm = Create(_input);

        await vm.StartCommand.ExecuteAsync(null);

        Assert.Equal(AppScreen.Error, vm.Screen);
        Assert.Equal("Ez nem úgy néz ki, mint az SAP időkimutatási lista. Biztosan jó fájlt választottál?", vm.ErrorMessage);
        Assert.False(vm.CanRetry);
        Assert.False(vm.ShowErrorDetails);
        Assert.Contains("NoReportsFoundException", vm.ErrorDetails);
        Assert.DoesNotContain(" at ", vm.ErrorMessage);
        Assert.DoesNotMatch(@"\d{8}", vm.ErrorDetails);

        vm.ToggleDetailsCommand.Execute(null);
        vm.CopyDetailsCommand.Execute(null);
        Assert.True(vm.ShowErrorDetails);
        Assert.Equal(vm.ErrorDetails, _dialogs.Clipboard);
    }

    [Fact]
    public async Task File_open_in_word_can_be_retried()
    {
        _fileSystem.OpenElsewhere(_input);
        var vm = Create(_input);
        await vm.StartCommand.ExecuteAsync(null);

        Assert.Equal("A fájl nyitva van a Wordben. Zárd be, majd kattints az Újra gombra.", vm.ErrorMessage);
        Assert.True(vm.RetryCommand.CanExecute(null));
    }

    [Fact]
    public async Task Error_log_contains_no_employee_numbers_or_file_names()
    {
        string named = Path.Combine(_folder, "Kovacs_Anna_12345678.rtf");
        File.WriteAllText(named, "");
        _fileSystem.WithFile(named, @"{\rtf1}");
        _beforeExport = t => throw new IOException($"Cannot write {t.FilePath} for 12345678 (Kovacs_Anna_12345678.rtf)");
        var vm = Create(named);

        await vm.StartCommand.ExecuteAsync(null);

        Assert.Equal(AppScreen.Error, vm.Screen);
        Assert.Contains("Optimization failed", _log.All);
        Assert.DoesNotMatch(@"\d{8}", _log.All);
        Assert.DoesNotContain("Kovacs", _log.All);
        Assert.DoesNotMatch(@"\d{8}", vm.ErrorDetails);
    }

    // ---- several files ---------------------------------------------------------------------------

    private string[] CreateInputs(params string[] names)
    {
        var paths = names.Select(n => Path.Combine(_folder, n)).ToArray();
        foreach (string path in paths)
        {
            File.WriteAllText(path, "");
            _fileSystem.WithFile(path, @"{\rtf1}");
        }
        return paths;
    }

    [Fact]
    public void Several_dropped_files_are_all_selected_and_non_rtf_ones_skipped()
    {
        string[] inputs = CreateInputs("a.rtf", "b.rtf");
        string docx = Path.Combine(_folder, "level.docx");
        File.WriteAllText(docx, "");
        var vm = Create();

        vm.LoadFiles([inputs[0], docx, inputs[1], inputs[0]]);

        Assert.Equal(inputs, vm.SelectedFiles);
        Assert.StartsWith("2 fájl kiválasztva", vm.SelectedFileName);
        Assert.StartsWith("1 fájl kimaradt", vm.InfoMessage);
        Assert.True(vm.StartCommand.CanExecute(null));
    }

    [Fact]
    public async Task Several_files_are_processed_one_after_the_other()
    {
        string[] inputs = CreateInputs("a.rtf", "b.rtf", "c.rtf");
        var vm = Create();
        vm.LoadFiles(inputs);
        vm.SelectedFormat = ExportFormat.Both;
        var progress = new List<string>();
        vm.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(MainViewModel.ProgressText)) progress.Add(vm.ProgressText); };

        await vm.StartCommand.ExecuteAsync(null);

        Assert.Equal(AppScreen.Result, vm.Screen);
        Assert.Equal("✔ Kész: 3 fájl, összesen 9 dolgozó, mindegyik külön oldalon.", vm.ResultHeadline);
        Assert.Equal(
            ["✔ a_szeparalt.rtf, a_szeparalt.pdf (3 dolgozó)", "✔ b_szeparalt.rtf, b_szeparalt.pdf (3 dolgozó)", "✔ c_szeparalt.rtf, c_szeparalt.pdf (3 dolgozó)"],
            vm.ResultFiles);
        Assert.Equal(6, OutputFiles.Count(f => f.Contains("_szeparalt")));
        Assert.Contains(progress, p => p.StartsWith("3. fájl a 3-ból:"));
        Assert.False(vm.IsSingleResult);
        Assert.False(vm.HasResultErrors);

        vm.PrintCommand.Execute(null);
        Assert.Equal(3, _shell.Calls.Count(c => c.StartsWith("print:") && c.EndsWith("_szeparalt.pdf")));
    }

    [Fact]
    public async Task A_failing_file_does_not_stop_the_others_and_can_be_retried()
    {
        string[] inputs = CreateInputs("a.rtf", "b.rtf", "c.rtf");
        _fileSystem.OpenElsewhere(inputs[1]);
        var vm = Create();
        vm.LoadFiles(inputs);

        await vm.StartCommand.ExecuteAsync(null);

        Assert.Equal(AppScreen.Result, vm.Screen);
        Assert.Equal("2 / 3 fájl készült el.", vm.ResultHeadline);
        Assert.Equal("✖ b.rtf: A fájl nyitva van a Wordben. Zárd be, majd kattints az Újra gombra.", vm.ResultFiles[1]);
        Assert.True(vm.HasResultErrors);
        Assert.Contains("--- 2. fájl ---", vm.ErrorDetails);
        Assert.DoesNotMatch(@"\d{8}", vm.ErrorDetails);
        Assert.DoesNotMatch(@"\d{8}", _log.All);
        Assert.Contains("file 2 of 3", _log.All);

        // The user closes it in Word and retries only the failed file.
        Assert.True(vm.RetryFailedCommand.CanExecute(null));
        _fileSystem.CloseElsewhere(inputs[1]);
        await vm.RetryFailedCommand.ExecuteAsync(null);

        Assert.Equal(AppScreen.Result, vm.Screen);
        Assert.Equal(["b_szeparalt.rtf"], vm.ResultFiles);
        Assert.False(vm.HasResultErrors);
    }

    [Fact]
    public async Task Cancelling_a_batch_keeps_the_finished_files()
    {
        string[] inputs = CreateInputs("a.rtf", "b.rtf", "c.rtf");
        var vm = Create();
        vm.LoadFiles(inputs);
        _beforeExport = t => { if (Path.GetFileName(t.FilePath).StartsWith("b_")) vm.CancelCommand.Execute(null); };

        await vm.StartCommand.ExecuteAsync(null);

        Assert.Equal(AppScreen.Result, vm.Screen);
        Assert.Equal("1 / 3 fájl készült el.", vm.ResultHeadline);
        Assert.Equal(["✔ a_szeparalt.rtf (3 dolgozó)", "– b.rtf: nem készült el (megszakítva)", "– c.rtf: nem készült el (megszakítva)"], vm.ResultFiles);
        Assert.Contains("Megszakítva", vm.ResultNote);
        Assert.Equal(["a_szeparalt.rtf"], OutputFiles.Where(f => f.Contains("_szeparalt")).Select(Path.GetFileName));
    }

    // ---- help ----------------------------------------------------------------------------------------

    [Fact]
    public void Help_falls_back_to_built_in_text_when_offline()
    {
        _ui.HelpUrl = "https://example.invalid/readme";
        _shell.NetworkAvailable = false;

        Create().HelpCommand.Execute(null);

        Assert.Empty(_shell.Urls);
        Assert.Contains("Használat", _dialogs.HelpShown);
    }

    [Fact]
    public void Help_opens_the_online_readme_when_possible()
    {
        _ui.HelpUrl = "https://example.invalid/readme";

        Create().HelpCommand.Execute(null);

        Assert.Equal(["https://example.invalid/readme"], _shell.Urls);
        Assert.Null(_dialogs.HelpShown);
    }

    [Fact]
    public void Support_contact_comes_from_configuration()
    {
        _ui.SupportContact = "Kapcsolat: Teszt Elek, 1234";
        Assert.Equal("Kapcsolat: Teszt Elek, 1234", Create().SupportContact);
        Assert.StartsWith("Verzió ", _viewModel!.VersionText);
    }

    // ---- fakes -------------------------------------------------------------------------------------

    private sealed class InlineRunner : IBackgroundWorkRunner
    {
        public Task<T> RunAsync<T>(Func<T> work)
        {
            try { return Task.FromResult(work()); }
            catch (OperationCanceledException ex) { return Task.FromCanceled<T>(ex.CancellationToken.IsCancellationRequested ? ex.CancellationToken : new CancellationToken(true)); }
            catch (Exception ex) { return Task.FromException<T>(ex); }
        }
    }

    private sealed class InMemorySettingsStore : IUserSettingsStore
    {
        public UserSettings Settings { get; private set; } = new();
        public UserSettings Load() => Settings;
        public void Save(UserSettings settings) => Settings = settings;
    }

    private sealed class FakeDialogs : IDialogService
    {
        public bool ConfirmAnswer { get; set; }
        public int ConfirmCount { get; private set; }
        public IReadOnlyList<string> FilesToPick { get; set; } = [];
        public string? LastInitialFolder { get; private set; }
        public string? HelpShown { get; private set; }
        public string? Clipboard { get; private set; }

        public IReadOnlyList<string> PickInputFiles(string? initialFolder) { LastInitialFolder = initialFolder; return FilesToPick; }
        public bool Confirm(string message) { ConfirmCount++; return ConfirmAnswer; }
        public void ShowHelp(string text) => HelpShown = text;
        public void ShowError(string message) { }
        public bool CopyToClipboard(string text) { Clipboard = text; return true; }
    }

    private sealed class FakeShell : IShellService
    {
        public List<string> Calls { get; } = [];
        public List<string> Urls { get; } = [];
        public int ShortcutsCreated { get; private set; }
        public bool NetworkAvailable { get; set; } = true;

        public void OpenFile(string path) => Calls.Add("open:" + path);
        public void ShowInFolder(string path) => Calls.Add("folder:" + path);
        public void Print(string path) => Calls.Add("print:" + path);
        public bool TryOpenUrl(string url) { Urls.Add(url); return true; }
        public bool IsNetworkAvailable() => NetworkAvailable;
        public void CreateDesktopShortcut() => ShortcutsCreated++;
    }
}
