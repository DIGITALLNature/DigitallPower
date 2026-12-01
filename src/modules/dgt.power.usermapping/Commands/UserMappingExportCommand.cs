// SPDX-FileCopyrightText: DIGITALL Nature
// SPDX-License-Identifier: MS-RL

using System.Xml;
using dgt.power.common;
using dgt.power.usermapping.Logic;
using DocumentFormat.OpenXml.Packaging;
using Spectre.Console;

namespace dgt.power.usermapping.Commands;

// ReSharper disable once ClassNeverInstantiated.Global — instantiated by Spectre.Console.Cli through DI.
public sealed class UserMappingExportCommand(ICommandSpanFactory spans, IAnsiConsole console)
    : PowerCommand<UserMappingExportSettings>(spans, console)
{
    protected override async Task<bool> RunAsync(UserMappingExportSettings settings, CancellationToken cancellationToken)
    {
        var validation = settings.Validate();
        if (!validation.Successful)
        {
            Console.MarkupLine($"[red]{validation.Message?.EscapeMarkup()}[/]");
            return false;
        }
        try
        {
            var input = Path.GetFullPath(settings.Input!);
            var output = Path.GetFullPath(settings.Output!);
            MappingPaths.ValidateExport(input, output, settings.Overwrite);
            IReadOnlyList<MappingRow> rows;
            if (string.Equals(Path.GetExtension(input), ".csv", StringComparison.OrdinalIgnoreCase))
            {
                rows = MappingCsv.Parse(await File.ReadAllTextAsync(input, cancellationToken), cancellationToken);
            }
            else
            {
                var workbook = MappingWorkbook.Read(input, cancellationToken);
                rows = workbook.Included;
                foreach (var ignored in workbook.Ignored)
                {
                    Console.MarkupLine($"Ignored: {ignored.EscapeMarkup()}");
                }
            }

            var errors = MappingValidation.Validate(rows, cancellationToken);
            if (errors.Count > 0)
            {
                foreach (var error in errors)
                {
                    Console.MarkupLine($"[red]{error.EscapeMarkup()}[/]");
                }
                return false;
            }
            await MappingCsv.WriteAsync(output, rows, settings.Overwrite, cancellationToken);
            Console.MarkupLine($"[green]Exported mapping to '{output.EscapeMarkup()}'.[/] Validate it with Microsoft; destination accounts and licenses were not checked.");
            return true;
        }
        catch (Exception exception) when (IsInputOrOutputFailure(exception))
        {
            Console.MarkupLine($"[red]User mapping export failed: {exception.Message.EscapeMarkup()}[/]");
            return false;
        }
    }

    private static bool IsInputOrOutputFailure(Exception exception) => exception switch
    {
        MappingFileException => true,
        IOException => true,
        UnauthorizedAccessException => true,
        OpenXmlPackageException => true,
        XmlException => true,
        _ => false
    };
}
