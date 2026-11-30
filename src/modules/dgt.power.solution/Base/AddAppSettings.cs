// SPDX-FileCopyrightText: DIGITALL Nature
// SPDX-License-Identifier: MS-RL

using System.ComponentModel;
using Spectre.Console.Cli;

namespace dgt.power.solution.Base;

public class AddAppSettings : SolutionSettings
{
    [CommandArgument(0, "<Target>")]
    [Description("The unique name of the unmanaged target solution")]
    public string Target { get; init; } = string.Empty;

    [CommandOption("--app <APP>")]
    [Description("The unique name of the model-driven app to add")]
    // ReSharper disable once AutoPropertyCanBeMadeGetOnly.Global — set via Spectre.Console.Cli reflection binding
    public string App { get; init; } = string.Empty;

    [CommandOption("--dry-run")]
    [Description("Resolve the target and app and print the add-and-cleanup policy without changing Dataverse")]
    public bool DryRun { get; init; }
}
