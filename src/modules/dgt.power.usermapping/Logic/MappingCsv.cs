// SPDX-FileCopyrightText: DIGITALL Nature
// SPDX-License-Identifier: MS-RL

using System.Text;
using dgt.power.common.FileAccess;

namespace dgt.power.usermapping.Logic;

public static class MappingCsv
{
    public static Task WriteDraftAsync(string path, IEnumerable<SourceUser> users, bool overwrite,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(users);
        return WriteAsync(path, users.Select((user, index) => new MappingRow(index + 2, user.Source, "")),
            overwrite, cancellationToken);
    }

    public static Task WriteAsync(string path, IEnumerable<MappingRow> rows, bool overwrite,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var output = new StringBuilder("Source,Destination\r\n");
        foreach (var row in rows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            AppendField(output, row.Source);
            output.Append(',');
            AppendField(output, row.Destination);
            output.Append("\r\n");
        }
        return AtomicFileWriter.WriteAsync(path, output.ToString(), overwrite, cancellationToken);
    }

    public static IReadOnlyList<MappingRow> Parse(string content, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        var rows = new List<MappingRow>();
        var fields = new List<string>();
        var field = new StringBuilder();
        var quoted = false;
        var afterQuote = false;
        var fieldStarted = false;
        var rowNumber = 1;
        var recordStart = 1;

        void CompleteRecord()
        {
            fields.Add(field.ToString());
            if (fields.Count != 2)
            {
                throw new MappingFileException($"CSV row {recordStart} must contain exactly two fields.");
            }
            if (recordStart == 1)
            {
                if (fields[0] != "Source" || fields[1] != "Destination")
                {
                    throw new MappingFileException("CSV header must be exactly Source,Destination.");
                }
            }
            else
            {
                rows.Add(new MappingRow(recordStart, fields[0], fields[1]));
            }
            fields.Clear();
            field.Clear();
            fieldStarted = false;
            afterQuote = false;
        }

        var index = 0;
        while (index < content.Length)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var character = content[index++];
            if (quoted)
            {
                if (character == '"')
                {
                    if (index < content.Length && content[index] == '"')
                    {
                        field.Append('"');
                        index++;
                    }
                    else
                    {
                        quoted = false;
                        afterQuote = true;
                    }
                }
                else
                {
                    field.Append(character);
                    if (character == '\n' || (character == '\r' &&
                        (index == content.Length || content[index] != '\n')))
                    {
                        rowNumber++;
                    }
                }
                continue;
            }

            if (character == ',')
            {
                fields.Add(field.ToString());
                field.Clear();
                fieldStarted = false;
                afterQuote = false;
            }
            else if (character is '\r' or '\n')
            {
                CompleteRecord();
                if (character == '\r' && index < content.Length && content[index] == '\n')
                {
                    index++;
                }
                rowNumber++;
                recordStart = rowNumber;
            }
            else if (character == '"' && !fieldStarted && !afterQuote)
            {
                quoted = true;
                fieldStarted = true;
            }
            else if (character == '"' || afterQuote)
            {
                throw new MappingFileException($"Malformed CSV quoting at row {rowNumber}.");
            }
            else
            {
                fieldStarted = true;
                field.Append(character);
            }
        }

        if (quoted)
        {
            throw new MappingFileException($"Unterminated CSV quoted field at row {recordStart}.");
        }
        if (fieldStarted || afterQuote || fields.Count > 0)
        {
            CompleteRecord();
        }
        else if (recordStart == 1)
        {
            throw new MappingFileException("CSV header must be exactly Source,Destination.");
        }
        return rows;
    }

    private static void AppendField(StringBuilder output, string value)
    {
        if (value.IndexOfAny([',', '"', '\r', '\n']) < 0)
        {
            output.Append(value);
            return;
        }

        output.Append('"').Append(value.Replace("\"", "\"\"", StringComparison.Ordinal)).Append('"');
    }
}
