// SPDX-FileCopyrightText: DIGITALL Nature
// SPDX-License-Identifier: MS-RL

using System.ServiceModel;
using Microsoft.PowerPlatform.Dataverse.Client;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;
using Microsoft.Xrm.Sdk.Query;

namespace dgt.power.usermapping.Logic;

public sealed class OwnershipReview(IOrganizationServiceAsync2 service)
{
    private const int PrivilegeDenied = -2_147_220_960;
    private const int NotSupported = -2_147_220_715;
    private const int NotImplemented = -2_147_220_967;

    public Task<OwnershipReviewResult> ReadAsync(
        IReadOnlyList<SourceUser> users, IReadOnlyList<string>? selectedTables, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(users);
        return ReadCoreAsync(users, selectedTables, cancellationToken);
    }

    private async Task<OwnershipReviewResult> ReadCoreAsync(
        IReadOnlyList<SourceUser> users, IReadOnlyList<string>? selectedTables, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var metadata = (RetrieveAllEntitiesResponse)await service.ExecuteAsync(
            new RetrieveAllEntitiesRequest { EntityFilters = EntityFilters.Entity }, cancellationToken);
        var available = metadata.EntityMetadata
            .Where(entity => entity.OwnershipType is { } ownership &&
                (ownership & OwnershipTypes.UserOwned) != 0 && !string.IsNullOrWhiteSpace(entity.LogicalName))
            .Select(entity => entity.LogicalName!)
            .ToDictionary(name => name, StringComparer.OrdinalIgnoreCase);
        var tables = selectedTables is null
            ? available.Values.Order(StringComparer.OrdinalIgnoreCase).ToArray()
            : selectedTables.Select(name => available.TryGetValue(name, out var actual)
                ? actual
                : throw new MappingFileException($"Table '{name}' is unknown or not user-owned."))
                .Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).ToArray();

        var selectedIds = users.Select(user => user.Id).ToHashSet();
        var observed = new Dictionary<Guid, List<string>>();
        var checkedTables = new List<string>();
        var incompleteTables = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var table in tables)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var query = new QueryExpression(table)
            {
                ColumnSet = new ColumnSet("ownerid"),
                PageInfo = new PagingInfo { Count = 5000, PageNumber = 1 }
            };
            try
            {
                while (true)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var page = await service.RetrieveMultipleAsync(query, cancellationToken);
                    foreach (var entity in page.Entities)
                    {
                        var owner = entity.GetAttributeValue<EntityReference>("ownerid");
                        if (owner?.LogicalName == "systemuser" && selectedIds.Contains(owner.Id))
                        {
                            if (!observed.TryGetValue(owner.Id, out var ownedTables))
                            {
                                ownedTables = [];
                                observed.Add(owner.Id, ownedTables);
                            }
                            if (!ownedTables.Contains(table, StringComparer.OrdinalIgnoreCase))
                            {
                                ownedTables.Add(table);
                            }
                        }
                    }
                    if (!page.MoreRecords)
                    {
                        checkedTables.Add(table);
                        break;
                    }
                    query.PageInfo.PageNumber++;
                    query.PageInfo.PagingCookie = page.PagingCookie;
                }
            }
            catch (FaultException<OrganizationServiceFault> exception) when (
                exception.Detail.ErrorCode is PrivilegeDenied or NotSupported or NotImplemented)
            {
                incompleteTables.Add(table, exception.Detail.Message);
            }
        }
        return new OwnershipReviewResult(
            observed.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<string>)pair.Value),
            checkedTables, incompleteTables);
    }
}
