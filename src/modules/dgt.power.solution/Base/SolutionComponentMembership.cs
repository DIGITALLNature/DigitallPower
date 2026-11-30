// SPDX-FileCopyrightText: DIGITALL Nature
// SPDX-License-Identifier: MS-RL

using dgt.power.common.Extensions;
using dgt.power.dataverse;
using Microsoft.PowerPlatform.Dataverse.Client;
using Microsoft.Xrm.Sdk.Query;

namespace dgt.power.solution.Base;

internal static class SolutionComponentMembership
{
    public static Task<HashSet<(int ComponentType, Guid ObjectId)>> RetrieveKeysAsync(
        IOrganizationServiceAsync2 orgService,
        Guid solutionId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(orgService);
        return RetrieveKeysCoreAsync(orgService, solutionId, cancellationToken);
    }

    private static async Task<HashSet<(int ComponentType, Guid ObjectId)>> RetrieveKeysCoreAsync(
        IOrganizationServiceAsync2 orgService,
        Guid solutionId,
        CancellationToken cancellationToken)
    {
        var query = new QueryExpression(SolutionComponent.EntityLogicalName)
        {
            NoLock = true,
            ColumnSet = new ColumnSet(SolutionComponent.LogicalNames.ComponentType, SolutionComponent.LogicalNames.ObjectId),
        };
        query.Criteria.AddCondition(SolutionComponent.LogicalNames.SolutionId, ConditionOperator.Equal, solutionId);

        var components = await orgService.RetrieveAllAsync(query, cancellationToken: cancellationToken);
        var keys = new HashSet<(int ComponentType, Guid ObjectId)>();
        foreach (var component in components.Select(static entity => entity.ToEntity<SolutionComponent>()))
        {
            if (component.ComponentType?.Value is { } type && component.ObjectId.HasValue)
            {
                keys.Add((type, component.ObjectId.Value));
            }
        }

        return keys;
    }

    public static List<(int ComponentType, Guid ObjectId)> FindNewKeys(
        IReadOnlySet<(int ComponentType, Guid ObjectId)> before,
        IReadOnlySet<(int ComponentType, Guid ObjectId)> after)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        return after.Where(key => !before.Contains(key)).ToList();
    }
}
