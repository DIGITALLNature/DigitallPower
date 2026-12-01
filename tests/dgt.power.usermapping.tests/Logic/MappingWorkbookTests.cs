// SPDX-FileCopyrightText: DIGITALL Nature
// SPDX-License-Identifier: MS-RL

using dgt.power.usermapping.Logic;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace dgt.power.usermapping.tests.Logic;

public class MappingWorkbookTests
{
    [Test]
    public async Task Draft_ExtraSheetAndColumn_HiddenAndIgnoredRowsAreHandled()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var path = Path.Combine(directory.FullName, "draft.xlsx");
            await MappingWorkbook.WriteDraftAsync(path, [
                new SourceUser(Guid.NewGuid(), "First", "first@example.com", false),
                new SourceUser(Guid.NewGuid(), "Second", "second@example.com", true)
            ], false);
            using (var document = SpreadsheetDocument.Open(path, true))
            {
                var workbook = document.WorkbookPart!;
                var worksheet = workbook.WorksheetParts.Single().Worksheet!;
                var rows = worksheet.GetFirstChild<SheetData>()!.Elements<Row>().ToArray();
                rows[0].AppendChild(TextCell("F1", "Customer note"));
                rows[1].Hidden = true;
                rows[1].AppendChild(TextCell("F2", "additional data"));
                Replace(rows[1], "B2", TextCell("B2", "target@example.com"));
                Replace(rows[2], "C3", TextCell("C3", "Yes"));
                var extra = workbook.AddNewPart<WorksheetPart>();
                extra.Worksheet = new Worksheet();
                extra.Worksheet.AppendChild(new SheetData());
                workbook.Workbook!.Sheets!.AppendChild(new Sheet
                {
                    Id = workbook.GetIdOfPart(extra), SheetId = 2, Name = "Lookup"
                });
            }

            var result = MappingWorkbook.Read(path);
            await Assert.That(result.Included.Single()).IsEqualTo(
                new MappingRow(2, "first@example.com", "target@example.com"));
            await Assert.That(result.Ignored.Single()).Contains("second@example.com");
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Test]
    public async Task Draft_WithOwnership_AddsObservedTablesWithoutExcludingUsers()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var path = Path.Combine(directory.FullName, "draft.xlsx");
            var user = new SourceUser(Guid.NewGuid(), "First", "first@example.com", true);
            var result = new OwnershipReviewResult(
                new Dictionary<Guid, IReadOnlyList<string>> { [user.Id] = ["account"] },
                ["account"], new Dictionary<string, string>());
            await MappingWorkbook.WriteDraftAsync(path, [user], false, result);
            using var document = SpreadsheetDocument.Open(path, false);
            var rows = document.WorkbookPart!.WorksheetParts.Single().Worksheet!
                .GetFirstChild<SheetData>()!.Elements<Row>().ToArray();
            await Assert.That(rows[0].Elements<Cell>().Single(cell => cell.CellReference == "F1").InlineString!.InnerText)
                .IsEqualTo("Observed ownership");
            await Assert.That(rows[1].Elements<Cell>().Single(cell => cell.CellReference == "F2").InlineString!.InnerText)
                .IsEqualTo("account");
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Test]
    public async Task Read_UsesSavedFormulaValueAndIncludesBlankIgnore()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var path = Path.Combine(directory.FullName, "draft.xlsm");
            await MappingWorkbook.WriteDraftAsync(path,
                [new SourceUser(Guid.NewGuid(), "First", "first@example.com", false)], false);
            using (var document = SpreadsheetDocument.Open(path, true))
            {
                document.ChangeDocumentType(SpreadsheetDocumentType.MacroEnabledWorkbook);
                var macro = document.WorkbookPart!.AddNewPart<VbaProjectPart>();
                using var macroBytes = new MemoryStream([1, 2, 3, 4]);
                macro.FeedData(macroBytes);
                var row = document.WorkbookPart!.WorksheetParts.Single().Worksheet!
                    .GetFirstChild<SheetData>()!.Elements<Row>().Skip(1).Single();
                Replace(row, "B2", new Cell
                {
                    CellReference = "B2", DataType = CellValues.String,
                    CellFormula = new CellFormula("LOOKUP()"), CellValue = new CellValue("target@example.com")
                });
                Replace(row, "C2", TextCell("C2", ""));
            }
            var before = await File.ReadAllBytesAsync(path);
            var result = MappingWorkbook.Read(path);
            await Assert.That(result.Included.Single().Destination).IsEqualTo("target@example.com");
            await Assert.That(result.Ignored).IsEmpty();
            await Assert.That((await File.ReadAllBytesAsync(path)).SequenceEqual(before)).IsTrue();
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task Read_FormulaWithoutUsableValue_Fails(bool excelError)
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var path = Path.Combine(directory.FullName, "draft.xlsx");
            await MappingWorkbook.WriteDraftAsync(path,
                [new SourceUser(Guid.NewGuid(), "First", "first@example.com", false)], false);
            using (var document = SpreadsheetDocument.Open(path, true))
            {
                var row = document.WorkbookPart!.WorksheetParts.Single().Worksheet!
                    .GetFirstChild<SheetData>()!.Elements<Row>().Skip(1).Single();
                Replace(row, "B2", new Cell
                {
                    CellReference = "B2", DataType = excelError ? CellValues.Error : CellValues.String,
                    CellFormula = new CellFormula("LOOKUP()"),
                    CellValue = excelError ? new CellValue("#N/A") : null
                });
            }
            await Assert.That(() => MappingWorkbook.Read(path))
                .Throws<MappingFileException>()
                .WithMessageContaining("Row 2");
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Test]
    public async Task Read_IgnoredRowDoesNotRequireFormulaCache()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var path = Path.Combine(directory.FullName, "draft.xlsx");
            await MappingWorkbook.WriteDraftAsync(path,
                [new SourceUser(Guid.NewGuid(), "First", "first@example.com", false)], false);
            using (var document = SpreadsheetDocument.Open(path, true))
            {
                var row = document.WorkbookPart!.WorksheetParts.Single().Worksheet!
                    .GetFirstChild<SheetData>()!.Elements<Row>().Skip(1).Single();
                Replace(row, "B2", new Cell
                {
                    CellReference = "B2", DataType = CellValues.String, CellFormula = new CellFormula("LOOKUP()")
                });
                Replace(row, "C2", TextCell("C2", "Yes"));
            }
            var result = MappingWorkbook.Read(path);
            await Assert.That(result.Included).IsEmpty();
            await Assert.That(result.Ignored.Single()).Contains("first@example.com");
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Test]
    public async Task WriteDraft_ExistingFileAndCancellation_PreserveFile()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var path = Path.Combine(directory.FullName, "draft.xlsx");
            await File.WriteAllTextAsync(path, "original");
            var users = new[] { new SourceUser(Guid.NewGuid(), "First", "first@example.com", false) };
            await Assert.That(async () => await MappingWorkbook.WriteDraftAsync(path, users, false)).Throws<IOException>();
            using var cancellation = new CancellationTokenSource();
            await cancellation.CancelAsync();
            await Assert.That(async () => await MappingWorkbook.WriteDraftAsync(path, users, true, cancellationToken: cancellation.Token))
                .Throws<OperationCanceledException>();
            await Assert.That(await File.ReadAllTextAsync(path)).IsEqualTo("original");
            await Assert.That(Directory.GetFiles(directory.FullName)).Count().IsEqualTo(1);
        }
        finally
        {
            directory.Delete(true);
        }
    }

    private static Cell TextCell(string reference, string value) =>
        new()
        {
            CellReference = reference, DataType = CellValues.InlineString,
            InlineString = new InlineString(new List<OpenXmlElement> { new Text(value) })
        };

    private static void Replace(Row row, string reference, Cell replacement)
    {
        var existing = row.Elements<Cell>().Single(cell => cell.CellReference?.Value == reference);
        row.ReplaceChild(replacement, existing);
    }
}
