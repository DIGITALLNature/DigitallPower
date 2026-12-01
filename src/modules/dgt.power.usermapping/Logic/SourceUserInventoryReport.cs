// SPDX-FileCopyrightText: DIGITALL Nature
// SPDX-License-Identifier: MS-RL

using Spectre.Console;

namespace dgt.power.usermapping.Logic;

public static class SourceUserInventoryReport
{
    public static void Write(IAnsiConsole console, IReadOnlyList<SourceUser> users,
        IReadOnlyList<ExcludedSourceUser> excluded)
    {
        ArgumentNullException.ThrowIfNull(console);
        ArgumentNullException.ThrowIfNull(users);
        ArgumentNullException.ThrowIfNull(excluded);

        console.MarkupLine("Source directory status is stored in Dataverse and may be stale.");
        foreach (var user in users)
        {
            var name = (user.Name ?? user.Id.ToString()).EscapeMarkup();
            var status = user.Disabled switch { true => "disabled", false => "enabled", null => "status unknown" };
            console.MarkupLine($"Selected: {name} ({user.Source.EscapeMarkup()}, {status})");
        }

        foreach (var user in excluded)
        {
            var name = (user.Name ?? user.Id.ToString()).EscapeMarkup();
            var reasons = string.Join("; ", user.Reasons).EscapeMarkup();
            console.MarkupLine($"Excluded: {name} ({user.Id}): {reasons}");
        }
    }
}
