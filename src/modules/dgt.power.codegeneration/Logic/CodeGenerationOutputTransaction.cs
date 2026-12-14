// SPDX-FileCopyrightText: DIGITALL Nature
// SPDX-License-Identifier: MS-RL

using dgt.power.codegeneration.Base;

namespace dgt.power.codegeneration.Logic;

internal sealed class CodeGenerationOutputTransaction : IDisposable
{
    private readonly string _outputPath;
    private readonly string _stagingPath;
    private readonly string _backupPath;
    private bool _committed;

    public CodeGenerationOutputTransaction(CodeGenerationVerb args)
    {
        ArgumentNullException.ThrowIfNull(args);
        _outputPath = Path.GetFullPath(Path.Combine(args.TargetDirectory, args.Folder));
        var parentPath = Path.GetDirectoryName(_outputPath)
                         ?? throw new ArgumentException("The output directory cannot be a filesystem root.", nameof(args));
        var outputName = Path.GetFileName(_outputPath);
        _stagingPath = Path.Combine(parentPath, $".{outputName}.dgtp-{Guid.NewGuid():N}");
        _backupPath = $"{_stagingPath}.backup";
        Arguments = new CodeGenerationVerb
        {
            TargetDirectory = parentPath,
            Folder = Path.GetFileName(_stagingPath),
            Config = args.Config
        };
    }

    public CodeGenerationVerb Arguments { get; }

    public void Prepare()
    {
        var parentPath = Path.GetDirectoryName(_outputPath)!;
        Directory.CreateDirectory(parentPath);
        if (File.Exists(_outputPath))
            throw new IOException($"The code-generation output path is a file: '{_outputPath}'.");

        Directory.CreateDirectory(_stagingPath);
        if (!Directory.Exists(_outputPath))
            return;

        if ((File.GetAttributes(_outputPath) & FileAttributes.ReparsePoint) != 0)
            throw new IOException($"The code-generation output directory is a symbolic link: '{_outputPath}'.");

        CopyDirectory(_outputPath, _stagingPath);
    }

    public void Commit()
    {
        var hasPreviousOutput = Directory.Exists(_outputPath);
        if (hasPreviousOutput)
            Directory.Move(_outputPath, _backupPath);

        try
        {
            Directory.Move(_stagingPath, _outputPath);
        }
        catch
        {
            if (hasPreviousOutput)
                Directory.Move(_backupPath, _outputPath);
            throw;
        }

        _committed = true;
        if (hasPreviousOutput)
            Directory.Delete(_backupPath, true);
    }

    public void Dispose()
    {
        if (Directory.Exists(_stagingPath))
            Directory.Delete(_stagingPath, true);

        if (!_committed && Directory.Exists(_backupPath) && !Directory.Exists(_outputPath))
            Directory.Move(_backupPath, _outputPath);
    }

    private static void CopyDirectory(string sourcePath, string destinationPath)
    {
        foreach (var entryPath in Directory.EnumerateFileSystemEntries(sourcePath))
        {
            var attributes = File.GetAttributes(entryPath);
            if ((attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException($"Cannot stage code-generation output containing a symbolic link: '{entryPath}'.");

            var destinationEntryPath = Path.Combine(destinationPath, Path.GetFileName(entryPath));
            if ((attributes & FileAttributes.Directory) != 0)
            {
                Directory.CreateDirectory(destinationEntryPath);
                CopyDirectory(entryPath, destinationEntryPath);
            }
            else
            {
                File.Copy(entryPath, destinationEntryPath);
            }
        }
    }
}
