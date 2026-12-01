// SPDX-FileCopyrightText: DIGITALL Nature
// SPDX-License-Identifier: MS-RL

using dgt.power.common;
using dgt.power.usermapping.Logic;
using Spectre.Console;

namespace dgt.power.usermapping.Commands;

// ReSharper disable once ClassNeverInstantiated.Global — instantiated by Spectre.Console.Cli through DI.
public sealed class UserMappingInitCommand(ICommandSpanFactory spans, IDataverseConnection connection, IAnsiConsole console)
    : PowerCommand<UserMappingInitSettings>(spans, console)
{
    protected override async Task<bool> RunAsync(UserMappingInitSettings settings, CancellationToken cancellationToken)
    {
        var validation = settings.Validate();
        if (!validation.Successful)
        {
            Console.MarkupLine($"[red]{validation.Message?.EscapeMarkup()}[/]");
            return false;
        }
        try
        {
            var output = Path.GetFullPath(settings.Output!);
            if (Directory.Exists(output))
            {
                throw new IOException("The draft output path is a directory.");
            }
            if (File.Exists(output) && !settings.Overwrite)
            {
                throw new IOException("Output already exists. Use --overwrite to replace it.");
            }
            var service = await connection.GetServiceAsync();
            var (users, excluded) = await new SourceUserInventory(service).ReadAsync(settings.BusinessUnit, cancellationToken);
            OwnershipReviewResult? ownership = null;
            if (settings.Owners is not null)
            {
                ownership = await new OwnershipReview(service).ReadAsync(users,
                    settings.Owners == "selected" ? settings.Tables!.Split(',', StringSplitOptions.TrimEntries) : null,
                    cancellationToken);
            }
            AssignmentReviewResult? assignments = null;
            if (settings.Roles || settings.Teams)
            {
                assignments = await new AssignmentReview(service).ReadAsync(users, settings.Roles, settings.Teams, cancellationToken);
            }
            SourceUserInventoryReport.Write(Console, users, excluded);
            if (ownership is not null)
            {
                OwnershipReviewReport.Write(Console, users, ownership);
            }
            if (settings.Format == "xlsx")
            {
                await MappingWorkbook.WriteDraftAsync(output, users, settings.Overwrite, ownership,
                    assignments, settings.BusinessUnit, cancellationToken);
            }
            else
            {
                await MappingCsv.WriteDraftAsync(output, users, settings.Overwrite, cancellationToken);
            }
            Console.MarkupLine($"[green]Draft written to '{output.EscapeMarkup()}'.[/] Complete the destination UPNs before exporting; this draft is not upload-ready.");
            return true;
        }
        catch (Exception exception) when (exception is MappingFileException or IOException or UnauthorizedAccessException)
        {
            Console.MarkupLine($"[red]User mapping preparation failed: {exception.Message.EscapeMarkup()}[/]");
            return false;
        }
    }
}
