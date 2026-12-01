// SPDX-FileCopyrightText: DIGITALL Nature
// SPDX-License-Identifier: MS-RL

namespace dgt.power.usermapping.Logic;

public sealed record OwnershipReviewResult(
    IReadOnlyDictionary<Guid, IReadOnlyList<string>> Observed,
    IReadOnlyList<string> CheckedTables,
    IReadOnlyDictionary<string, string> IncompleteTables);
