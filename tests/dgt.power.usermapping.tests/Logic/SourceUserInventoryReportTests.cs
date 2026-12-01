// SPDX-FileCopyrightText: DIGITALL Nature
// SPDX-License-Identifier: MS-RL

using dgt.power.usermapping.Logic;
using Spectre.Console.Testing;

namespace dgt.power.usermapping.tests.Logic;

public class SourceUserInventoryReportTests
{
    [Test]
    public async Task Write_ReportsExclusionsAndEscapesUserProvidedMarkup()
    {
        using var console = new TestConsole();
        console.Profile.Width = 200;
        var id = Guid.NewGuid();

        SourceUserInventoryReport.Write(console,
            [new SourceUser(Guid.NewGuid(), "[green]Name[/]", "[source]@example.com", true)],
            [new ExcludedSourceUser(id, "[red]Deleted[/]", ["directory account is soft-deleted"]),
                new ExcludedSourceUser(Guid.NewGuid(), "Missing", ["Windows Live ID is missing", "directory state is unknown"]),
                new ExcludedSourceUser(Guid.NewGuid(), "Not found", ["directory account was not found"])]);

        await Assert.That(console.Output).Contains("[green]Name[/] ([source]@example.com, disabled)");
        await Assert.That(console.Output).Contains($"[red]Deleted[/] ({id}): directory account is soft-deleted");
        await Assert.That(console.Output).Contains("Windows Live ID is missing; directory state is unknown");
        await Assert.That(console.Output).Contains("directory account was not found");
        await Assert.That(console.Output).Contains("may be stale");
    }
}
