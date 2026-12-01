// SPDX-FileCopyrightText: DIGITALL Nature
// SPDX-License-Identifier: MS-RL

using System.ComponentModel;
using dgt.power.common;
using Spectre.Console;
using Spectre.Console.Cli;

namespace dgt.power.usermapping.Commands;

public sealed class UserMappingExportSettings : BaseProgramSettings
{
    [CommandArgument(0, "<Input>")]
    [Description("Edited CSV, XLSX, or XLSM draft.")]
    public string? Input { get; init; }

    [CommandArgument(1, "<Output>")]
    [Description("Final output path, named usermapping.csv.")]
    public string? Output { get; init; }

    [CommandOption("--overwrite")]
    [Description("Allow replacing an existing output file, except the input draft.")]
    public bool Overwrite { get; init; }

    public override ValidationResult Validate()
    {
        if (string.IsNullOrWhiteSpace(Input) || string.IsNullOrWhiteSpace(Output))
        {
            return ValidationResult.Error("Input and output file paths are required.");
        }
        if (!string.Equals(Path.GetFileName(Output), "usermapping.csv", StringComparison.Ordinal))
        {
            return ValidationResult.Error("The output file must be named exactly usermapping.csv.");
        }
        var extension = Path.GetExtension(Input);
        if (!string.Equals(extension, ".csv", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(extension, ".xlsx", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(extension, ".xlsm", StringComparison.OrdinalIgnoreCase))
        {
            return ValidationResult.Error("Input must be a .csv, .xlsx, or .xlsm draft.");
        }
        return ValidationResult.Success();
    }
}
