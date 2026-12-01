// SPDX-FileCopyrightText: DIGITALL Nature
// SPDX-License-Identifier: MS-RL

namespace dgt.power.usermapping.Logic;

public static class MappingValidation
{
    public static IReadOnlyList<string> Validate(IEnumerable<MappingRow> rows, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var errors = new List<string>();
        var sources = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var destinations = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (var row in rows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ValidateField(row.Source, "Source", row.RowNumber, sources, errors);
            ValidateField(row.Destination, "Destination", row.RowNumber, destinations, errors);
        }
        return errors;
    }

    private static void ValidateField(string value, string name, int row,
        Dictionary<string, int> seen, List<string> errors)
    {
        if (string.IsNullOrEmpty(value))
        {
            errors.Add($"Row {row}: {name} is required.");
            return;
        }

        var at = value.IndexOf('@', StringComparison.Ordinal);
        if (at <= 0 || at != value.LastIndexOf('@') || at == value.Length - 1 ||
            value.Any(character => char.IsWhiteSpace(character) || char.IsControl(character)))
        {
            errors.Add($"Row {row}: {name} must be a UPN with one @, non-empty parts, and no whitespace or control characters.");
            return;
        }
        if (seen.TryGetValue(value, out var previous))
        {
            errors.Add($"Row {row}: {name} duplicates row {previous}.");
        }
        else
        {
            seen.Add(value, row);
        }
    }
}
