// SPDX-FileCopyrightText: DIGITALL Nature
// SPDX-License-Identifier: MS-RL

using dgt.power.common.Extensions;
using Microsoft.PowerPlatform.Dataverse.Client;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;

namespace dgt.power.usermapping.Logic;

public sealed class SourceUserInventory(IOrganizationServiceAsync2 service)
{
    public async Task<(IReadOnlyList<SourceUser> Users, IReadOnlyList<ExcludedSourceUser> Excluded)> ReadAsync(
        bool includeBusinessUnit = false, CancellationToken cancellationToken = default)
    {
        var query = new QueryExpression("systemuser")
        {
            ColumnSet = new ColumnSet("systemuserid", "fullname", "windowsliveid", "accessmode",
                "applicationid", "azurestate", "isdisabled")
        };
        if (includeBusinessUnit)
        {
            query.ColumnSet.AddColumn("businessunitid");
        }
        query.Criteria.AddCondition("accessmode", ConditionOperator.Equal, 0);
        query.Criteria.AddCondition("applicationid", ConditionOperator.Null);

        var entities = await service.RetrieveAllAsync(query, cancellationToken: cancellationToken);
        var users = new List<SourceUser>();
        var excluded = new List<ExcludedSourceUser>();
        foreach (var entity in entities)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (entity.GetAttributeValue<OptionSetValue>("accessmode")?.Value != 0 ||
                entity.GetAttributeValue<Guid?>("applicationid") is not null)
            {
                continue;
            }

            var source = entity.GetAttributeValue<string>("windowsliveid");
            var name = entity.GetAttributeValue<string>("fullname");
            var state = entity.GetAttributeValue<OptionSetValue>("azurestate")?.Value;
            var reasons = new List<string>();
            if (string.IsNullOrWhiteSpace(source))
            {
                reasons.Add("Windows Live ID is missing");
            }

            if (state != 0)
            {
                reasons.Add(state switch
                {
                    1 => "directory account is soft-deleted",
                    2 => "directory account was not found",
                    _ => "directory state is unknown"
                });
            }

            if (reasons.Count > 0)
            {
                excluded.Add(new ExcludedSourceUser(entity.Id, name, reasons));
                continue;
            }

            var businessUnit = includeBusinessUnit
                ? entity.GetAttributeValue<EntityReference>("businessunitid")?.Name
                : null;
            if (includeBusinessUnit && string.IsNullOrWhiteSpace(businessUnit))
            {
                throw new MappingFileException($"Business unit name is unavailable for user {entity.Id}.");
            }
            users.Add(new SourceUser(entity.Id, name, source!, entity.GetAttributeValue<bool?>("isdisabled"), businessUnit));
        }

        return (users, excluded);
    }
}
