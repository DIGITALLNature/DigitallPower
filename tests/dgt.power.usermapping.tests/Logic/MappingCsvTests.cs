// SPDX-FileCopyrightText: DIGITALL Nature
// SPDX-License-Identifier: MS-RL

using dgt.power.usermapping.Logic;

namespace dgt.power.usermapping.tests.Logic;

public class MappingCsvTests
{
    [Test]
    public async Task WriteDraft_UsesSourceIdentifiersAndEmptyDestinations()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var path = Path.Combine(directory.FullName, "draft.csv");
            await MappingCsv.WriteDraftAsync(path, [
                new SourceUser(Guid.NewGuid(), "Example", "first@example.com", false),
                new SourceUser(Guid.NewGuid(), "Disabled", "second@example.com", true)
            ], false);
            await Assert.That(await File.ReadAllTextAsync(path))
                .IsEqualTo("Source,Destination\r\nfirst@example.com,\r\nsecond@example.com,\r\n");
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Test]
    public async Task WriteAndParse_QuotedUnicodeAndMultiline_RoundTrips()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var path = Path.Combine(directory.FullName, "draft.csv");
            var input = new[] { new MappingRow(2, "üser,\"one\"\r\nnext", "") };

            await MappingCsv.WriteAsync(path, input, false);
            var text = await File.ReadAllTextAsync(path);
            var parsed = MappingCsv.Parse(text);

            await Assert.That(text).IsEqualTo("Source,Destination\r\n\"üser,\"\"one\"\"\r\nnext\",\r\n");
            await Assert.That(parsed.Single()).IsEqualTo(input[0]);
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Test]
    [Arguments("Source,Destination\nuser", "row 2")]
    [Arguments("Source,Destination\n\"user,other", "row 2")]
    [Arguments("Source,Destination\n\"user\"x,other", "row 2")]
    [Arguments("source,Destination\n", "header")]
    [Arguments("Source,Destination\n\n", "row 2")]
    public async Task Parse_MalformedInput_FailsWithDiagnostic(string input, string diagnostic)
    {
        await Assert.That(() => MappingCsv.Parse(input))
            .Throws<MappingFileException>()
            .WithMessageContaining(diagnostic);
    }

    [Test]
    public async Task Write_ExistingOutputAndCancellation_PreserveFile()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var path = Path.Combine(directory.FullName, "draft.csv");
            await File.WriteAllTextAsync(path, "original");
            var rows = new[] { new MappingRow(2, "user@example.com", "") };
            await Assert.That(async () => await MappingCsv.WriteAsync(path, rows, false))
                .Throws<IOException>();
            using var cancellation = new CancellationTokenSource();
            var token = cancellation.Token;
            await cancellation.CancelAsync();
            await Assert.That(async () => await MappingCsv.WriteAsync(path, rows, true, token))
                .Throws<OperationCanceledException>();
            await Assert.That(await File.ReadAllTextAsync(path, CancellationToken.None)).IsEqualTo("original");
            await Assert.That(Directory.GetFiles(directory.FullName)).Count().IsEqualTo(1);
        }
        finally
        {
            directory.Delete(true);
        }
    }
}
