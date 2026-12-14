// Copyright (c) DIGITALL Nature. All rights reserved

using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Spreadsheet;
using System.IO.Compression;
using System.Xml;

namespace dgt.power.documenttemplates.Logic;

public static class DocumentPackage
{
    private const int MaximumPackageSizeBytes = 64 * 1024 * 1024;
    private const int MaximumEntryCount = 4096;
    private const long MaximumExpandedSizeBytes = 128L * 1024 * 1024;
    private const long MaximumExpandedXmlBytes = 16L * 1024 * 1024;

    public static string ResolveFile(string manifestPath, string relativeFile)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(manifestPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(relativeFile);
        if (Path.IsPathRooted(relativeFile) || relativeFile.Contains('\\', StringComparison.Ordinal) ||
            relativeFile.Contains(':', StringComparison.Ordinal))
            throw new InvalidDataException($"Document path must be relative: '{relativeFile}'.");
        var root = ResolveLinks(Path.GetDirectoryName(Path.GetFullPath(manifestPath))!);
        var candidate = ResolveLinks(Path.GetFullPath(Path.Combine(root, relativeFile)));
        if (!IsWithin(root, candidate))
        {
            root = CanonicalizeExistingPath(root);
            candidate = CanonicalizeExistingPath(candidate);
        }
        if (!IsWithin(root, candidate) || !File.Exists(candidate))
            throw new InvalidDataException($"Document is missing or escapes the manifest directory: '{relativeFile}'.");
        return candidate;
    }

    private static bool IsWithin(string root, string candidate) =>
        candidate.StartsWith(root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.Ordinal);

    private static string CanonicalizeExistingPath(string path)
    {
        var current = Path.GetPathRoot(path)!;
        var components = path[current.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries);
        if (OperatingSystem.IsWindows())
            current = current.ToUpperInvariant();
        foreach (var component in components)
        {
            var next = Path.Combine(current, component);
            if (!Directory.Exists(current) || (!Directory.Exists(next) && !File.Exists(next)))
                return path;
            var entries = Directory.EnumerateFileSystemEntries(current).ToArray();
            // Prefer exact names so distinct case-sensitive directories never collapse.
            var exact = Array.Find(entries, entry => Path.GetFileName(entry) == component);
            if (exact is not null)
                current = exact;
            else
            {
                var matches = entries.Where(entry => string.Equals(Path.GetFileName(entry), component,
                    StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
                current = matches.Length == 1 ? matches[0]
                    : throw new InvalidDataException($"Cannot resolve unambiguous filesystem casing for '{next}'.");
            }
        }
        return current;
    }

    private static string ResolveLinks(string path)
    {
        var current = Path.GetPathRoot(path)!;
        foreach (var component in path[current.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            current = Path.Combine(current, component);
            FileSystemInfo info = Directory.Exists(current) ? new DirectoryInfo(current) : new FileInfo(current);
            if (info.LinkTarget is not null)
                current = info.ResolveLinkTarget(true)?.FullName ??
                          throw new InvalidDataException($"Unresolvable symbolic link '{current}'.");
        }
        return Path.GetFullPath(current);
    }

    internal static async Task<byte[]> ReadFileAsync(string path, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read,
            81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
        ValidatePackageSize(stream.Length);

        var bytes = GC.AllocateUninitializedArray<byte>((int)stream.Length);
        await stream.ReadExactlyAsync(bytes.AsMemory(), cancellationToken);
        var trailingByte = new byte[1];
        if (await stream.ReadAsync(trailingByte.AsMemory(), cancellationToken) != 0)
            throw new InvalidDataException("Document package changed while being read and exceeds the size limit.");
        return bytes;
    }

    public static void Validate(byte[] bytes, string documentType)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        ValidatePackageSize(bytes.LongLength);
        using var stream = new MemoryStream(bytes, false);
        try
        {
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Read, true))
            {
                if (archive.Entries.Count > MaximumEntryCount)
                    throw new InvalidDataException($"Document package exceeds the maximum of {MaximumEntryCount} entries.");

                var names = new HashSet<string>(StringComparer.Ordinal);
                long expandedSize = 0;
                long expandedXmlSize = 0;
                foreach (var entry in archive.Entries)
                {
                    if (!names.Add(entry.FullName))
                        throw new InvalidDataException($"Duplicate package part '{entry.FullName}'.");

                    if (entry.Length > MaximumExpandedSizeBytes - expandedSize)
                        throw new InvalidDataException(
                            $"Document package exceeds the maximum expanded size of {MaximumExpandedSizeBytes / 1024 / 1024} MiB.");
                    expandedSize += entry.Length;

                    var isXml = entry.FullName.EndsWith(".xml", StringComparison.Ordinal)
                                || entry.FullName.EndsWith(".rels", StringComparison.Ordinal);
                    if (!isXml)
                        continue;

                    if (entry.Length > MaximumExpandedXmlBytes - expandedXmlSize)
                        throw new InvalidDataException(
                            $"Document package exceeds the maximum expanded XML size of {MaximumExpandedXmlBytes / 1024 / 1024} MiB.");
                    expandedXmlSize += entry.Length;

                    using var input = entry.Open();
                    using var reader = XmlReader.Create(input, new XmlReaderSettings
                    {
                        DtdProcessing = DtdProcessing.Prohibit,
                        XmlResolver = null
                    });
                    var hasRootElement = false;
                    while (reader.Read())
                    {
                        if (reader.NodeType == XmlNodeType.Element && reader.Depth == 0)
                            hasRootElement = true;
                    }
                    if (!hasRootElement)
                        throw new InvalidDataException($"Package part '{entry.FullName}' has no root element.");
                }
            }
            stream.Position = 0;
            if (documentType == "word")
            {
                using var package = WordprocessingDocument.Open(stream, false);
                if (package is not
                    {
                        DocumentType: WordprocessingDocumentType.Document,
                        MainDocumentPart.Document.Body: not null
                    })
                    throw new InvalidDataException("Expected a DOCX document with a main document body.");
                foreach (var part in package.MainDocumentPart.HeaderParts)
                    _ = part.Header ?? throw new InvalidDataException("Invalid Word header.");
                foreach (var part in package.MainDocumentPart.FooterParts)
                    _ = part.Footer ?? throw new InvalidDataException("Invalid Word footer.");
            }
            else if (documentType == "excel")
            {
                using var package = SpreadsheetDocument.Open(stream, false);
                if (package.DocumentType != SpreadsheetDocumentType.Workbook ||
                    package.WorkbookPart?.Workbook?.Sheets is null ||
                    (!package.WorkbookPart.WorksheetParts.Any() && !package.WorkbookPart.ChartsheetParts.Any()))
                    throw new InvalidDataException("Expected an XLSX workbook with worksheets or chart sheets.");
                foreach (var part in package.WorkbookPart.WorksheetParts)
                    _ = part.Worksheet ?? throw new InvalidDataException("Invalid Excel worksheet.");
                foreach (var part in package.WorkbookPart.ChartsheetParts)
                    _ = part.Chartsheet ?? throw new InvalidDataException("Invalid Excel chart sheet.");
                foreach (var sheet in package.WorkbookPart.Workbook.Sheets.Elements<Sheet>())
                    if (sheet.Id?.Value is not { } relationshipId ||
                        package.WorkbookPart.GetPartById(relationshipId) is not (WorksheetPart or ChartsheetPart))
                        throw new InvalidDataException("Excel sheet references a missing worksheet or chart sheet.");
            }
            else
                throw new InvalidDataException($"Unsupported document type '{documentType}'.");
        }
        catch (Exception exception) when (exception is OpenXmlPackageException or FileFormatException or XmlException)
        {
            throw new InvalidDataException($"Invalid {documentType} package.", exception);
        }
    }

    private static void ValidatePackageSize(long size)
    {
        if (size > MaximumPackageSizeBytes)
            throw new InvalidDataException(
                $"Document package exceeds the maximum compressed size of {MaximumPackageSizeBytes / 1024 / 1024} MiB.");
    }
}
