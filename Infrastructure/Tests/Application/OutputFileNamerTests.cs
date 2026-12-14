using WordOptimization.Application.Exceptions;
using WordOptimization.Application.Services;
using WordOptimization.Domain.Export;
using WordOptimization.Infrastructure.Tests.Fakes;
using Xunit;

namespace WordOptimization.Infrastructure.Tests.Application;

public class OutputFileNamerTests
{
    private static readonly string Folder = Path.Combine(Path.GetTempPath(), "wo-fake");
    private static readonly string Input = Path.Combine(Folder, "Oktober lista.rtf");

    private readonly FakeFileSystem _fileSystem = new();

    private string[] Names(ExportFormat format, string? input = null) =>
        new OutputFileNamer(_fileSystem).Resolve(input ?? Input, format).Select(t => Path.GetFileName(t.FilePath)).ToArray();

    private void Existing(string name) => _fileSystem.WithFile(Path.Combine(Folder, name));

    [Theory]
    [InlineData("Oktober lista.rtf", "Oktober lista_szeparalt")]
    [InlineData("Időkimutatás.RTF", "Időkimutatás_szeparalt")]
    [InlineData("Oktober_szeparalt.rtf", "Oktober_szeparalt")]        // not doubled
    public void Base_name_follows_the_original(string file, string expected) =>
        Assert.Equal(expected, OutputFileNamer.BaseName(Path.Combine(Folder, file)));

    [Theory]
    [InlineData(ExportFormat.Rtf, new[] { "Oktober lista_szeparalt.rtf" })]
    [InlineData(ExportFormat.Pdf, new[] { "Oktober lista_szeparalt.pdf" })]
    [InlineData(ExportFormat.Both, new[] { "Oktober lista_szeparalt.rtf", "Oktober lista_szeparalt.pdf" })]
    public void Free_folder_gives_the_plain_names(ExportFormat format, string[] expected) =>
        Assert.Equal(expected, Names(format));

    [Fact]
    public void Output_goes_next_to_the_original()
    {
        var target = Assert.Single(new OutputFileNamer(_fileSystem).Resolve(Input, ExportFormat.Pdf));
        Assert.Equal(Folder, Path.GetDirectoryName(target.FilePath));
    }

    [Fact]
    public void Existing_file_gets_number_2()
    {
        Existing("Oktober lista_szeparalt.pdf");
        Assert.Equal(["Oktober lista_szeparalt (2).pdf"], Names(ExportFormat.Pdf));
    }

    [Fact]
    public void Numbers_keep_counting_up()
    {
        Existing("Oktober lista_szeparalt.rtf");
        Existing("Oktober lista_szeparalt (2).rtf");
        Assert.Equal(["Oktober lista_szeparalt (3).rtf"], Names(ExportFormat.Rtf));
    }

    [Fact]
    public void Only_the_same_format_counts_for_a_single_format()
    {
        Existing("Oktober lista_szeparalt.pdf");
        Assert.Equal(["Oktober lista_szeparalt.rtf"], Names(ExportFormat.Rtf));
    }

    [Fact]
    public void Both_formats_share_one_number_even_if_only_the_pdf_exists()
    {
        Existing("Oktober lista_szeparalt.pdf");
        Assert.Equal(["Oktober lista_szeparalt (2).rtf", "Oktober lista_szeparalt (2).pdf"], Names(ExportFormat.Both));
    }

    [Fact]
    public void Other_originals_do_not_count()
    {
        Existing("November lista_szeparalt.rtf");
        Assert.Equal(["Oktober lista_szeparalt.rtf"], Names(ExportFormat.Rtf));
    }

    [Fact]
    public void An_already_separated_input_is_never_its_own_output()
    {
        string input = Path.Combine(Folder, "Oktober_szeparalt.rtf");
        _fileSystem.WithFile(input);
        Assert.Equal(["Oktober_szeparalt (2).rtf"], Names(ExportFormat.Rtf, input));
    }

    [Fact]
    public void Gives_up_after_999_with_a_clear_reason()
    {
        Existing("Oktober lista_szeparalt.rtf");
        for (int i = 2; i <= OutputFileNamer.MaxNumber; i++) Existing($"Oktober lista_szeparalt ({i}).rtf");

        var ex = Assert.Throws<InputValidationException>(() => Names(ExportFormat.Rtf));
        Assert.Equal(InputProblem.NoFreeFileName, ex.Reason);
    }
}

public class ManagersFileNameTests
{
    [Theory]
    [InlineData("Oktober lista.rtf", "Oktober lista_vezetok_szeparalt")]
    [InlineData("Oktober lista_szeparalt.rtf", "Oktober lista_vezetok_szeparalt")]
    [InlineData("Oktober_vezetok_szeparalt.rtf", "Oktober_vezetok_szeparalt")]
    public void Managers_file_name_follows_the_original(string input, string expected) =>
        Assert.Equal(expected, WordOptimization.Application.Services.OutputFileNamer.BaseName(input, WordOptimization.Application.Dtos.OutputPart.Managers));
}
