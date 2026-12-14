using System.Text;
using WordOptimization.Application.Abstractions;
using WordOptimization.Application.Exceptions;
using WordOptimization.Common;

namespace WordOptimization.Application.Services;

/// <summary>Cheap checks done before Word is started, so obvious problems get a clear message fast.</summary>
public sealed class InputFileValidator(IFileSystem fileSystem)
{
    public void Validate(string? inputPath)
    {
        if (string.IsNullOrWhiteSpace(inputPath))
            throw new InputValidationException(InputProblem.NoFileSelected, "Please select an RTF file.");

        if (!fileSystem.FileExists(inputPath))
            throw new InputValidationException(InputProblem.FileNotFound, "The selected file does not exist.");

        if (!string.Equals(Path.GetExtension(inputPath), AppConstants.RtfExtension, StringComparison.OrdinalIgnoreCase))
            throw new InputValidationException(InputProblem.NotRtfExtension, "Only .rtf files are supported.");

        byte[] header;
        try
        {
            header = fileSystem.ReadHeader(inputPath, AppConstants.RtfSignature.Length);
        }
        catch (IOException ex)
        {
            throw new InputValidationException(InputProblem.Unreadable, "The file could not be read.", ex);
        }
        catch (UnauthorizedAccessException ex)
        {
            throw new InputValidationException(InputProblem.AccessDenied, "Access to the file was denied.", ex);
        }

        if (Encoding.ASCII.GetString(header) != AppConstants.RtfSignature)
            throw new InputValidationException(InputProblem.NotRtfContent, "The selected file is not a valid RTF document.");

        // Open in Word: automation could attach to the user's own document, and the user should
        // process the saved file anyway. Ask them to close it first.
        if (fileSystem.IsOpenInAnotherProgram(inputPath))
            throw new InputValidationException(InputProblem.FileInUse, "The file is open in another program.");
    }
}
