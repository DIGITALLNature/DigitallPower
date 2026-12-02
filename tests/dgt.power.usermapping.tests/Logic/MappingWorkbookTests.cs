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
    [Arguments(true, 0, "Owner, Group")]
    [Arguments(true, 1, "Owner, Group (1 additional access team)")]
    [Arguments(true, 2, "Owner, Group (2 additional access teams)")]
    [Arguments(false, 2, "(2 additional access teams)")]
    public async Task Draft_TeamReview_ShowsNamesAndAccessTeamCount(bool hasNamedTeams, int count, string expected)
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var user = new SourceUser(Guid.NewGuid(), "Example", "user@example.com", false);
            var assignments = new AssignmentReviewResult(null,
                new Dictionary<Guid, TeamReview> { [user.Id] = new(hasNamedTeams ? ["Owner", "Group"] : [], count) });
            var path = Path.Combine(directory.FullName, "draft.xlsx");

            await MappingWorkbook.WriteDraftAsync(path, [user], false, assignments: assignments);

            using var document = SpreadsheetDocument.Open(path, false);
            var cell = document.WorkbookPart!.WorksheetParts.Single().Worksheet!
                .Descendants<Cell>().Single(item => item.CellReference == "F2");
            await Assert.That(cell.InlineString!.InnerText).IsEqualTo(expected);
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Test]
    [Arguments(32767)]
    [Arguments(32768)]
    public async Task Draft_WithManyTeams_DoesNotExceedExcelCellLimit(int length)
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var user = new SourceUser(Guid.NewGuid(), "Example", "user@example.com", false);
            var teams = Enumerable.Range(0, 327)
                .Select(index => $"Team{index:0000}".PadRight(98, 'x')).ToList();
            teams.Add(new string('y', length - string.Join(", ", teams).Length - 2));
            await Assert.That(string.Join(", ", teams).Length).IsEqualTo(length);
            var assignments = new AssignmentReviewResult(null,
                new Dictionary<Guid, TeamReview> { [user.Id] = new(teams, 0) });
            var path = Path.Combine(directory.FullName, "draft.xlsx");

            await MappingWorkbook.WriteDraftAsync(path, [user], false, assignments: assignments);

            using var document = SpreadsheetDocument.Open(path, false);
            var cell = document.WorkbookPart!.WorksheetParts.Single().Worksheet!
                .Descendants<Cell>().Single(item => item.CellReference == "F2");
            var value = string.Join(", ", teams);
            var expected = length > 32767 ? value[..32764] + "..." : value;
            await Assert.That(cell.InlineString!.InnerText).IsEqualTo(expected);
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Test]
    public async Task Draft_ReviewCellEndingInsideSurrogatePair_PreservesUnicode()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var user = new SourceUser(Guid.NewGuid(), "Example", "user@example.com", false);
            var role = new string('x', 32763) + "\U0001F600" + "yyy";
            var assignments = new AssignmentReviewResult(
                new Dictionary<Guid, IReadOnlyList<string>> { [user.Id] = [role] }, null);
            var path = Path.Combine(directory.FullName, "draft.xlsx");

            await MappingWorkbook.WriteDraftAsync(path, [user], false, assignments: assignments);

            using var document = SpreadsheetDocument.Open(path, false);
            var cell = document.WorkbookPart!.WorksheetParts.Single().Worksheet!
                .Descendants<Cell>().Single(item => item.CellReference == "F2");
            await Assert.That(cell.InlineString!.InnerText).IsEqualTo(new string('x', 32763) + "...");
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Test]
    public async Task Draft_SourceExceedingCellLimit_FailsWithoutReplacingFile()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var user = new SourceUser(Guid.NewGuid(), "Example", new string('x', 32768), false);
            var path = Path.Combine(directory.FullName, "draft.xlsx");
            await File.WriteAllTextAsync(path, "original");

            await Assert.That(async () => await MappingWorkbook.WriteDraftAsync(path, [user], true))
                .Throws<MappingFileException>().WithMessageContaining("Source");
            await Assert.That(await File.ReadAllTextAsync(path)).IsEqualTo("original");
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Test]
    public async Task Draft_SourceAtCellLimit_IsPreserved()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var source = new string('x', 32767);
            var user = new SourceUser(Guid.NewGuid(), "Example", source, false);
            var path = Path.Combine(directory.FullName, "draft.xlsx");

            await MappingWorkbook.WriteDraftAsync(path, [user], false);

            using var document = SpreadsheetDocument.Open(path, false);
            var cell = document.WorkbookPart!.WorksheetParts.Single().Worksheet!
                .Descendants<Cell>().Single(item => item.CellReference == "A2");
            await Assert.That(cell.InlineString!.InnerText).IsEqualTo(source);
        }
        finally
        {
            directory.Delete(true);
        }
    }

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
    public async Task Draft_ReviewColumnsAreOptional()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var user = new SourceUser(Guid.NewGuid(), "First", "first@example.com", false, "North");
            var path = Path.Combine(directory.FullName, "draft.xlsx");
            var assignments = new AssignmentReviewResult(
                new Dictionary<Guid, IReadOnlyList<string>> { [user.Id] = ["Direct", "Team role *"] }, null);
            await MappingWorkbook.WriteDraftAsync(path, [user], false, assignments: assignments, businessUnit: true);
            using var document = SpreadsheetDocument.Open(path, false);
            var rows = document.WorkbookPart!.WorksheetParts.Single().Worksheet!
                .GetFirstChild<SheetData>()!.Elements<Row>().ToArray();
            await Assert.That(rows[0].Elements<Cell>().Select(cell => cell.InlineString!.InnerText))
                .IsEquivalentTo(["Source", "Destination", "Ignore", "Name", "Disabled", "Security roles", "Business unit"]);
            await Assert.That(rows[1].Elements<Cell>().Single(cell => cell.CellReference == "F2").InlineString!.InnerText)
                .IsEqualTo("Direct, Team role *");
            await Assert.That(rows[1].Elements<Cell>().Single(cell => cell.CellReference == "G2").InlineString!.InnerText)
                .IsEqualTo("North");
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
    [Arguments("A2", "Source")]
    [Arguments("B2", "Destination")]
    [Arguments("C2", "Ignore")]
    public async Task Read_EmptyStringFormulaCache_IsAcceptedAndValidated(string reference, string field)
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
                Replace(row, "B2", TextCell("B2", "target@example.com"));
                Replace(row, reference, new Cell
                {
                    CellReference = reference, DataType = CellValues.String,
                    CellFormula = new CellFormula("IF(TRUE,\"\",\"\")"), CellValue = new CellValue("")
                });
            }

            var result = MappingWorkbook.Read(path);
            await Assert.That(result.Included).Count().IsEqualTo(1);
            var errors = MappingValidation.Validate(result.Included);
            if (field == "Ignore")
            {
                await Assert.That(errors).IsEmpty();
            }
            else
            {
                await Assert.That(errors).Contains($"Row 2: {field} is required.");
            }
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Test]
    [Arguments("B2", false)]
    [Arguments("B2", true)]
    [Arguments("C2", false)]
    [Arguments("C2", true)]
    public async Task Read_FormulaWithoutUsableValue_Fails(string reference, bool excelError)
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
                Replace(row, reference, new Cell
                {
                    CellReference = reference, DataType = excelError ? CellValues.Error : CellValues.String,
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
    public async Task Read_FormulaWithEmptyNumericCache_Fails()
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
                Replace(row, "C2", new Cell
                {
                    CellReference = "C2", DataType = CellValues.Number,
                    CellFormula = new CellFormula("1"), CellValue = new CellValue("")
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
            var token = cancellation.Token;
            await cancellation.CancelAsync();
            await Assert.That(async () => await MappingWorkbook.WriteDraftAsync(path, users, true, cancellationToken: token))
                .Throws<OperationCanceledException>();
            await Assert.That(await File.ReadAllTextAsync(path, CancellationToken.None)).IsEqualTo("original");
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
