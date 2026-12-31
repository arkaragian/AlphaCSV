using AlphaCSV;
using System;
using System.Data;
using System.IO.Abstractions.TestingHelpers;
using System.Linq;
using Xunit;

namespace TestAlphaCSV;

public partial class CSVReaderTests {
    private static DataTable ParseSingleColumn(string csv, CSVParseOptions options, string column = "Value") {
        MockFileSystem fs = new();
        fs.AddFile("parts.csv", new MockFileData(csv));
        DataTable schema = new();
        schema.Columns.Add(column);
        return new CSVParser(fs).ParseDefinedCSV(schema, "parts.csv", options);
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    [InlineData("\r")]
    public void ParseDefinedCSV_TrailingBlankLine_KeepsAllPartNumbers(string newline) {
        string[] parts = ["304002360400", "304002360500", "304002360600", "304002360700", "304002360701"];
        string csv = "Part Number" + newline + string.Join(newline, parts) + newline + newline;

        DataTable result = ParseSingleColumn(csv, new CSVParseOptions(), "Part Number");

        Assert.Equal(parts, result.Rows.Cast<DataRow>().Select(row => (string)row[0]));
    }

    [Fact]
    public void ParseDefinedCSV_MultipleTrailingBlankLines_KeepsWhitespaceAndQuotedEmptyField() {
        string csv = "# comment\nValue\n  \n\"\"\n\n\n";

        DataTable result = ParseSingleColumn(csv, new CSVParseOptions { CheckHeaders = true });

        Assert.Equal(2, result.Rows.Count);
        Assert.Equal("  ", result.Rows[0][0]);
        Assert.Equal("", result.Rows[1][0]);
    }

    [Theory]
    [InlineData("\nValue\nleft\n", 1)]
    [InlineData("\n\n", 1)]
    [InlineData("Value\n\n# comment\n\n", 2)]
    [InlineData("Value\n\n  \n", 2)]
    [InlineData("Value\n\n\"\"\n", 2)]
    [InlineData("# note\nValue\nleft\n\n\nright\n\n", 4)]
    public void ParseDefinedCSV_NonTrailingBlankLine_ReportsFirstBlankPhysicalRow(string csv, int row) {
        CSVParseOptions options = new() { CheckHeaders = true };

        var error = Assert.Throws<InvalidOperationException>(() => ParseSingleColumn(csv, options));

        Assert.EndsWith($"Offending row:{row}", error.Message);
        Assert.Same(options, error.Data["CSVParserOptions"]);
    }

    [Theory]
    [InlineData("left", "", "right")]
    [InlineData("left\n\nright")]
    [InlineData("left\r\n\r\nright")]
    public void ParseDefinedCSV_BlankLineInsideWriterOutput_ReportsErrorInsteadOfReturningTwoRows(params string[] values) {
        string csv = CSVWriter.WriteType(values.Select(value => new { Value = value }), options: null);

        var error = Assert.Throws<InvalidOperationException>(() => ParseSingleColumn(csv, new CSVParseOptions()));

        Assert.EndsWith("Offending row:3", error.Message);
    }
}
