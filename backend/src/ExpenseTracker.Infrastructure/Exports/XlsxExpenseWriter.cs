using System.Globalization;
using System.Text;
using System.Xml;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using ExpenseTracker.Application.Expenses;

namespace ExpenseTracker.Infrastructure.Exports;

// Builds the Excel workbook with Microsoft's OpenXML SDK. Rows are written as a stream (OpenXmlWriter),
// so memory use stays flat even for tens of thousands of expenses.
public static class XlsxExpenseWriter
{
    public const string ExpensesSheetName = "Expenses";
    public const string CategorySheetName = "By category";

    public const string DateFormat = "yyyy-mm-dd";
    public const string DateTimeFormat = "yyyy-mm-dd hh:mm";
    public const string AmountFormat = "#,##0.00";

    // Indexes into the CellFormats list in BuildStylesheet.
    private const uint Header = 1, DateStyle = 2, AmountStyle = 3, DateTimeStyle = 4, WrapStyle = 5, BoldStyle = 6, BoldAmountStyle = 7, DecimalStyle = 8;

    private static readonly double[] ExpenseColumnWidths = [12, 32, 20, 14, 16, 36, 40, 18, 18];
    private static readonly double[] CategoryColumnWidths = [28, 12, 16, 12];

    public static byte[] Write(IReadOnlyList<ExpenseDto> expenses)
    {
        using var stream = new MemoryStream();

        using (var document = SpreadsheetDocument.Create(stream, SpreadsheetDocumentType.Workbook))
        {
            var workbookPart = document.AddWorkbookPart();
            workbookPart.Workbook = new Workbook();

            var stylesPart = workbookPart.AddNewPart<WorkbookStylesPart>();
            stylesPart.Stylesheet = BuildStylesheet();
            stylesPart.Stylesheet.Save();

            var sheets = new Sheets();
            WriteExpensesSheet(workbookPart, sheets, expenses);
            WriteCategorySheet(workbookPart, sheets, expenses);
            workbookPart.Workbook.AppendChild(sheets);

            // Excel expects this hidden name for a sheet that has an AutoFilter.
            var lastRow = expenses.Count + 1;
            workbookPart.Workbook.AppendChild(new DefinedNames(
                new DefinedName($"{ExpensesSheetName}!$A$1:$I${lastRow}") { Name = "_xlnm._FilterDatabase", LocalSheetId = 0U, Hidden = true }));

            workbookPart.Workbook.Save();
        }

        return stream.ToArray();
    }

    private static void WriteExpensesSheet(WorkbookPart workbookPart, Sheets sheets, IReadOnlyList<ExpenseDto> expenses)
    {
        var part = workbookPart.AddNewPart<WorksheetPart>();

        using (var writer = OpenXmlWriter.Create(part))
        {
            writer.WriteStartElement(new Worksheet());
            WriteFrozenHeaderView(writer);
            WriteColumns(writer, ExpenseColumnWidths);

            writer.WriteStartElement(new SheetData());
            WriteRow(writer, 1, CsvExpenseWriter.Headers.Select((h, i) => Text(Column(i), 1, h, Header)));

            uint rowIndex = 2;
            foreach (var e in expenses)
            {
                var r = rowIndex++;
                var cells = new List<Cell>
                {
                    Number("A", r, e.ExpenseDate.ToDateTime(TimeOnly.MinValue).ToOADate(), DateStyle),
                    Text("B", r, e.Title),
                    Text("C", r, e.CategoryName),
                    Number("D", r, (double)e.Amount, AmountStyle),
                    Text("E", r, e.PaymentMethod.ToString())
                };
                if (!string.IsNullOrEmpty(e.Description)) cells.Add(Text("F", r, e.Description, WrapStyle));
                if (!string.IsNullOrEmpty(e.Notes)) cells.Add(Text("G", r, e.Notes, WrapStyle));
                cells.Add(Number("H", r, DateTime.SpecifyKind(e.CreatedAt, DateTimeKind.Utc).ToOADate(), DateTimeStyle));
                cells.Add(Number("I", r, DateTime.SpecifyKind(e.UpdatedAt, DateTimeKind.Utc).ToOADate(), DateTimeStyle));
                WriteRow(writer, r, cells);
            }

            writer.WriteEndElement(); // SheetData
            writer.WriteElement(new AutoFilter { Reference = $"A1:I{expenses.Count + 1}" });
            writer.WriteEndElement(); // Worksheet
        }

        sheets.Append(new Sheet { Id = workbookPart.GetIdOfPart(part), SheetId = 1U, Name = ExpensesSheetName });
    }

    // Totals per category for exactly the rows exported on the first sheet.
    private static void WriteCategorySheet(WorkbookPart workbookPart, Sheets sheets, IReadOnlyList<ExpenseDto> expenses)
    {
        var part = workbookPart.AddNewPart<WorksheetPart>();
        var breakdown = CategoryBreakdownBuilder.Build(expenses);
        string[] headers = ["Category", "Expenses", "Total", "Share %"];

        using (var writer = OpenXmlWriter.Create(part))
        {
            writer.WriteStartElement(new Worksheet());
            WriteFrozenHeaderView(writer);
            WriteColumns(writer, CategoryColumnWidths);

            writer.WriteStartElement(new SheetData());
            WriteRow(writer, 1, headers.Select((h, i) => Text(Column(i), 1, h, Header)));

            uint rowIndex = 2;
            foreach (var item in breakdown)
            {
                var r = rowIndex++;
                WriteRow(writer, r,
                [
                    Text("A", r, item.CategoryName),
                    Number("B", r, item.Count, 0),
                    Number("C", r, (double)item.Total, AmountStyle),
                    Number("D", r, (double)item.Percentage, DecimalStyle)
                ]);
            }

            WriteRow(writer, rowIndex,
            [
                Text("A", rowIndex, "Total", BoldStyle),
                Number("B", rowIndex, expenses.Count, BoldStyle),
                Number("C", rowIndex, (double)expenses.Sum(e => e.Amount), BoldAmountStyle)
            ]);

            writer.WriteEndElement(); // SheetData
            writer.WriteEndElement(); // Worksheet
        }

        sheets.Append(new Sheet { Id = workbookPart.GetIdOfPart(part), SheetId = 2U, Name = CategorySheetName });
    }

    // ---------- small building blocks ----------

    private static string Column(int index) => ((char)('A' + index)).ToString();

    private static Cell Text(string column, uint row, string? value, uint style = 0) => new()
    {
        CellReference = $"{column}{row}",
        DataType = CellValues.InlineString,
        StyleIndex = style,
        InlineString = new InlineString(new Text(XmlSafe(value)) { Space = SpaceProcessingModeValues.Preserve })
    };

    private static Cell Number(string column, uint row, double value, uint style) => new()
    {
        CellReference = $"{column}{row}",
        StyleIndex = style,
        CellValue = new CellValue(value.ToString("R", CultureInfo.InvariantCulture))
    };

    private static void WriteRow(OpenXmlWriter writer, uint rowIndex, IEnumerable<Cell> cells)
    {
        writer.WriteStartElement(new Row { RowIndex = rowIndex });
        foreach (var cell in cells)
            writer.WriteElement(cell);
        writer.WriteEndElement();
    }

    private static void WriteFrozenHeaderView(OpenXmlWriter writer)
    {
        writer.WriteStartElement(new SheetViews());
        writer.WriteStartElement(new SheetView { WorkbookViewId = 0U });
        writer.WriteElement(new Pane { VerticalSplit = 1D, TopLeftCell = "A2", ActivePane = PaneValues.BottomLeft, State = PaneStateValues.Frozen });
        writer.WriteElement(new Selection { Pane = PaneValues.BottomLeft });
        writer.WriteEndElement();
        writer.WriteEndElement();
    }

    private static void WriteColumns(OpenXmlWriter writer, double[] widths)
    {
        writer.WriteStartElement(new Columns());
        for (var i = 0; i < widths.Length; i++)
            writer.WriteElement(new Column { Min = (uint)(i + 1), Max = (uint)(i + 1), Width = widths[i], CustomWidth = true });
        writer.WriteEndElement();
    }

    // User text can contain characters that are not allowed in XML (control characters); one of them would corrupt the file.
    public static string XmlSafe(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        var safe = new StringBuilder(value.Length);
        for (var i = 0; i < value.Length; i++)
        {
            var ch = value[i];
            if (XmlConvert.IsXmlChar(ch))
                safe.Append(ch);
            else if (i + 1 < value.Length && XmlConvert.IsXmlSurrogatePair(value[i + 1], ch))
                safe.Append(ch).Append(value[++i]);
        }
        return safe.ToString();
    }

    private static Stylesheet BuildStylesheet() => new(
        new NumberingFormats(
            new NumberingFormat { NumberFormatId = 164U, FormatCode = DateFormat },
            new NumberingFormat { NumberFormatId = 165U, FormatCode = DateTimeFormat },
            new NumberingFormat { NumberFormatId = 166U, FormatCode = AmountFormat },
            new NumberingFormat { NumberFormatId = 167U, FormatCode = "0.0" }) { Count = 4U },
        new Fonts(
            new Font(new FontSize { Val = 11D }, new FontName { Val = "Calibri" }),
            new Font(new Bold(), new FontSize { Val = 11D }, new FontName { Val = "Calibri" })) { Count = 2U },
        new Fills(
            new Fill(new PatternFill { PatternType = PatternValues.None }),
            new Fill(new PatternFill { PatternType = PatternValues.Gray125 }),
            new Fill(new PatternFill(new ForegroundColor { Rgb = "FFD9E1F2" }, new BackgroundColor { Indexed = 64U }) { PatternType = PatternValues.Solid })) { Count = 3U },
        new Borders(
            new Border(new LeftBorder(), new RightBorder(), new TopBorder(), new BottomBorder(), new DiagonalBorder()),
            new Border(new LeftBorder(), new RightBorder(), new TopBorder(), new BottomBorder(new Color { Auto = true }) { Style = BorderStyleValues.Thin }, new DiagonalBorder())) { Count = 2U },
        new CellFormats(
            new CellFormat(),                                                                                                    // 0 default
            new CellFormat { FontId = 1U, FillId = 2U, BorderId = 1U, ApplyFont = true, ApplyFill = true, ApplyBorder = true },  // 1 header
            new CellFormat { NumberFormatId = 164U, ApplyNumberFormat = true },                                                  // 2 date
            new CellFormat { NumberFormatId = 166U, ApplyNumberFormat = true },                                                  // 3 amount
            new CellFormat { NumberFormatId = 165U, ApplyNumberFormat = true },                                                  // 4 date and time
            new CellFormat(new Alignment { WrapText = true, Vertical = VerticalAlignmentValues.Top }) { ApplyAlignment = true }, // 5 wrapped text
            new CellFormat { FontId = 1U, ApplyFont = true },                                                                    // 6 bold
            new CellFormat { FontId = 1U, NumberFormatId = 166U, ApplyFont = true, ApplyNumberFormat = true },                   // 7 bold amount
            new CellFormat { NumberFormatId = 167U, ApplyNumberFormat = true }) { Count = 9U });                                 // 8 one decimal
}
