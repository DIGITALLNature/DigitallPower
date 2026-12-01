// SPDX-FileCopyrightText: DIGITALL Nature
// SPDX-License-Identifier: MS-RL

namespace dgt.power.usermapping.Logic;

public sealed class MappingFileException : Exception
{
    // ReSharper disable once UnusedMember.Global — required by the standard exception constructor contract (CA1032).
    public MappingFileException()
    {
    }

    public MappingFileException(string message) : base(message)
    {
    }

    // ReSharper disable once UnusedMember.Global — required by the standard exception constructor contract (CA1032).
    public MappingFileException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
