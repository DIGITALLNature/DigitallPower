// SPDX-FileCopyrightText: DIGITALL Nature
// SPDX-License-Identifier: MS-RL

namespace dgt.power.usermapping.Logic;

public sealed record SourceUser(Guid Id, string? Name, string Source, bool? Disabled, string? BusinessUnit = null);
