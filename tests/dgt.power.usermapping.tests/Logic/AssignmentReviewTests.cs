// SPDX-FileCopyrightText: DIGITALL Nature
// SPDX-License-Identifier: MS-RL

using System.ServiceModel;
using dgt.power.usermapping.Logic;
using Digitall.Dataverse.Testing;
using Digitall.Dataverse.Testing.OrganizationRequests;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Query;

namespace dgt.power.usermapping.tests.Logic;

public class AssignmentReviewTests
{
    [Test]
    public async Task ReadAsync_DeduplicatesRolesAndExcludesDefaultTeamsAcrossPages()
    {
        var user = new SourceUser(Guid.NewGuid(), "First", "first@example.com", false);
        var executor = new AssignmentExecutor(user.Id);
        var service = new FakeOrganizationServiceAsync();
        service.AddRequests(executor);

        var result = await new AssignmentReview(service).ReadAsync([user], true, true);

        await Assert.That(result.Roles![user.Id]).IsEquivalentTo(["Direct", "Shared", "Team only *"]);
        await Assert.That(result.Teams![user.Id].Names).IsEquivalentTo(["Sales", "Security", "Office"]);
        await Assert.That(result.Teams[user.Id].AccessTeamCount).IsEqualTo(2);
        await Assert.That(executor.Pages).IsEquivalentTo([
            ("direct", 1), ("direct", 2), ("teams", 1), ("teams", 2), ("inherited", 1), ("inherited", 2)]);
    }

    [Test]
    public async Task ReadAsync_OnlyRequestedQueriesAreRun()
    {
        var user = new SourceUser(Guid.NewGuid(), "First", "first@example.com", false);
        var executor = new AssignmentExecutor(user.Id);
        var service = new FakeOrganizationServiceAsync();
        service.AddRequests(executor);

        var result = await new AssignmentReview(service).ReadAsync([user], false, true);

        await Assert.That(result.Roles).IsNull();
        await Assert.That(executor.Pages.Select(page => page.Kind)).IsEquivalentTo(["teams", "teams"]);
    }

    [Test]
    [Arguments(-1, "team.teamtype")]
    [Arguments(99, "unknown team type")]
    public async Task ReadAsync_InvalidTeamType_Fails(int type, string message)
    {
        var user = new SourceUser(Guid.NewGuid(), "First", "first@example.com", false);
        var service = new FakeOrganizationServiceAsync();
        service.AddRequests(new AssignmentExecutor(user.Id, badTeamType: type));

        await Assert.That(async () => await new AssignmentReview(service).ReadAsync([user], false, true))
            .Throws<MappingFileException>().WithMessageContaining(message);
    }

    [Test]
    public async Task ReadAsync_QueryFailureAndCancellationPropagate()
    {
        var user = new SourceUser(Guid.NewGuid(), "First", "first@example.com", false);
        var failureService = new FakeOrganizationServiceAsync();
        failureService.AddRequests(new AssignmentExecutor(user.Id, fail: true));
        await Assert.That(async () => await new AssignmentReview(failureService).ReadAsync([user], true, false))
            .Throws<FaultException<OrganizationServiceFault>>();

        using var cancellation = new CancellationTokenSource();
        var cancellationToken = cancellation.Token;
        var executor = new AssignmentExecutor(user.Id, onPage: cancellation.Cancel);
        var cancelledService = new FakeOrganizationServiceAsync();
        cancelledService.AddRequests(executor);
        await Assert.That(async () => await new AssignmentReview(cancelledService)
                .ReadAsync([user], true, false, cancellationToken))
            .Throws<OperationCanceledException>();
        await Assert.That(executor.Pages).Count().IsEqualTo(1);
    }

    [Test]
    public async Task ReadAsync_SimplePagingLimit_FailsRatherThanClaimingCompleteResults()
    {
        var user = new SourceUser(Guid.NewGuid(), "First", "first@example.com", false);
        var service = new FakeOrganizationServiceAsync();
        service.AddRequests(new SimplePagingExecutor(user.Id));

        await Assert.That(async () => await new AssignmentReview(service).ReadAsync([user], true, false))
            .Throws<MappingFileException>().WithMessageContaining("simple-paging limit");
    }

    private sealed class SimplePagingExecutor(Guid userId) : IOrganizationRequestFake
    {
        public Type ForType => typeof(RetrieveMultipleRequest);

        public OrganizationResponse Execute(OrganizationRequest organizationRequest, FakeOrganizationService fakeOrganizationService)
        {
            var query = (QueryExpression)((RetrieveMultipleRequest)organizationRequest).Query;
            var row = new Entity("systemuser", userId)
            {
                ["role.name"] = new AliasedValue("role", "name", "Role")
            };
            return new RetrieveMultipleResponse
            {
                [nameof(RetrieveMultipleResponse.EntityCollection)] = new EntityCollection(Enumerable.Repeat(row, 5000).ToArray())
                {
                    MoreRecords = query.PageInfo.PageNumber < 10
                }
            };
        }
    }

    private sealed class AssignmentExecutor(Guid userId, bool fail = false, Action? onPage = null, int? badTeamType = null) : IOrganizationRequestFake
    {
        private readonly Guid _accessTeamId = Guid.NewGuid();
        public Type ForType => typeof(RetrieveMultipleRequest);
        public List<(string Kind, int Page)> Pages { get; } = [];

        public OrganizationResponse Execute(OrganizationRequest organizationRequest, FakeOrganizationService fakeOrganizationService)
        {
            var query = (QueryExpression)((RetrieveMultipleRequest)organizationRequest).Query;
            var firstLink = query.LinkEntities.Single();
            var kind = "direct";
            if (firstLink.LinkToEntityName != "systemuserroles")
            {
                kind = firstLink.LinkEntities.Single().LinkEntities.Count == 0 ? "teams" : "inherited";
            }
            if (kind == "teams")
            {
                var columns = firstLink.LinkEntities.Single().Columns.Columns;
                if (!new[] { "teamid", "name", "isdefault", "teamtype" }.All(columns.Contains))
                {
                    throw new InvalidOperationException("Team review did not request all required columns.");
                }
            }
            var page = query.PageInfo.PageNumber;
            Pages.Add((kind, page));
            if (fail)
            {
                throw new FaultException<OrganizationServiceFault>(new OrganizationServiceFault { Message = "Denied" });
            }
            onPage?.Invoke();
            var values = (kind, page) switch
            {
                ("direct", 1) => new[] { Row("role", "name", "Direct") },
                ("direct", 2) => [Row("role", "name", "Shared")],
                ("teams", 1) => [Team("Business unit", true, 0), Team("Sales", false, badTeamType ?? 0),
                    Team("Security", false, 2), Team("Access", false, 1, _accessTeamId)],
                ("teams", 2) => [Team("Office", false, 3), Team("Access", false, 1, _accessTeamId),
                    Team("Access", false, 1)],
                ("inherited", 1) => [Row("role", "name", "shared"), Row("role", "name", "Team only")],
                _ => [Row("role", "name", "Team only")]
            };
            return new RetrieveMultipleResponse
            {
                [nameof(RetrieveMultipleResponse.EntityCollection)] = new EntityCollection(values)
                {
                    MoreRecords = page == 1,
                    PagingCookie = page == 1 ? "next" : null
                }
            };
        }

        private Entity Row(string alias, string attribute, object value) => new("systemuser", userId)
        {
            [$"{alias}.{attribute}"] = new AliasedValue(alias, attribute, value)
        };

        private Entity Team(string name, bool isDefault, int type, Guid? id = null)
        {
            var entity = Row("team", "name", name);
            entity["team.isdefault"] = new AliasedValue("team", "isdefault", isDefault);
            if (type != -1)
            {
                entity["team.teamtype"] = new AliasedValue("team", "teamtype", new OptionSetValue(type));
            }
            entity["team.teamid"] = new AliasedValue("team", "teamid", id ?? Guid.NewGuid());
            return entity;
        }
    }
}
