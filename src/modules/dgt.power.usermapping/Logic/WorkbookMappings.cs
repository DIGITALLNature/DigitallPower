// SPDX-FileCopyrightText: DIGITALL Nature
// SPDX-License-Identifier: MS-RL

namespace dgt.power.usermapping.Logic;

public sealed record WorkbookMappings(IReadOnlyList<MappingRow> Included, IReadOnlyList<string> Ignored);
