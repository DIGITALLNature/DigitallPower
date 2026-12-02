// SPDX-FileCopyrightText: DIGITALL Nature
// SPDX-License-Identifier: MS-RL

using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace dgt.power.usermapping.Logic;

public static class MappingWorkbook
{
    private const string SheetName = "Mapping";

    public static Task WriteDraftAsync(string path, IEnumerable<SourceUser> users, bool overwrite,
        OwnershipReviewResult? ownership = null, AssignmentReviewResult? assignments = null,
        bool businessUnit = false, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(users);
        return WriteDraftCoreAsync(path, users, overwrite, ownership, assignments, businessUnit, cancellationToken);
    }

    private static async Task WriteDraftCoreAsync(string path, IEnumerable<SourceUser> users, bool overwrite,
        OwnershipReviewResult? ownership, AssignmentReviewResult? assignments, bool businessUnit,
        CancellationToken cancellationToken)
    {
        var fullPath = Path.GetFullPath(path);
        if (!overwrite && File.Exists(fullPath))
        {
            throw new IOException($"Output file '{fullPath}' already exists. Use --overwrite to replace it.");
        }

        using var buffer = new MemoryStream();
        using (var document = SpreadsheetDocument.Create(buffer, SpreadsheetDocumentType.Workbook, true))
        {
            var workbookPart = document.AddWorkbookPart();
            workbookPart.Workbook = new Workbook();
            var worksheetPart = workbookPart.AddNewPart<WorksheetPart>();
            var data = new SheetData();
            worksheetPart.Worksheet = new Worksheet();
            worksheetPart.Worksheet.AppendChild(data);
            workbookPart.Workbook.AppendChild(new Sheets()).AppendChild(new Sheet
            {
                Id = workbookPart.GetIdOfPart(worksheetPart),
                SheetId = 1,
                Name = SheetName
            });
            var headers = new List<string> { "Source", "Destination", "Ignore", "Name", "Disabled" };
            if (ownership is not null)
            {
                headers.Add("Observed ownership");
            }
            if (assignments?.Roles is not null)
            {
                headers.Add("Security roles");
            }
            if (assignments?.Teams is not null)
            {
                headers.Add("Teams");
            }
            if (businessUnit)
            {
                headers.Add("Business unit");
            }
            data.AppendChild(CreateRow(1, headers));
            uint number = 2;
            foreach (var user in users)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var values = new List<string> {
                    user.Source, "", "No", user.Name ?? "",
                    user.Disabled switch { true => "Yes", false => "No", null => "Unknown" }
                };
                if (ownership is not null)
                {
                    values.Add(ownership.Observed.TryGetValue(user.Id, out var tables) ? string.Join(", ", tables) : "");
                }
                if (assignments?.Roles is not null)
                {
                    values.Add(string.Join(", ", assignments.Roles[user.Id]));
                }
                if (assignments?.Teams is not null)
                {
                    var teams = assignments.Teams[user.Id];
                    var names = string.Join(", ", teams.Names);
                    var count = teams.AccessTeamCount switch
                    {
                        0 => "",
                        1 => "(1 additional access team)",
                        _ => $"({teams.AccessTeamCount} additional access teams)"
                    };
                    values.Add(names.Length > 0 && count.Length > 0 ? $"{names} {count}" : names + count);
                }
                if (businessUnit)
                {
                    values.Add(user.BusinessUnit ?? throw new MappingFileException($"Business unit name is unavailable for user {user.Id}."));
                }
                data.AppendChild(CreateRow(number++, values));
            }
            workbookPart.Workbook.Save();
        }

        cancellationToken.ThrowIfCancellationRequested();
        var directory = Path.GetDirectoryName(fullPath) ?? Environment.CurrentDirectory;
        Directory.CreateDirectory(directory);
        var temporary = Path.Combine(directory, $".{Path.GetFileName(fullPath)}.{Guid.NewGuid():N}.tmp");
        try
        {
            buffer.Position = 0;
            await using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                await buffer.CopyToAsync(output, cancellationToken);
                await output.FlushAsync(cancellationToken);
            }
            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporary, fullPath, overwrite);
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }

    public static WorkbookMappings Read(string path, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        cancellationToken.ThrowIfCancellationRequested();
        using var document = SpreadsheetDocument.Open(path, false);
        var workbook = document.WorkbookPart ?? throw new MappingFileException("Workbook has no workbook part.");
        var sharedStrings = workbook.SharedStringTablePart?.SharedStringTable?.Elements<SharedStringItem>()
            .Select(item => item.InnerText).ToArray();
        var sheets = workbook.Workbook?.Sheets?.Elements<Sheet>()
            .Where(sheet => string.Equals(sheet.Name?.Value, SheetName, StringComparison.Ordinal))
            .ToArray() ?? [];
        if (sheets.Length != 1 || sheets[0].Id?.Value is not { } relationshipId ||
            workbook.GetPartById(relationshipId) is not WorksheetPart worksheet)
        {
            throw new MappingFileException("Workbook must contain exactly one Mapping worksheet.");
        }

        var rows = worksheet.Worksheet?.GetFirstChild<SheetData>()?.Elements<Row>().ToArray()
            ?? throw new MappingFileException("Mapping worksheet has no sheet data.");
        if (rows.Length == 0)
        {
            throw new MappingFileException("Mapping worksheet has no header row.");
        }

        var headerCells = CellsByColumn(rows[0]);
        var headers = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var (column, cell) in headerCells)
        {
            var header = ReadValue(cell, sharedStrings, 1);
            if (!string.IsNullOrEmpty(header) && !headers.TryAdd(header, column))
            {
                throw new MappingFileException($"Mapping worksheet has duplicate header '{header}'.");
            }
        }
        if (!headers.TryGetValue("Source", out var sourceColumn) ||
            !headers.TryGetValue("Destination", out var destinationColumn) ||
            !headers.TryGetValue("Ignore", out var ignoreColumn))
        {
            throw new MappingFileException("Mapping worksheet requires Source, Destination and Ignore headers.");
        }

        var included = new List<MappingRow>();
        var ignored = new List<string>();
        foreach (var row in rows.Skip(1))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var number = checked((int)(row.RowIndex?.Value ??
                throw new MappingFileException("Mapping worksheet contains a row without an index.")));
            var cells = CellsByColumn(row);
            var ignore = GetValue(cells, ignoreColumn, sharedStrings, number);
            if (string.Equals(ignore, "yes", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(ignore, "true", StringComparison.OrdinalIgnoreCase) || ignore == "1")
            {
                var source = "";
                if (cells.TryGetValue(sourceColumn, out var sourceCell) &&
                    sourceCell.DataType?.Value != CellValues.Error &&
                    (sourceCell.CellFormula is null || !string.IsNullOrEmpty(sourceCell.CellValue?.Text)))
                {
                    source = ReadValue(sourceCell, sharedStrings, number);
                }
                ignored.Add(string.IsNullOrEmpty(source) ? $"Row {number}" : $"Row {number}: {source}");
                continue;
            }
            var include = string.IsNullOrEmpty(ignore) || ignore == "0" ||
                string.Equals(ignore, "no", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(ignore, "false", StringComparison.OrdinalIgnoreCase);
            if (!include)
            {
                throw new MappingFileException($"Row {number}: Ignore must be yes or no.");
            }

            included.Add(new MappingRow(number, GetValue(cells, sourceColumn, sharedStrings, number),
                GetValue(cells, destinationColumn, sharedStrings, number)));
        }
        return new WorkbookMappings(included, ignored);
    }

    private static Row CreateRow(uint number, List<string> values)
    {
        const int maxCellLength = 32767;
        var row = new Row { RowIndex = number };
        for (var index = 0; index < values.Count; index++)
        {
            var value = values[index];
            if (value.Length > maxCellLength)
            {
                if (index == 0)
                {
                    throw new MappingFileException($"Row {number}: Source exceeds Excel's {maxCellLength}-character cell limit.");
                }
                var length = maxCellLength - 3;
                if (char.IsHighSurrogate(value[length - 1]) && char.IsLowSurrogate(value[length]))
                {
                    length--;
                }
                value = string.Concat(value.AsSpan(0, length), "...");
            }
            row.AppendChild(new Cell
            {
                CellReference = $"{(char)('A' + index)}{number}",
                DataType = CellValues.InlineString,
                InlineString = new InlineString(new List<OpenXmlElement>
                {
                    new Text(value) { Space = SpaceProcessingModeValues.Preserve }
                })
            });
        }
        return row;
    }

    private static Dictionary<int, Cell> CellsByColumn(Row row)
    {
        var cells = new Dictionary<int, Cell>();
        foreach (var cell in row.Elements<Cell>())
        {
            var reference = cell.CellReference?.Value;
            var column = 0;
            var position = 0;
            while (reference is not null && position < reference.Length && reference[position] is >= 'A' and <= 'Z')
            {
                column = checked(column * 26 + reference[position++] - 'A' + 1);
            }
            if (column == 0 || reference is null || position == reference.Length)
            {
                throw new MappingFileException("Mapping worksheet contains an invalid cell reference.");
            }
            if (!uint.TryParse(reference.AsSpan(position), NumberStyles.None, CultureInfo.InvariantCulture, out var number) ||
                number != row.RowIndex?.Value || !cells.TryAdd(column, cell))
            {
                throw new MappingFileException("Mapping worksheet contains an invalid or duplicate cell reference.");
            }
        }
        return cells;
    }

    private static string GetValue(Dictionary<int, Cell> cells, int column, IReadOnlyList<string>? sharedStrings, int row) =>
        cells.TryGetValue(column, out var cell) ? ReadValue(cell, sharedStrings, row) : "";

    private static string ReadValue(Cell cell, IReadOnlyList<string>? sharedStrings, int row)
    {
        if (cell.DataType?.Value == CellValues.Error)
        {
            throw new MappingFileException($"Row {row}: cell {cell.CellReference} contains an Excel error.");
        }
        if (cell.CellFormula is not null &&
            (cell.CellValue is null ||
             (string.IsNullOrEmpty(cell.CellValue.Text) && cell.DataType?.Value != CellValues.String)))
        {
            throw new MappingFileException($"Row {row}: formula in {cell.CellReference} has no saved value.");
        }
        if (cell.DataType?.Value == CellValues.InlineString)
        {
            return cell.InlineString?.InnerText ?? "";
        }
        if (cell.DataType?.Value == CellValues.SharedString)
        {
            if (!int.TryParse(cell.CellValue?.Text, NumberStyles.None, CultureInfo.InvariantCulture, out var index) ||
                sharedStrings is null || index < 0 || index >= sharedStrings.Count)
            {
                throw new MappingFileException($"Row {row}: cell {cell.CellReference} has an invalid shared string.");
            }
            return sharedStrings[index];
        }
        return cell.CellValue?.Text ?? "";
    }
}
