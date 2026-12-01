// SPDX-FileCopyrightText: DIGITALL Nature
// SPDX-License-Identifier: MS-RL

namespace dgt.power.usermapping.Logic;

public sealed class MappingFileException : Exception
{
    public MappingFileException()
    {
    }

    public MappingFileException(string message) : base(message)
    {
    }

    public MappingFileException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
