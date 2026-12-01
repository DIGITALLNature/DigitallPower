// SPDX-FileCopyrightText: DIGITALL Nature
// SPDX-License-Identifier: MS-RL

namespace dgt.power.usermapping.Logic;

public sealed record AssignmentReviewResult(
    IReadOnlyDictionary<Guid, IReadOnlyList<string>>? Roles,
    IReadOnlyDictionary<Guid, IReadOnlyList<string>>? Teams);
