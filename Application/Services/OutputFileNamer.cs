using WordOptimization.Application.Abstractions;
using WordOptimization.Application.Dtos;
using WordOptimization.Application.Exceptions;
using WordOptimization.Common;
using WordOptimization.Domain.Export;

namespace WordOptimization.Application.Services;

/// <summary>
/// Output names follow the original file: "Oktober.rtf" → "Oktober_szeparalt.rtf" / ".pdf", in the same folder.
/// Never overwrites: if any of the files exists, "… (2)", "… (3)", … is used, the same number
/// for the RTF and the PDF so they stay a pair.
/// The managers' file (if any) is "Oktober_vezetok_szeparalt.rtf" and shares the number too.
/// </summary>
public sealed class OutputFileNamer(IFileSystem fileSystem)
{
    public const int MaxNumber = 999;

    /// <summary>"Oktober" → "Oktober_szeparalt"; a name that already ends with the suffix is not doubled.</summary>
    public static string BaseName(string inputPath)
    {
        Guard.NotNullOrWhiteSpace(inputPath);
        string name = Path.GetFileNameWithoutExtension(inputPath).TrimEnd();
        return name.EndsWith(AppConstants.OutputFileSuffix, StringComparison.OrdinalIgnoreCase)
            ? name
            : name + AppConstants.OutputFileSuffix;
    }

    /// <summary>"Oktober" → "Oktober_vezetok_szeparalt" for the managers' file.</summary>
    public static string BaseName(string inputPath, OutputPart part)
    {
        string main = BaseName(inputPath);
        if (part == OutputPart.Main) return main;

        string stem = main[..^AppConstants.OutputFileSuffix.Length];
        if (!stem.EndsWith(AppConstants.ManagersFileMarker, StringComparison.OrdinalIgnoreCase))
            stem += AppConstants.ManagersFileMarker;
        return stem + AppConstants.OutputFileSuffix;
    }

    public IReadOnlyList<OutputTarget> Resolve(string inputPath, ExportFormat format) =>
        Resolve(inputPath, format, [OutputPart.Main])[OutputPart.Main];

    /// <summary>Targets of every requested part, all with the same free number.</summary>
    public IReadOnlyDictionary<OutputPart, IReadOnlyList<OutputTarget>> Resolve(
        string inputPath, ExportFormat format, IReadOnlyCollection<OutputPart> parts)
    {
        Guard.NotNull(parts);
        string directory = Path.GetDirectoryName(Path.GetFullPath(inputPath))!;

        for (int number = 1; number <= MaxNumber; number++)
        {
            var result = new Dictionary<OutputPart, IReadOnlyList<OutputTarget>>();
            foreach (OutputPart part in parts.Distinct())
            {
                string baseName = BaseName(inputPath, part);
                string name = number == 1 ? baseName : $"{baseName} ({number})";
                result[part] = OutputTargets.For(format, Path.Combine(directory, name + AppConstants.RtfExtension));
            }
            if (result.Values.SelectMany(t => t).All(t => !fileSystem.FileExists(t.FilePath)))
                return result;
        }

        throw new InputValidationException(InputProblem.NoFreeFileName,
            $"There are already {MaxNumber} output files for this input in the folder.");
    }
}
