using Microsoft.Extensions.Options;
using WordOptimization.Application.Abstractions;
using WordOptimization.Application.Dtos;
using WordOptimization.Application.Exceptions;
using WordOptimization.Application.Options;
using WordOptimization.Application.Services;
using WordOptimization.Domain.Documents;
using WordOptimization.Domain.Export;
using WordOptimization.Domain.Layout;
using WordOptimization.Domain.Pagination;
using WordOptimization.Domain.Reports;

namespace WordOptimization.Application.UseCases;

/// <summary>
/// The single use case: "start every employee report on a new page and save next to the original".
/// It orchestrates; the rules live in the Domain, the Word specifics in Infrastructure.
/// </summary>
/// <remarks>
/// The managers' reports (<see cref="ManagerRoster"/>) are saved in a separate file: the main file is made
/// from the original without them, the managers' file from a second, fresh copy of the original with only them.
/// Output files (named after the input: "X.rtf" → "X_szeparalt.rtf/.pdf") are first written under temporary names and only renamed to their final names
/// once everything succeeded (after Word has closed the document). On any failure or cancellation
/// the temporary files are deleted, so no half-written output is ever left behind.
/// Logs contain counts and steps only: never input file names (they may
/// contain a person's name), employee numbers or document text.
/// </remarks>
public sealed class OptimizeDocumentUseCase(
    InputFileValidator inputValidator,
    IDocumentEngine documentEngine,
    PaginationPlanner paginationPlanner,
    LayoutVerifier layoutVerifier,
    ReportPeriodReader periodReader,
    OutputFileNamer fileNamer,
    IFileSystem fileSystem,
    TimeProvider timeProvider,
    IOptions<OptimizationOptions> options,
    IAppLogger<OptimizeDocumentUseCase> logger,
    ManagerRoster? managers = null)
{
    private readonly ManagerRoster _managers = managers ?? ManagerRoster.Empty;

    /// <summary>The work done for one output file (everyone, everyone but the managers, or the managers).</summary>
    private sealed record PartResult(
        OutputPart Part,
        PaginationPlan Plan,
        PaginationPlan Final,
        IReadOnlyList<ReportPageSpan> Spans,
        IReadOnlyList<LayoutWarning> Warnings);

    /// <remarks>
    /// Synchronous on purpose: the document engine may need to run on a dedicated STA thread.
    /// Cancellation is checked between steps; a running Word call (e.g. the PDF export) finishes first.
    /// </remarks>
    public OptimizeDocumentResponse Execute(
        OptimizeDocumentRequest request,
        IProgress<OptimizationProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        OptimizationOptions settings = options.Value;
        // Timing of every step goes to the log, so a slow PC shows where the time is spent
        // (opening the file in Word, finding the reports, inserting the breaks, saving the PDF, …).
        var total = System.Diagnostics.Stopwatch.StartNew();
        OptimizationStep? previousStep = null;
        long previousAt = 0;
        void Report(OptimizationStep step, int percent, int? employees = null, OutputPart part = OutputPart.Main)
        {
            long now = total.ElapsedMilliseconds;
            if (previousStep is { } done && done != step)
                logger.Information("Step {Step} took {Milliseconds} ms", done, now - previousAt);
            if (previousStep != step) { previousStep = step; previousAt = now; }
            if (step == OptimizationStep.Finishing && percent == 100)
                logger.Information("Finished in {Milliseconds} ms", now);
            progress?.Report(new OptimizationProgress(step, percent, employees, part));
        }

        Report(OptimizationStep.CheckingFile, 0);
        inputValidator.Validate(request.InputPath);
        cancellationToken.ThrowIfCancellationRequested();

        logger.Information("Optimization started (format {Format}, mode {Mode})", request.Format, settings.PageBreakMode);

        var staged = new List<(OutputTarget Temporary, OutputTarget Final)>();
        var moved = new List<string>();
        try
        {
            var results = new List<PartResult>();
            ReportPeriod? periodFromDocument;
            IReadOnlyList<OutputPart> parts;
            IReadOnlyDictionary<OutputPart, IReadOnlyList<OutputTarget>> targets;

            Report(OptimizationStep.OpeningFile, 5);
            using (IDocumentSession session = documentEngine.Open(request.InputPath))
            {
                cancellationToken.ThrowIfCancellationRequested();

                // 1. Recognize and plan. Any unexpected structure throws here, before anything is changed.
                Report(OptimizationStep.FindingEmployees, 15);
                ReportDocument document = session.ReadStructure();
                PaginationPlan plan = paginationPlanner.Plan(document, settings.PageBreakMode);
                periodFromDocument = periodReader.Read(document, plan.Reports);
                int managerCount = plan.Reports.Count(_managers.IsManager);
                logger.Information("{Reports} reports, {Insert} page breaks to add, {Existing} already present, period found: {PeriodFound}",
                    plan.Reports.Count, plan.Actions.Count, plan.AlreadyPresentCount, periodFromDocument.HasValue);
                if (managerCount > 0)
                    logger.Information("{Managers} manager report(s) go to a separate file", managerCount);   // a count only
                Report(OptimizationStep.EmployeesFound, 30, plan.Reports.Count);
                cancellationToken.ThrowIfCancellationRequested();

                parts = managerCount == 0 ? [OutputPart.Main]
                    : managerCount == plan.Reports.Count ? [OutputPart.Managers]
                    : [OutputPart.Main, OutputPart.Managers];
                targets = fileNamer.Resolve(request.InputPath, request.Format, parts);
                EnsureOriginalIsNotOverwritten(request.InputPath, targets.Values.SelectMany(t => t));

                results.Add(MakePart(session, document, plan, parts[0], 0));
            } // Word closes the document here and releases the RTF it has just saved.

            // The managers' file is made from a fresh copy of the original (the first one no longer has them).
            for (int index = 1; index < parts.Count; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Report(OptimizationStep.OpeningFile, Overall(index, 5), part: parts[index]);
                using IDocumentSession session = documentEngine.Open(request.InputPath);
                Report(OptimizationStep.FindingEmployees, Overall(index, 15), part: parts[index]);
                ReportDocument document = session.ReadStructure();
                PaginationPlan plan = paginationPlanner.Plan(document, settings.PageBreakMode);
                results.Add(MakePart(session, document, plan, parts[index], index));
            }

            // 6. Everything succeeded: give the files their final names (no overwrite).
            Report(OptimizationStep.Finishing, 95);
            foreach ((OutputTarget temporary, OutputTarget target) in staged)
            {
                fileSystem.MoveFile(temporary.FilePath, target.FilePath);
                moved.Add(target.FilePath);
            }
            logger.Information("Saved {Count} file(s)", moved.Count);   // names follow the input file: never logged
            Report(OptimizationStep.Finishing, 100);

            PartResult? main = results.FirstOrDefault(r => r.Part == OutputPart.Main);
            PartResult? managerPart = results.FirstOrDefault(r => r.Part == OutputPart.Managers);
            return new OptimizeDocumentResponse(
                main?.Final.Reports.Count ?? 0,
                results.Sum(r => r.Plan.Actions.Count),
                results.Sum(r => r.Plan.AlreadyPresentCount),
                results.Sum(r => r.Spans.Count(s => s.PageCount > 1)),
                moved,
                results.SelectMany(r => r.Warnings.Select(w => r.Part == OutputPart.Managers ? "Vezetők fájlja: " + w.Message : w.Message)).ToList())
            {
                Period = periodFromDocument ?? ReportPeriod.PreviousMonthOf(DateOnly.FromDateTime(timeProvider.GetLocalNow().DateTime)),
                PeriodFromDocument = periodFromDocument.HasValue,
                ManagerReportCount = managerPart?.Final.Reports.Count ?? 0,
                ReportsToReview = ReviewNumbers(main),
                ManagerReportsToReview = ReviewNumbers(managerPart)
            };

            // Progress of the parts: with a managers' file the first part takes 30–60 %, the second 60–95 %.
            int Overall(int index, int percent) =>
                parts.Count == 1 ? percent
                : index == 0 ? 30 + Math.Max(0, percent - 30) * 30 / 65
                : 60 + percent * 35 / 95;

            PartResult MakePart(IDocumentSession session, ReportDocument document, PaginationPlan plan, OutputPart part, int index)
            {
                // Separate the managers: delete the reports that belong to the other file, then check what is left.
                if (parts.Count > 1 || part == OutputPart.Managers)
                {
                    ReportRemoval removal = ReportRemoval.Plan(document, plan.Reports,
                        part == OutputPart.Managers ? _managers.IsManager : r => !_managers.IsManager(r));
                    if (removal.HasChanges)
                    {
                        Report(OptimizationStep.SeparatingManagers, Overall(index, 35), removal.Kept.Count, part);
                        session.RemoveReports(removal);
                        plan = paginationPlanner.Plan(session.ReadStructure(), settings.PageBreakMode);
                        EnsureOnlyKeptReportsRemain(removal, plan);
                    }
                    cancellationToken.ThrowIfCancellationRequested();
                }

                // 2. Apply, then 3. re-read and re-plan: a correct result needs no further changes.
                PaginationPlan final = plan;
                if (plan.HasChanges)
                {
                    Report(OptimizationStep.InsertingPageBreaks, Overall(index, 40), plan.Reports.Count, part);
                    session.ApplyPageBreaks(plan);
                    final = paginationPlanner.Plan(session.ReadStructure(), settings.PageBreakMode);
                    EnsureResultIsComplete(plan, final);
                }
                cancellationToken.ThrowIfCancellationRequested();

                // 4. Check the real pagination.
                Report(OptimizationStep.Verifying, Overall(index, 60), final.Reports.Count, part);
                IReadOnlyList<ReportPageSpan> spans = ReadPageSpans(session, final.Reports);
                IReadOnlyList<LayoutWarning> warnings = layoutVerifier.Verify(spans);
                foreach (LayoutWarning warning in warnings)
                    logger.Warning("Layout warning for report {ReportNumber} ({Part})", warning.ReportNumber, part); // no personal data in logs

                if (warnings.Count > 0 && settings.AbortOnLayoutWarnings)
                    throw new LayoutVerificationException(warnings);
                cancellationToken.ThrowIfCancellationRequested();

                // 5. Save under temporary names next to the original.
                IReadOnlyList<OutputTarget> partTargets = targets[part];
                int percent = 70;
                foreach (OutputTarget target in partTargets)
                {
                    Report(target is PdfOutputTarget ? OptimizationStep.SavingPdf : OptimizationStep.SavingRtf, Overall(index, percent), part: part);
                    OutputTarget temporary = target.WithPath(TemporaryPath(target.FilePath));
                    staged.Add((temporary, target));      // registered first: a half-written file is cleaned up too
                    session.Export(temporary);
                    percent += 20 / partTargets.Count;
                    cancellationToken.ThrowIfCancellationRequested();
                }

                return new PartResult(part, plan, final, spans, warnings);
            }
        }
        catch
        {
            // Leave nothing behind: temporary files, and final files of this run if a later rename failed.
            foreach ((OutputTarget temporary, _) in staged)
                TryDelete(temporary.FilePath);
            foreach (string path in moved)
                TryDelete(path);
            throw;
        }
    }

    private static IReadOnlyList<int> ReviewNumbers(PartResult? part) =>
        part?.Warnings.Select(w => w.ReportNumber).Distinct().Order().ToList() ?? [];

    private static void EnsureOnlyKeptReportsRemain(ReportRemoval removal, PaginationPlan after)
    {
        bool same = after.Reports.Count == removal.Kept.Count
            && after.Reports.Select(r => r.EmployeeId).SequenceEqual(removal.Kept.Select(r => r.EmployeeId));
        if (!same)   // counts only: employee numbers never go into messages
            throw new OptimizationVerificationException(
                $"{removal.Kept.Count} reports should remain after separating the managers, but {after.Reports.Count} were found (or not the right ones).");
    }

    private static string TemporaryPath(string finalPath) =>
        Path.Combine(
            Path.GetDirectoryName(finalPath)!,
            $"{Path.GetFileNameWithoutExtension(finalPath)}.~wo-{Guid.NewGuid().ToString("N")[..8]}{Path.GetExtension(finalPath)}");

    private void TryDelete(string path)
    {
        try
        {
            fileSystem.DeleteFile(path);
        }
        catch (Exception ex)
        {
            logger.Warning("Could not remove an unfinished output file ({ErrorType})", ex.GetType().Name);
        }
    }

    private static IReadOnlyList<ReportPageSpan> ReadPageSpans(IDocumentSession session, IReadOnlyList<EmployeeReport> reports)
    {
        // First character of the title and the paragraph mark of the report's last non-blank paragraph.
        var bounds = reports
            .Select(r => (Report: r, First: r.TitleParagraph.ContentStart, Last: Math.Max(r.LastContentParagraph.Range.End - 1, r.LastContentParagraph.Range.Start)))
            .ToList();

        IReadOnlyDictionary<int, int> pages = session.ReadPageNumbers(
            bounds.SelectMany(b => new[] { b.First, b.Last }).Distinct().ToList());

        return bounds
            .Select(b => new ReportPageSpan(b.Report.Number, b.Report.EmployeeId.Value, pages[b.First], Math.Max(pages[b.First], pages[b.Last])))
            .ToList();
    }

    private static void EnsureResultIsComplete(PaginationPlan before, PaginationPlan after)
    {
        if (after.Reports.Count != before.Reports.Count)
            throw new OptimizationVerificationException(
                $"{before.Reports.Count} reports were found before the change but {after.Reports.Count} after it.");

        if (after.HasChanges)
            throw new OptimizationVerificationException(
                $"{after.Actions.Count} report(s) still do not start on a new page after the change.");
    }

    private static void EnsureOriginalIsNotOverwritten(string inputPath, IEnumerable<OutputTarget> targets)
    {
        string input = Path.GetFullPath(inputPath);
        if (targets.Any(t => string.Equals(Path.GetFullPath(t.FilePath), input, StringComparison.OrdinalIgnoreCase)))
            throw new InputValidationException(InputProblem.SameAsOriginal,
                "The output file cannot be the same as the original file.");
    }
}
