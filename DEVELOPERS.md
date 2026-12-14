# Word Optimization – developer notes

User documentation (Hungarian): [README.md](README.md).

Starts every employee report of a SAP "Időkimutatási lista" RTF export on a new page, and saves it as RTF, PDF or both.
Uses the locally installed Microsoft Word (COM automation). All processing is local.

## How a report is recognized

A report starts at a paragraph beginning with **"Időkimutatási lista"** that is followed, within the next
`HeaderSearchDepth` non-blank paragraphs, by **"Dolgozó : <8 digits>"**. Matching is done on a normalized copy of
the text (no accents, lower case, single spaces), so whitespace and encoding differences (ő / õ / decomposed
accents, non-breaking spaces, tabs) do not matter. The document text itself is never changed.

* "Dolgozó" on its own never starts a report.
* A repeated header with the same employee and "Oldal" > 1 is an SAP continuation page, not a new report.
* A title without a valid 8-digit employee number stops the run: nothing is changed or saved.

## Structure of the SAP export (checked against a real sample)

The whole document is **one Word table**: every line is a row (an empty narrow cell + a text cell), each report
starts with an "Időkimutatási lista" row, and reports are separated by a tiny spacer row. There are no ordinary
paragraphs and no page breaks. Because the title is in the middle of a table, the table is **split** right above
each title row (what Word does for Ctrl+Enter in a table); no break character is ever placed inside a cell.

To stay fast, the Word adapter does not read all (~10 000) cell paragraphs: Word's Find locates the titles and
only their surroundings are read (a few hundred paragraphs). A plain text search over the whole document must
find the same number of titles, otherwise the run stops.

## How the page break is added (`Optimization:PageBreakMode`)

* `ParagraphFormatting` (default): sets Word's "Page break before" on the title row (or paragraph). No break
  characters are added, and no blank page appears when a report already happens to start at the top of a page.
  When the table is split, the separating paragraph Word creates is made 1 pt high so it never causes a page.
* `ManualBreak`: a manual page break (like Ctrl+Enter), placed in the separating paragraph or before the table,
  never inside a cell.

The first report is left alone, existing breaks are detected (processing twice adds nothing), and after the change
the document is re-read and re-checked before anything is saved. Reports may span several pages
(`WarnWhenReportSpansMultiplePages` turns that into a warning).

## Architecture (Onion, one project)

```
Common/          AppConstants, Guard, WordOptimizationException (base of all user-facing errors)
Domain/          Documents (ReportDocument, DocumentParagraph, DocumentTable, TextRange)
                 Text (TextNormalizer)
                 Reports (ReportHeaderRecognizer, EmployeeReportLocator, EmployeeReport, EmployeeId)
                 Pagination (PaginationPlanner -> PaginationPlan of PageBreakActions)   <- the business rule
                 Layout (LayoutCheck hierarchy, LayoutVerifier)                         <- post-pagination checks
                 Export (OutputTarget hierarchy, OutputTargets factory)
                 Reports also: ReportPeriod, ReportPeriodReader (the "Kiértékelé" period in the header)
Application/     OptimizeDocumentUseCase (progress, cancellation, temp-then-rename export),
                 ports (IDocumentEngine, IDocumentSession, IFileSystem, IAppLogger<T>, IUserSettingsStore),
                 DTOs, options, InputFileValidator, OutputFileNamer, Settings (UserSettings, RunHistory)
Infrastructure/  Word (COM adapter + exporters), FileSystem, Logging (Serilog + redaction), Threading (STA),
                 Settings (JSON in %LOCALAPPDATA%), Configuration (appsettings.json),
                 UI (WPF + MVVM: MainViewModel, ErrorTranslator, DiagnosticReport, shell service),
                 Tests (xUnit, separate WordOptimization.Tests project)
Program.cs       composition root
```

Dependencies only point inward. Word is just one implementation of `IDocumentEngine`.

## Build, test, publish (Windows)

Open `WordOptimization.sln` in Visual Studio, or from the command line:

    dotnet build WordOptimization.sln
    dotnet test Infrastructure/Tests          (the two Word integration tests run only where Word is installed)
    dotnet run --project WordOptimization.csproj
    dotnet publish WordOptimization.csproj -c Release -r win-x64

The project file has to be named in `dotnet publish`/`run`, because the folder also contains the solution.
Tests are a separate project (`Infrastructure/Tests/WordOptimization.Tests.csproj`), so the app never
references test packages and the exe contains no test code.

The Release publish gives one self-contained `WordOptimization.exe` (plus `appsettings.json`) in
`bin/Release/net8.0-windows/win-x64/publish/`. No .NET installation or admin rights are needed on the target PC.

`appsettings.json` is optional: without it the built-in defaults and the constants in `Common/AppConstants.cs` apply.

## Automatic build (GitHub Actions)

`.github/workflows/build.yml` runs the tests and publishes the exe on `windows-latest` on every push to `main`
(download it under Actions → the run → Artifacts). To make a release: bump `<Version>` in `WordOptimization.csproj`,
commit, then push a matching tag (`git tag v1.2.0`, `git push origin v1.2.0`). The workflow then creates the
GitHub Release with `WordOptimization-<version>-win-x64.exe` and `.zip` (exe + `appsettings.json`).
The Word integration tests are skipped there (no Word on the build server).

## Before distributing

`AppConstants.SupportContact` is filled in. Fill in `AppConstants.HelpUrl` (or `Ui:SupportContact` / `Ui:HelpUrl` in
`appsettings.json`). `HelpUrl` should point to the README (e.g. on the intranet); if it is empty or the PC is
offline, the "?" button shows the built-in Hungarian help (`Infrastructure/UI/HelpText.cs`).

## Output files

`<original name>_szeparalt.rtf` / `.pdf` next to the original (e.g. `Oktober.rtf` → `Oktober_szeparalt.pdf`);
a name already ending in `_szeparalt` is not doubled. Existing files are never overwritten: `… (2)`, `… (3)`;
RTF and PDF always get the same number. Word saves to `<name>.~wo-xxxxxxxx.<ext>` first; the files are renamed
only after everything succeeded (and Word has closed the document). On error or "Mégse" the temporary files are
deleted. Output names are never logged (they contain the input name).

### Managers' file

The reports of the managers listed in `Application/Options/Managers.cs` (SAP employee numbers only) go to a
separate `<original name>_vezetok_szeparalt.rtf/.pdf` (same format(s), same "(n)" number as the main file); the main
file no longer contains them. The use case makes the main file from the opened document after deleting the managers'
reports (`IDocumentSession.RemoveReports`, planned by `Domain/Reports/ReportRemoval`), then opens the original a
second time and keeps only the managers. A removed report reaches from its title row to the next report's title row
(or the document end); in Word, table parts are deleted as whole rows (`Rows.Delete`). After the deletion the
structure is read again and must contain exactly the kept employee numbers in the same order, otherwise nothing is
saved. No managers in the file: one file as before. Only managers: only the managers' file. Logs contain counts only.
To change the list, edit `Managers.cs` and publish a new version.

The evaluation period ("Kiértékelé" in the header, fallback: previous calendar month) is still read, for the
"Előző hónap: N dolgozó" comparison.

Several files can be selected or dropped at once; they are processed one after the other. A failing file does not
stop the others; "Mégse" stops the batch and keeps the files already finished.

## Privacy

Logs: `%LOCALAPPDATA%\WordOptimization\Logs`. They contain steps, timings and counts only. `AppLogger` redacts every argument (`PersonalDataRedactor`: 8+ digit numbers, document file names
and paths, the Windows user name) and never hands an exception to Serilog: `SafeExceptionText` writes the type,
the HResult (split as `0x8013-1509`, so no 8-digit number appears) and redacted messages; messages of our own
exceptions (which may contain an employee number) are left out. The "Részletek az IT-nak" text uses the same.
Settings (`%LOCALAPPDATA%\WordOptimization\settings.json`): last output format, last folder, whether the shortcut
question was asked, and per month only the number of employees.
