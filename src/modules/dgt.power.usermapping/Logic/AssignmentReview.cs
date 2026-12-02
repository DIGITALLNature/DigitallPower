// SPDX-FileCopyrightText: DIGITALL Nature
// SPDX-License-Identifier: MS-RL

using Microsoft.PowerPlatform.Dataverse.Client;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;

namespace dgt.power.usermapping.Logic;

public sealed class AssignmentReview(IOrganizationServiceAsync2 service)
{
    public Task<AssignmentReviewResult> ReadAsync(
        IReadOnlyList<SourceUser> users, bool roles, bool teams, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(users);
        return ReadCoreAsync(users, roles, teams, cancellationToken);
    }

    private async Task<AssignmentReviewResult> ReadCoreAsync(
        IReadOnlyList<SourceUser> users, bool roles, bool teams, CancellationToken cancellationToken)
    {
        var direct = new Dictionary<Guid, HashSet<string>>();
        var inherited = new Dictionary<Guid, HashSet<string>>();
        var memberships = new Dictionary<Guid, HashSet<string>>();
        var accessTeams = new Dictionary<Guid, HashSet<Guid>>();

        foreach (var batch in users.Select(user => user.Id).Distinct().Chunk(200))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (roles)
            {
                var query = UserQuery(batch);
                var intersection = query.AddLink("systemuserroles", "systemuserid", "systemuserid");
                var role = intersection.AddLink("role", "roleid", "roleid");
                role.EntityAlias = "role";
                role.Columns = new ColumnSet("name");
                OrderByLinkedId(query, "role", "roleid");
                AddNames(direct, await RetrieveAssignmentsAsync(query, cancellationToken), "role.name", cancellationToken);
            }

            if (teams)
            {
                var query = UserQuery(batch);
                var intersection = query.AddLink("teammembership", "systemuserid", "systemuserid");
                var team = intersection.AddLink("team", "teamid", "teamid");
                team.EntityAlias = "team";
                team.Columns = new ColumnSet("teamid", "name", "isdefault", "teamtype");
                OrderByLinkedId(query, "team", "teamid");
                var rows = await RetrieveAssignmentsAsync(query, cancellationToken);
                foreach (var row in rows)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var isDefault = GetAliased<bool>(row, "team.isdefault");
                    if (isDefault)
                    {
                        continue;
                    }
                    var type = GetAliased<OptionSetValue>(row, "team.teamtype").Value;
                    if (type == 1)
                    {
                        if (!accessTeams.TryGetValue(row.Id, out var teamIds))
                        {
                            teamIds = [];
                            accessTeams.Add(row.Id, teamIds);
                        }
                        teamIds.Add(GetAliased<Guid>(row, "team.teamid"));
                    }
                    else if (type is 0 or 2 or 3)
                    {
                        AddName(memberships, row.Id, GetAliased<string>(row, "team.name"));
                    }
                    else
                    {
                        throw new MappingFileException($"A requested assignment has an unknown team type: {type}.");
                    }
                }
            }

            if (roles)
            {
                var query = UserQuery(batch);
                var membership = query.AddLink("teammembership", "systemuserid", "systemuserid");
                var team = membership.AddLink("team", "teamid", "teamid");
                team.EntityAlias = "team";
                var intersection = team.AddLink("teamroles", "teamid", "teamid");
                var role = intersection.AddLink("role", "roleid", "roleid");
                role.EntityAlias = "role";
                role.Columns = new ColumnSet("name");
                OrderByLinkedId(query, "team", "teamid");
                OrderByLinkedId(query, "role", "roleid");
                AddNames(inherited, await RetrieveAssignmentsAsync(query, cancellationToken), "role.name", cancellationToken);
            }
        }

        var resultRoles = roles
            ? users.ToDictionary(user => user.Id, user =>
            {
                direct.TryGetValue(user.Id, out var directRoles);
                inherited.TryGetValue(user.Id, out var teamRoles);
                return (IReadOnlyList<string>)(directRoles ?? [])
                    .Concat((teamRoles ?? []).Where(name => directRoles is null || !directRoles.Contains(name))
                        .Select(name => $"{name} *"))
                    .OrderBy(name => name, StringComparer.OrdinalIgnoreCase).ToArray();
            })
            : null;
        var resultTeams = teams
            ? users.ToDictionary(user => user.Id, user => new TeamReview(
                memberships.TryGetValue(user.Id, out var names)
                    ? names.OrderBy(name => name, StringComparer.OrdinalIgnoreCase).ToArray() : [],
                accessTeams.TryGetValue(user.Id, out var teamIds) ? teamIds.Count : 0))
            : null;
        return new AssignmentReviewResult(resultRoles, resultTeams);
    }

    private static QueryExpression UserQuery(Guid[] userIds)
    {
        var query = new QueryExpression("systemuser") { ColumnSet = new ColumnSet("systemuserid") };
        query.Criteria.AddCondition("systemuserid", ConditionOperator.In, userIds.Cast<object>().ToArray());
        query.AddOrder("systemuserid", OrderType.Ascending);
        return query;
    }

    private static void OrderByLinkedId(QueryExpression query, string alias, string attribute) =>
        query.Orders.Add(new OrderExpression(attribute, OrderType.Ascending) { EntityName = alias });

    private async Task<IReadOnlyList<Entity>> RetrieveAssignmentsAsync(QueryExpression query, CancellationToken cancellationToken)
    {
        query.PageInfo = new PagingInfo { Count = 5000, PageNumber = 1 };
        var rows = new List<Entity>();
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var page = await service.RetrieveMultipleAsync(query, cancellationToken);
            rows.AddRange(page.Entities);
            // Simple paging cannot distinguish a complete 50,000-row result from truncation.
            if (page.PagingCookie is null && query.PageInfo.PagingCookie is null && rows.Count >= 50_000)
            {
                throw new MappingFileException("Assignment review reached the Dataverse simple-paging limit; complete results cannot be confirmed.");
            }
            if (!page.MoreRecords)
            {
                return rows;
            }
            query.PageInfo.PageNumber++;
            query.PageInfo.PagingCookie = page.PagingCookie;
        }
    }

    private static void AddNames(Dictionary<Guid, HashSet<string>> result, IReadOnlyList<Entity> rows,
        string attribute, CancellationToken cancellationToken)
    {
        foreach (var row in rows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            AddName(result, row.Id, GetAliased<string>(row, attribute));
        }
    }

    private static void AddName(Dictionary<Guid, HashSet<string>> result, Guid id, string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new MappingFileException("A requested assignment has no name.");
        }
        if (!result.TryGetValue(id, out var names))
        {
            names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            result.Add(id, names);
        }
        names.Add(name);
    }

    private static T GetAliased<T>(Entity entity, string attribute) =>
        entity.GetAttributeValue<AliasedValue>(attribute)?.Value is T value
            ? value
            : throw new MappingFileException($"A requested assignment is missing {attribute}.");
}
