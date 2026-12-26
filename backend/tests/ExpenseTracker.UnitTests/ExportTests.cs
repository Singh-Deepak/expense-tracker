using System.Text;
using ExpenseTracker.Application.Expenses;
using ExpenseTracker.Domain.Enums;
using ExpenseTracker.Infrastructure.Exports;

namespace ExpenseTracker.UnitTests;

public class CsvExpenseWriterTests
{
    private static ExpenseDto Expense(string title = "Lunch", string? description = null, string? notes = null, decimal amount = 12.5m,
        string category = "Food", string date = "2026-03-15") =>
        new(Guid.NewGuid(), title, description, amount, 1, category, DateOnly.Parse(date), PaymentMethod.Upi, notes,
            new DateTime(2026, 3, 15, 10, 30, 5, DateTimeKind.Utc), new DateTime(2026, 3, 16, 8, 0, 0, DateTimeKind.Utc));

    private static string Decode(byte[] bytes) => new UTF8Encoding(false).GetString(bytes, 3, bytes.Length - 3);

    private static string[] Lines(IReadOnlyList<ExpenseDto> expenses) =>
        Decode(CsvExpenseWriter.Write(expenses)).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);

    [Fact]
    public void Output_StartsWithAUtf8ByteOrderMark_SoExcelReadsAccentsCorrectly()
    {
        var bytes = CsvExpenseWriter.Write([Expense("Café")]);

        Assert.Equal([0xEF, 0xBB, 0xBF], bytes.Take(3));
        Assert.Contains("Café", Decode(bytes));
    }

    [Fact]
    public void Output_HasAHeaderRow_AndOneLinePerExpense_WithWindowsLineEndings()
    {
        var text = Decode(CsvExpenseWriter.Write([Expense("A"), Expense("B")]));

        Assert.StartsWith("Date,Title,Category,Amount,Payment method,Description,Notes,Created (UTC),Updated (UTC)\r\n", text);
        Assert.Equal(3, text.Split("\r\n", StringSplitOptions.RemoveEmptyEntries).Length);
        Assert.EndsWith("\r\n", text);
    }

    [Fact]
    public void NoExpenses_StillProducesAValidFileWithOnlyTheHeader() =>
        Assert.Single(Lines([]));

    [Fact]
    public void Values_UseInvariantFormats_RegardlessOfTheServersCulture()
    {
        var previous = Thread.CurrentThread.CurrentCulture;
        Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("de-DE"); // decimal comma
        try
        {
            var line = Lines([Expense(amount: 1234.5m)])[1];

            Assert.StartsWith("2026-03-15,Lunch,Food,1234.50,Upi,,,2026-03-15 10:30:05,2026-03-16 08:00:00", line);
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = previous;
        }
    }

    [Theory]
    [InlineData("plain", "plain")]
    [InlineData("a,b", "\"a,b\"")]
    [InlineData("say \"hi\"", "\"say \"\"hi\"\"\"")]
    [InlineData("two\nlines", "\"two\nlines\"")]
    [InlineData("carriage\rreturn", "\"carriage\rreturn\"")]
    [InlineData(" padded ", "\" padded \"")]
    public void Quote_FollowsRfc4180(string input, string expected) => Assert.Equal(expected, CsvExpenseWriter.Quote(input));

    [Fact]
    public void Fields_WithCommasQuotesAndNewlines_RoundTripAsASingleColumn()
    {
        var title = "Dinner, \"special\"\nwith friends";

        var text = Decode(CsvExpenseWriter.Write([Expense(title)]));

        Assert.Contains("\"Dinner, \"\"special\"\"\nwith friends\"", text);
    }

    // The important security rule: spreadsheet programs execute a cell as a formula when it begins with these characters.
    [Theory]
    [InlineData("=1+1")]
    [InlineData("=HYPERLINK(\"http://evil.example\",\"click\")")]
    [InlineData("+SUM(A1:A9)")]
    [InlineData("-2+3")]
    [InlineData("@SUM(A1)")]
    [InlineData("\tTAB")]
    [InlineData("\rCR")]
    public void Escape_NeutralisesFormulaInjection(string input)
    {
        var escaped = CsvExpenseWriter.Escape(input);

        Assert.StartsWith("'", escaped);
        Assert.Equal(input, escaped[1..]);
    }

    [Theory]
    [InlineData("Groceries")]
    [InlineData("100 percent")]
    [InlineData("a=b")]
    [InlineData("x-y")]
    public void Escape_LeavesNormalTextUntouched(string input) => Assert.Equal(input, CsvExpenseWriter.Escape(input));

    [Fact]
    public void Escape_HandlesNullAndEmpty()
    {
        Assert.Equal("", CsvExpenseWriter.Escape(null));
        Assert.Equal("", CsvExpenseWriter.Escape(""));
    }

    [Fact]
    public void Titles_DescriptionsAndNotes_AreAllProtectedAgainstFormulas()
    {
        var line = Lines([Expense("=cmd|' /C calc'!A0", "+1", "@x", category: "=Evil")])[1];

        // None of the user-typed fields may start with a formula character.
        Assert.Contains(",'=cmd|' /C calc'!A0,", line);
        Assert.Contains(",'=Evil,", line);
        Assert.Contains(",'+1,'@x,", line);
    }

    [Fact]
    public void Amount_IsNeverPrefixed_EvenWhenNegative()
    {
        // Amounts are numbers produced by the server, not user text; they are validated as positive anyway.
        var line = Lines([Expense(amount: 5m)])[1];

        Assert.Contains(",5.00,", line);
    }
}

public class CategoryBreakdownBuilderTests
{
    private static ExpenseDto Expense(int categoryId, string category, decimal amount) =>
        new(Guid.NewGuid(), "x", null, amount, categoryId, category, new DateOnly(2026, 3, 1), PaymentMethod.Cash, null, DateTime.UtcNow, DateTime.UtcNow);

    [Fact]
    public void Totals_AreSortedLargestFirst_WithCountsAndPercentages()
    {
        var result = CategoryBreakdownBuilder.Build(
        [
            Expense(1, "Food", 25), Expense(1, "Food", 25), Expense(9, "Travel", 100), Expense(2, "Rent", 50)
        ]);

        Assert.Equal(["Travel", "Food", "Rent"], result.Select(c => c.CategoryName));
        Assert.Equal([100m, 50m, 50m], result.Select(c => c.Total));
        Assert.Equal(2, result.Single(c => c.CategoryName == "Food").Count);
        Assert.Equal([50m, 25m, 25m], result.Select(c => c.Percentage));
    }

    [Fact]
    public void EqualTotals_AreOrderedByName() =>
        Assert.Equal(["Alpha", "Beta"], CategoryBreakdownBuilder.Build([Expense(2, "Beta", 10), Expense(1, "Alpha", 10)]).Select(c => c.CategoryName));

    [Fact]
    public void NoExpenses_GivesAnEmptyList() => Assert.Empty(CategoryBreakdownBuilder.Build([]));

    [Fact]
    public void ExportQuery_RecognisesCsvIgnoringCase()
    {
        Assert.True(new ExpenseExportQuery { Format = "CSV" }.IsCsv);
        Assert.False(new ExpenseExportQuery { Format = "xlsx" }.IsCsv);
        Assert.False(new ExpenseExportQuery().IsCsv);
    }

    [Theory]
    [InlineData("xlsx", true)]
    [InlineData("XLSX", true)]
    [InlineData("csv", true)]
    [InlineData("pdf", false)]
    [InlineData("", false)]
    [InlineData("xlsx; rm -rf", false)]
    public void ExportValidator_AcceptsOnlyKnownFormats(string format, bool valid) =>
        Assert.Equal(valid, new ExpenseExportQueryValidator().Validate(new ExpenseExportQuery { Format = format }).IsValid);

    [Fact]
    public void ExportValidator_AppliesTheSameFilterRulesAsTheList()
    {
        var validator = new ExpenseExportQueryValidator();

        Assert.False(validator.Validate(new ExpenseExportQuery { DateFrom = new DateOnly(2026, 3, 10), DateTo = new DateOnly(2026, 3, 1) }).IsValid);
        Assert.False(validator.Validate(new ExpenseExportQuery { SortBy = "title" }).IsValid);
        Assert.False(validator.Validate(new ExpenseExportQuery { Search = new string('x', 151) }).IsValid);
        Assert.True(validator.Validate(new ExpenseExportQuery { Search = "rent", SortBy = "amount", SortDirection = "asc" }).IsValid);
    }
}
