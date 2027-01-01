using AnnotationAgreement;
using System.Text.Json;

namespace AnnotationAgreement.Tests;

public sealed class AgreementTests
{
    [Fact]
    public void RareLabelsDoNotLosePrecisionNearPerfectChanceAgreement()
    {
        const int n = Dataset.MaxRows;
        var rows = Enumerable.Repeat(new Annotation("item", "a", "a"), n).ToArray();
        rows[^2] = new("left", "a", "b");
        rows[^1] = new("right", "b", "a");
        Assert.Equal(-1.0 / (n - 1), Agreement.Audit(rows).CohensKappa!.Value);
    }

    [Fact]
    public void OversizeLineStopsBeforeReadingTheWholeRecord()
    {
        using var input = new StringReader(new string('x', 200_000));
        var error = Assert.Throws<InvalidDataException>(() => Dataset.Read(input));
        Assert.Contains("Line 1", error.Message);
        Assert.NotEqual(-1, input.Peek());
    }

    [Theory]
    [InlineData("\r")]
    [InlineData("\r\n")]
    [InlineData("\n")]
    public void AcceptsALineAtTheLimitWithAllLineEndings(string end)
    {
        const string first = """{"id":"a","annotatorA":"x","annotatorB":null}""";
        const string second = """{"id":"b","annotatorA":"x","annotatorB":"y"}""";
        var text = first.PadRight(65_536) + end + second + end;
        Assert.Equal(2, Dataset.Read(new StringReader(text)).Count);
    }

    [Theory]
    [InlineData("audit", "C328")]
    [InlineData("audit", "E282")]
    [InlineData("audit", "C0AF")]
    [InlineData("review", "C328")]
    [InlineData("review", "E282")]
    [InlineData("review", "C0AF")]
    public void MalformedUtf8AfterValidRowProducesNoPartialOutput(string command, string invalidHex)
    {
        const string row = """{"id":"a","annotatorA":"yes","annotatorB":"no"}""";
        var bytes = System.Text.Encoding.UTF8.GetBytes(row.PadRight(8192) + "\n")
            .Concat(Convert.FromHexString(invalidHex)).ToArray();
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(path, bytes);
            using var output = new StringWriter();
            using var error = new StringWriter();
            Assert.Equal(2, Cli.Run([command, path], TextReader.Null, output, error));
            Assert.Empty(output.ToString());
            Assert.Contains("UTF-8", error.ToString());
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void ReadsCrLfAcrossBufferBoundary()
    {
        const string first = """{"id":"a","annotatorA":"yes","annotatorB":null}""";
        const string second = """{"id":"b","annotatorA":null,"annotatorB":"no"}""";
        var input = first.PadRight(4095) + "\r\n" + second;
        var rows = Dataset.Read(new StringReader(input));
        Assert.Equal(2, rows.Count);
        Assert.Equal("a", rows[0].Id);
        Assert.Equal("b", rows[1].Id);
    }
    [Fact]
    public void FileInputAcceptsUtf8BomAndRejectsUtf16()
    {
        const string row = """{"id":"a","annotatorA":"برچسب","annotatorB":"x"}""";
        var path = Path.GetTempFileName();
        try
        {
            using var output = new StringWriter();
            using var error = new StringWriter();
            File.WriteAllText(path, row, new System.Text.UTF8Encoding(true));
            Assert.Equal(0, Cli.Run(["validate", path], TextReader.Null, output, error));
            output.GetStringBuilder().Clear();
            File.WriteAllText(path, row, System.Text.Encoding.Unicode);
            Assert.Equal(2, Cli.Run(["validate", path], TextReader.Null, output, error));
            Assert.Empty(output.ToString());
            Assert.DoesNotContain(path, error.ToString());
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void ComputesNominalKappaFromPairedRowsOnly()
    {
        Annotation[] rows =
        [
            new("1", "yes", "yes"), new("2", "yes", "no"),
            new("3", "no", "no"), new("4", "no", "no"),
            new("5", "yes", null), new("6", null, "yes"), new("7", null, null)
        ];
        var report = Agreement.Audit(rows);
        Assert.Equal(7, report.Total);
        Assert.Equal(4, report.Paired);
        Assert.Equal(1, report.OnlyA);
        Assert.Equal(1, report.OnlyB);
        Assert.Equal(1, report.Neither);
        Assert.Equal(3, report.Agreements);
        Assert.Equal(1, report.Disagreements);
        Assert.Equal(0.75, report.ObservedAgreement!.Value, 8);
        Assert.Equal(0.5, report.ExpectedAgreement!.Value, 8);
        Assert.Equal(0.5, report.CohensKappa!.Value, 8);
        Assert.Equal(4, report.Matrix.Sum(cell => cell.Count));
        Assert.Equal("2", Assert.Single(Agreement.Disagreements(rows)).Id);
    }

    [Fact]
    public void UndefinedKappaIsNullWhenChanceAgreementIsOne()
    {
        var report = Agreement.Audit([new("1", "same", "same")]);
        Assert.Equal(1, report.ObservedAgreement);
        Assert.Equal(1, report.ExpectedAgreement);
        Assert.Null(report.CohensKappa);
    }

    [Fact]
    public void NoPairedRowsHasNoAgreementMetrics()
    {
        var report = Agreement.Audit([new("1", null, "x"), new("2", null, null)]);
        Assert.Null(report.ObservedAgreement);
        Assert.Null(report.ExpectedAgreement);
        Assert.Null(report.CohensKappa);
        Assert.Empty(report.Matrix);
    }

    [Fact]
    public void KappaCanBeNegative()
    {
        var report = Agreement.Audit([new("1", "a", "b"), new("2", "b", "a")]);
        Assert.Equal(-1, report.CohensKappa);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{\"id\":\"x\",\"annotatorA\":\"a\"}")]
    [InlineData("{\"id\":\"x\",\"id\":\"y\",\"annotatorA\":\"a\",\"annotatorB\":null}")]
    [InlineData("{\"id\":\"x\",\"annotatorA\":\" a\",\"annotatorB\":null}")]
    [InlineData("{\"id\":\"x\",\"annotatorA\":4,\"annotatorB\":null}")]
    [InlineData("{\"id\":\"x\",\"annotatorA\":null,\"annotatorB\":null,\"text\":\"private\"}")]
    [InlineData("{\"id\":\"x\",\"annotatorA\":null,\"annotatorB\":null}\n{\"id\":\"x\",\"annotatorA\":null,\"annotatorB\":null}")]
    [InlineData("{\"id\":\"\\uD800\",\"annotatorA\":null,\"annotatorB\":null}")]
    public void RejectsInvalidInput(string input)
    {
        Assert.Throws<InvalidDataException>(() => Dataset.Read(new StringReader(input)));
    }

    [Fact]
    public void ReviewRespectsLimitAndPreservesInputOrder()
    {
        const string input = "{\"id\":\"2\",\"annotatorA\":\"a\",\"annotatorB\":\"b\"}\n" +
            "{\"id\":\"1\",\"annotatorA\":\"b\",\"annotatorB\":\"a\"}";
        using var output = new StringWriter();
        using var error = new StringWriter();
        Assert.Equal(0, Cli.Run(["review", "-", "--limit", "1"], new StringReader(input), output, error));
        using var json = JsonDocument.Parse(output.ToString());
        Assert.Equal("2", json.RootElement.GetProperty("id").GetString());
        Assert.Empty(error.ToString());
    }

    [Fact]
    public void InvalidInputProducesNoPartialReport()
    {
        const string input = "{\"id\":\"1\",\"annotatorA\":\"a\",\"annotatorB\":\"b\"}\ninvalid";
        using var output = new StringWriter();
        using var error = new StringWriter();
        Assert.Equal(2, Cli.Run(["review", "-"], new StringReader(input), output, error));
        Assert.Empty(output.ToString());
        Assert.Contains("Line 2", error.ToString());
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("100001")]
    public void RejectsInvalidReviewLimits(string limit)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        Assert.Equal(2, Cli.Run(["review", "-", "--limit", limit], new StringReader(""), output, error));
    }
}
