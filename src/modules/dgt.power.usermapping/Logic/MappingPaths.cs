// SPDX-FileCopyrightText: DIGITALL Nature
// SPDX-License-Identifier: MS-RL

namespace dgt.power.usermapping.Logic;

public static class MappingPaths
{
    public static void ValidateExport(string input, string output, bool overwrite)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(input);
        ArgumentException.ThrowIfNullOrWhiteSpace(output);
        var source = ResolvePath(Path.GetFullPath(input), 0);
        var destination = ResolvePath(Path.GetFullPath(output), 0);
        var comparison = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()
            ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (string.Equals(source, destination, comparison))
        {
            throw new MappingFileException("The destination must not resolve to the input draft.");
        }
        if (!overwrite && File.Exists(output))
        {
            throw new IOException($"Output file '{output}' already exists. Use --overwrite to replace it.");
        }
    }

    private static string ResolvePath(string path, int depth)
    {
        if (depth > 64)
        {
            throw new IOException("Too many symbolic links in file path.");
        }
        var root = Path.GetPathRoot(path) ?? throw new IOException("File path has no root.");
        var current = root;
        foreach (var component in path[root.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = Path.Combine(current, component);
            FileSystemInfo? info = null;
            if (Directory.Exists(candidate))
            {
                info = new DirectoryInfo(candidate);
            }
            else if (File.Exists(candidate))
            {
                info = new FileInfo(candidate);
            }
            var target = info?.ResolveLinkTarget(true);
            current = target is null ? candidate : ResolvePath(Path.GetFullPath(target.FullName), depth + 1);
        }
        return current;
    }
}
