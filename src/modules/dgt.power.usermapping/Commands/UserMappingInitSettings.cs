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

    [CommandOption("--tables <LogicalNames>")]
    [Description("Comma-separated table logical names to review with --owners selected.")]
    public string? Tables { get; init; }

    [CommandOption("--roles")]
    [Description("Include directly and team-assigned security roles in the workbook.")]
    public bool Roles { get; init; }

    [CommandOption("--teams")]
    [Description("List owner and group teams and count access teams in the workbook, excluding default business-unit teams.")]
    public bool Teams { get; init; }

    [CommandOption("--business-unit")]
    [Description("Include each user's business unit in the workbook.")]
    public bool BusinessUnit { get; init; }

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
        if (Format != "xlsx" && (Roles || Teams || BusinessUnit))
        {
            return ValidationResult.Error("--roles, --teams and --business-unit require --format xlsx.");
        }
        if (Owners is not (null or "all" or "selected"))
        {
            return ValidationResult.Error("--owners must be all or selected.");
        }
        if (Owners == "selected" && string.IsNullOrWhiteSpace(Tables))
        {
            return ValidationResult.Error("--owners selected requires --tables.");
        }
        if (Owners != "selected" && Tables is not null)
        {
            return ValidationResult.Error("--tables requires --owners selected.");
        }
        if (Tables is not null && Array.Exists(Tables.Split(',', StringSplitOptions.TrimEntries), table =>
                string.IsNullOrWhiteSpace(table) ||
                table.Any(character => !char.IsAsciiLetterOrDigit(character) && character != '_')))
        {
            return ValidationResult.Error("--tables requires comma-separated exact logical names without empty entries.");
        }
        return ValidationResult.Success();
    }
}
