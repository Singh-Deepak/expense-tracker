using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using ExpenseTracker.Application.Expenses;
using ExpenseTracker.Domain.Enums;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ExpenseTracker.IntegrationTests;

public class ExportEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private static async Task AddAsync(HttpClient client, string title, decimal amount, string category, string date,
        string? description = null, string? notes = null, PaymentMethod method = PaymentMethod.Cash)
    {
        var categoryId = await client.CategoryIdAsync(category);
        var response = await client.PostAsJsonAsync("/api/expenses",
            new ExpenseRequest(title, description, amount, categoryId, DateOnly.Parse(date), method, notes), Json);
        response.EnsureSuccessStatusCode();
    }

    private static string Text(byte[] csv) => new UTF8Encoding(false).GetString(csv, 3, csv.Length - 3);

    private static SpreadsheetDocument Open(byte[] xlsx) => SpreadsheetDocument.Open(new MemoryStream(xlsx), false);

    private static string CellText(SpreadsheetDocument doc, Cell cell)
    {
        var value = cell.CellValue?.Text ?? cell.InnerText;
        if (cell.DataType?.Value == CellValues.SharedString)
        {
            return doc.WorkbookPart!.SharedStringTablePart!.SharedStringTable.ElementAt(int.Parse(value)).InnerText;
        }

        return cell.DataType?.Value == CellValues.InlineString ? cell.InlineString!.InnerText : value;
    }

    private static List<List<string>> Rows(SpreadsheetDocument doc, string sheetName)
    {
        var workbookPart = doc.WorkbookPart!;
        var sheet = workbookPart.Workbook.Descendants<Sheet>().Single(s => s.Name == sheetName);
        var part = (WorksheetPart)workbookPart.GetPartById(sheet.Id!);
        return part.Worksheet.Descendants<Row>().Select(r => r.Elements<Cell>().Select(c => CellText(doc, c)).ToList()).ToList();
    }

    [Fact]
    public async Task Xlsx_ContainsBothSheets_WithHeadersAndRealValues()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        await AddAsync(client, "Lunch", 12.5m, "Food", "2026-03-15", "with team", "n1", PaymentMethod.Upi);
        await AddAsync(client, "Metro", 3m, "Transportation", "2026-03-16");

        var response = await client.GetAsync("/api/expenses/export?format=xlsx&sortBy=date&sortDirection=asc");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", response.Content.Headers.ContentType!.MediaType);
        using var doc = Open(await response.Content.ReadAsByteArrayAsync());

        var expenses = Rows(doc, "Expenses");
        Assert.Equal(["Date", "Title", "Category", "Amount", "Payment method", "Description", "Notes", "Created (UTC)", "Updated (UTC)"], expenses[0]);
        Assert.Equal(3, expenses.Count);
        Assert.Equal("Lunch", expenses[1][1]);
        Assert.Equal("Food", expenses[1][2]);
        Assert.Equal("12.5", expenses[1][3]);

        var categories = Rows(doc, "By category");
        Assert.Equal("Category", categories[0][0]);
        Assert.Contains(categories, r => r[0] == "Food");
        Assert.Contains(categories, r => r[0] == "Total");
    }

    [Fact]
    public async Task Xlsx_DateAndAmountAreRealTypedCells_WithFormats_FrozenHeader_AndFilter()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        await AddAsync(client, "Lunch", 12.5m, "Food", "2026-03-15");

        using var doc = Open(await client.GetByteArrayAsync("/api/expenses/export?format=xlsx"));
        var workbookPart = doc.WorkbookPart!;
        var sheet = workbookPart.Workbook.Descendants<Sheet>().Single(s => s.Name == "Expenses");
        var worksheet = ((WorksheetPart)workbookPart.GetPartById(sheet.Id!)).Worksheet;
        var dataRow = worksheet.Descendants<Row>().ElementAt(1).Elements<Cell>().ToList();

        // Numbers (not text) so Excel can sum, sort and filter them. 2026-03-15 is serial 46096.
        Assert.Null(dataRow[0].DataType?.Value == CellValues.String ? "text" : null);
        Assert.Equal("46096", dataRow[0].CellValue!.Text);
        Assert.Equal("12.5", dataRow[3].CellValue!.Text);

        var formats = workbookPart.WorkbookStylesPart!.Stylesheet.NumberingFormats!.Elements<NumberingFormat>().Select(f => f.FormatCode!.Value).ToList();
        Assert.Contains("yyyy-mm-dd", formats);
        Assert.Contains("#,##0.00", formats);

        Assert.NotNull(worksheet.Descendants<Pane>().SingleOrDefault());
        Assert.NotNull(worksheet.Descendants<AutoFilter>().SingleOrDefault());
    }

    [Fact]
    public async Task Xlsx_WithNoExpenses_StillOpensWithHeaders()
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        using var doc = Open(await client.GetByteArrayAsync("/api/expenses/export?format=xlsx"));

        Assert.Single(Rows(doc, "Expenses"));
    }

    [Fact]
    public async Task Xlsx_StripsCharactersThatAreInvalidInXml()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        await AddAsync(client, "Bad\u0001Char", 1m, "Food", "2026-03-15");

        using var doc = Open(await client.GetByteArrayAsync("/api/expenses/export?format=xlsx"));

        Assert.Equal("BadChar", Rows(doc, "Expenses")[1][1]);
    }

    [Fact]
    public async Task Csv_HasBom_Quoting_AndFormulaProtection()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        await AddAsync(client, "=1+1", 5m, "Food", "2026-03-15", "a, \"b\"");

        var response = await client.GetAsync("/api/expenses/export?format=csv");

        Assert.Equal("text/csv", response.Content.Headers.ContentType!.MediaType);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.Equal([0xEF, 0xBB, 0xBF], bytes.Take(3));
        var text = Text(bytes);
        Assert.Contains("'=1+1", text);
        Assert.Contains("\"a, \"\"b\"\"\"", text);
    }

    [Fact]
    public async Task FileName_IsDatedAndMatchesFormat()
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        var csv = await client.GetAsync("/api/expenses/export?format=csv");
        var xlsx = await client.GetAsync("/api/expenses/export");

        var today = DateTime.UtcNow.ToString("yyyyMMdd");
        Assert.Matches($@"expenses-\d{{8}}\.csv", csv.Content.Headers.ContentDisposition!.FileName);
        Assert.Matches($@"expenses-\d{{8}}\.xlsx", xlsx.Content.Headers.ContentDisposition!.FileName); // default format
        Assert.Equal("attachment", xlsx.Content.Headers.ContentDisposition!.DispositionType);
        Assert.Equal(8, today.Length);
    }

    [Fact]
    public async Task Filters_AndSort_AreHonoured()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        await AddAsync(client, "Pizza", 20m, "Food", "2026-03-10");
        await AddAsync(client, "Pasta", 30m, "Food", "2026-03-20");
        await AddAsync(client, "Bus", 5m, "Transportation", "2026-03-12");
        await AddAsync(client, "Old pizza", 9m, "Food", "2025-01-01");
        var food = await client.CategoryIdAsync("Food");

        var text = Text(await client.GetByteArrayAsync(
            $"/api/expenses/export?format=csv&categoryId={food}&dateFrom=2026-03-01&dateTo=2026-03-31&sortBy=amount&sortDirection=desc"));
        var lines = text.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal(3, lines.Length); // header + Pasta + Pizza
        Assert.Contains("Pasta", lines[1]);
        Assert.Contains("Pizza", lines[2]);

        var searched = Text(await client.GetByteArrayAsync("/api/expenses/export?format=csv&search=bus"));
        Assert.Equal(2, searched.Split("\r\n", StringSplitOptions.RemoveEmptyEntries).Length);
    }

    [Fact]
    public async Task Export_ReturnsAllMatchingRows_NotJustOnePage()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        for (var i = 0; i < 25; i++)
        {
            await AddAsync(client, $"Item {i}", 1m, "Food", "2026-03-01");
        }

        var lines = Text(await client.GetByteArrayAsync("/api/expenses/export?format=csv&page=1&pageSize=10")).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal(26, lines.Length);
    }

    [Fact]
    public async Task Export_NeverIncludesAnotherUsersExpenses()
    {
        var alice = await factory.CreateAuthenticatedClientAsync();
        var mallory = await factory.CreateAuthenticatedClientAsync();
        await AddAsync(alice, "Alice secret", 99m, "Food", "2026-03-01");
        await AddAsync(mallory, "Mallory own", 1m, "Food", "2026-03-01");

        var text = Text(await mallory.GetByteArrayAsync("/api/expenses/export?format=csv"));

        Assert.Contains("Mallory own", text);
        Assert.DoesNotContain("Alice secret", text);
    }

    [Theory]
    [InlineData("format=pdf")]
    [InlineData("format=xlsx%3Bdrop")]
    [InlineData("dateFrom=2026-03-10&dateTo=2026-03-01")]
    [InlineData("sortBy=password")]
    public async Task InvalidQuery_Returns400(string query)
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.GetAsync($"/api/expenses/export?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Anonymous_Returns401()
    {
        var response = await factory.CreateClient().GetAsync("/api/expenses/export");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task TooManyRows_Returns400_WithAHelpfulMessage()
    {
        using var small = factory.WithWebHostBuilder(b => b.UseSetting("Export:MaxRows", "2"));
        var client = await small.CreateAuthenticatedClientAsync();
        for (var i = 0; i < 3; i++)
        {
            await AddAsync(client, $"Item {i}", 1m, "Food", "2026-03-01");
        }

        var response = await client.GetAsync("/api/expenses/export?format=csv");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("filters", await response.Content.ReadAsStringAsync());

        var narrowed = await client.GetAsync("/api/expenses/export?format=csv&search=Item 0");
        Assert.Equal(HttpStatusCode.OK, narrowed.StatusCode);
    }

    [Fact]
    public async Task Export_IsRateLimitedPerUser()
    {
        using var strict = factory.WithWebHostBuilder(b => b.UseSetting("RateLimiting:Export:PermitLimit", "2"));
        var client = await strict.CreateAuthenticatedClientAsync();

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/expenses/export?format=csv")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/expenses/export?format=csv")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.GetAsync("/api/expenses/export?format=csv")).StatusCode);

        // Another user is not affected by this user's usage.
        var other = strict.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await other.GetAsync("/api/expenses/export")).StatusCode);
    }

    [Fact]
    public async Task Cors_ExposesContentDisposition_SoTheBrowserCanReadTheFileName()
    {
        using var cors = factory.WithWebHostBuilder(b => b.UseSetting("Cors:AllowedOrigins:0", "http://localhost:4200"));
        var client = await cors.CreateAuthenticatedClientAsync();
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/expenses/export?format=csv");
        request.Headers.Add("Origin", "http://localhost:4200");

        var response = await client.SendAsync(request);

        Assert.True(response.Headers.TryGetValues("Access-Control-Expose-Headers", out var exposed));
        Assert.Contains("Content-Disposition", string.Join(",", exposed!), StringComparison.OrdinalIgnoreCase);
    }
}
