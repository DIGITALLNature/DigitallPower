// SPDX-FileCopyrightText: DIGITALL Nature
// SPDX-License-Identifier: MS-RL

using Spectre.Console;

namespace dgt.power.usermapping.Logic;

public static class OwnershipReviewReport
{
    public static void Write(IAnsiConsole console, IReadOnlyList<SourceUser> users, OwnershipReviewResult result)
    {
        ArgumentNullException.ThrowIfNull(console);
        ArgumentNullException.ThrowIfNull(users);
        ArgumentNullException.ThrowIfNull(result);
        console.MarkupLine("Ownership review covers only records visible to the source connection; unobserved ownership is not proof of absence.");
        console.MarkupLine($"Tables queried successfully (visible records only): {string.Join(", ", result.CheckedTables).EscapeMarkup()}");
        foreach (var (table, reason) in result.IncompleteTables)
        {
            console.MarkupLine($"[yellow]Not fully checked: {table.EscapeMarkup()}: {reason.EscapeMarkup()}[/]");
        }
        foreach (var user in users)
        {
            if (result.Observed.TryGetValue(user.Id, out var tables))
            {
                console.MarkupLine($"Observed owner: {user.Source.EscapeMarkup()} ({string.Join(", ", tables).EscapeMarkup()})");
            }
        }
    }
}
