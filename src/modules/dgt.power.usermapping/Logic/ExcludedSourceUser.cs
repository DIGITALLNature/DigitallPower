// SPDX-FileCopyrightText: DIGITALL Nature
// SPDX-License-Identifier: MS-RL

namespace dgt.power.usermapping.Logic;

public sealed record ExcludedSourceUser(Guid Id, string? Name, IReadOnlyList<string> Reasons);
