// SPDX-FileCopyrightText: DIGITALL Nature
// SPDX-License-Identifier: MS-RL

using System.ComponentModel;
using dgt.power.common;
using Spectre.Console;
using Spectre.Console.Cli;

namespace dgt.power.usermapping.Commands;

public sealed class UserMappingInitSettings : BaseProgramSettings
{
    [CommandArgument(0, "<Output>")]
    [Description("Path for the draft CSV or Excel workbook.")]
    public string? Output { get; init; }

    [CommandOption("--format <Format>")]
    [Description("Draft format: csv (default) or xlsx.")]
    [DefaultValue("csv")]
    public string Format { get; init; } = "csv";

    [CommandOption("--owners <Scope>")]
    [Description("Optionally review observed ownership in all or selected tables.")]
    public string? Owners { get; init; }

    [CommandOption("--table <LogicalName>")]
    [Description("Table to review with --owners selected; repeat for multiple tables.")]
#pragma warning disable CA1819 // Spectre.Console binds repeatable options through arrays.
    public string[]? Tables { get; init; }
#pragma warning restore CA1819

    [CommandOption("--overwrite")]
    [Description("Allow replacing an existing draft.")]
    public bool Overwrite { get; init; }

    public override ValidationResult Validate()
    {
        if (string.IsNullOrWhiteSpace(Output))
        {
            return ValidationResult.Error("An output file path is required.");
        }
        if (Format is not ("csv" or "xlsx"))
        {
            return ValidationResult.Error("--format must be csv or xlsx.");
        }
        if (!string.Equals(Path.GetExtension(Output), $".{Format}", StringComparison.OrdinalIgnoreCase))
        {
            return ValidationResult.Error($"Output must have a .{Format} extension.");
        }
        if (Owners is not (null or "all" or "selected"))
        {
            return ValidationResult.Error("--owners must be all or selected.");
        }
        if (Owners == "selected" && Tables is not { Length: > 0 })
        {
            return ValidationResult.Error("--owners selected requires at least one --table.");
        }
        if (Owners != "selected" && Tables is { Length: > 0 })
        {
            return ValidationResult.Error("--table requires --owners selected.");
        }
        if (Tables is not null && Array.Exists(Tables, table =>
                string.IsNullOrWhiteSpace(table) ||
                table.Any(character => !char.IsAsciiLetterOrDigit(character) && character != '_')))
        {
            return ValidationResult.Error("--table requires exact logical names.");
        }
        return ValidationResult.Success();
    }
}
