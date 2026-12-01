// SPDX-FileCopyrightText: DIGITALL Nature
// SPDX-License-Identifier: MS-RL

using dgt.power.usermapping.Logic;

namespace dgt.power.usermapping.tests.Logic;

public class MappingPathsTests
{
    [Test]
    public async Task ValidateExport_SameInputViaDirectorySymlink_IsRejectedEvenWithOverwrite()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var sourceDirectory = Directory.CreateDirectory(Path.Combine(directory.FullName, "source"));
            var input = Path.Combine(sourceDirectory.FullName, "usermapping.csv");
            await File.WriteAllTextAsync(input, "original");
            var alias = Path.Combine(directory.FullName, "alias");
            var intermediate = Path.Combine(directory.FullName, "intermediate");
            Directory.CreateSymbolicLink(intermediate, sourceDirectory.FullName);
            Directory.CreateSymbolicLink(alias, intermediate);
            await Assert.That(() => MappingPaths.ValidateExport(input, Path.Combine(alias, "usermapping.csv"), true))
                .Throws<MappingFileException>();
            await Assert.That(await File.ReadAllTextAsync(input)).IsEqualTo("original");
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Test]
    public async Task ValidateExport_ExistingSeparateOutput_RequiresOverwrite()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var input = Path.Combine(directory.FullName, "draft.csv");
            var output = Path.Combine(directory.FullName, "usermapping.csv");
            await File.WriteAllTextAsync(input, "input");
            await File.WriteAllTextAsync(output, "output");
            await Assert.That(() => MappingPaths.ValidateExport(input, output, false)).Throws<IOException>();
            MappingPaths.ValidateExport(input, output, true);
            await Assert.That(await File.ReadAllTextAsync(output)).IsEqualTo("output");
        }
        finally
        {
            directory.Delete(true);
        }
    }
}
