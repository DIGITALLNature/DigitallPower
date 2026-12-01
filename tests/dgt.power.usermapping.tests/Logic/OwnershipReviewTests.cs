// SPDX-FileCopyrightText: DIGITALL Nature
// SPDX-License-Identifier: MS-RL

using System.ServiceModel;
using dgt.power.usermapping.Logic;
using Digitall.Dataverse.Testing;
using Digitall.Dataverse.Testing.OrganizationRequests;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;
using Microsoft.Xrm.Sdk.Query;
using Spectre.Console.Testing;

namespace dgt.power.usermapping.tests.Logic;

public class OwnershipReviewTests
{
    [Test]
    public async Task ReadAsync_SelectedTablesPagesVisibleOwners()
    {
        var user = new SourceUser(Guid.NewGuid(), "First", "first@example.com", false);
        var executor = new RecordsExecutor(user.Id);
        var service = Service(executor);

        var result = await new OwnershipReview(service).ReadAsync([user], ["account"]);

        await Assert.That(executor.Pages).IsEquivalentTo([("account", 1, (string?)null), ("account", 2, (string?)"next")]);
        await Assert.That(result.Observed[user.Id]).IsEquivalentTo(["account"]);
        await Assert.That(result.CheckedTables).IsEquivalentTo(["account"]);
        await Assert.That(result.IncompleteTables).IsEmpty();
    }

    [Test]
    public async Task ReadAsync_AllTables_ReportsObservedOwnersInEachScope()
    {
        var user = new SourceUser(Guid.NewGuid(), "First", "first@example.com", false);
        var executor = new RecordsExecutor(user.Id);
        var result = await new OwnershipReview(Service(executor)).ReadAsync([user], null);
        await Assert.That(result.CheckedTables).IsEquivalentTo(["account", "contact"]);
        await Assert.That(result.Observed[user.Id]).IsEquivalentTo(["account", "contact"]);
        await Assert.That(executor.Pages).Count().IsEqualTo(4);
    }

    [Test]
    public async Task ReadAsync_AllTables_ReportsDeniedTableAndNeverClaimsItWasChecked()
    {
        var user = new SourceUser(Guid.NewGuid(), "First", "first@example.com", false);
        var executor = new RecordsExecutor(user.Id, -2_147_220_960);
        var result = await new OwnershipReview(Service(executor)).ReadAsync([user], null);

        await Assert.That(result.CheckedTables).IsEquivalentTo(["account"]);
        await Assert.That(result.IncompleteTables.Keys).IsEquivalentTo(["contact"]);
        await Assert.That(result.Observed[user.Id]).IsEquivalentTo(["account"]);
    }

    [Test]
    public async Task ReadAsync_UnknownOrOrganizationOwnedTable_FailsBeforeRecordQueries()
    {
        var executor = new RecordsExecutor(Guid.NewGuid());
        var service = Service(executor);
        await Assert.That(async () => await new OwnershipReview(service).ReadAsync([], ["organization"]))
            .Throws<MappingFileException>();
        await Assert.That(executor.Pages).IsEmpty();
    }

    [Test]
    public async Task ReadAsync_UnexpectedFault_Propagates()
    {
        var executor = new RecordsExecutor(Guid.NewGuid(), -999);
        await Assert.That(async () => await new OwnershipReview(Service(executor)).ReadAsync([], ["contact"]))
            .Throws<FaultException<OrganizationServiceFault>>();
    }

    [Test]
    public async Task ReadAsync_CancellationBetweenPages_Propagates()
    {
        using var cancellation = new CancellationTokenSource();
        var executor = new RecordsExecutor(Guid.NewGuid(), onPage: () =>
        {
            // ReSharper disable once AccessToDisposedClosure — the query completes before disposal.
            cancellation.Cancel();
        });
        await Assert.That(async () => await new OwnershipReview(Service(executor)).ReadAsync([], ["account"], cancellation.Token))
            .Throws<OperationCanceledException>();
        await Assert.That(executor.Pages).Count().IsEqualTo(1);
    }

    [Test]
    public async Task Report_IncompleteAndUnobservedUsers_DoesNotClaimAbsence()
    {
        using var console = new TestConsole();
        console.Profile.Width = 200;
        var observed = new SourceUser(Guid.NewGuid(), "First", "first@example.com", false);
        var unseen = new SourceUser(Guid.NewGuid(), "Second", "second@example.com", false);
        OwnershipReviewReport.Write(console, [observed, unseen], new OwnershipReviewResult(
            new Dictionary<Guid, IReadOnlyList<string>> { [observed.Id] = ["account"] },
            ["account"], new Dictionary<string, string> { ["[contact]"] = "[denied]" }));
        await Assert.That(console.Output).Contains("Observed owner: first@example.com (account)");
        await Assert.That(console.Output).Contains("Not fully checked: [contact]: [denied]");
        await Assert.That(console.Output).Contains("unobserved ownership is not proof of absence");
        await Assert.That(console.Output).DoesNotContain("second@example.com");
    }

    private static FakeOrganizationServiceAsync Service(RecordsExecutor executor)
    {
        var service = new FakeOrganizationServiceAsync();
        service.AddRequests(new MetadataExecutor(), executor);
        return service;
    }

    private sealed class MetadataExecutor : IOrganizationRequestFake
    {
        public Type ForType => typeof(RetrieveAllEntitiesRequest);

        public OrganizationResponse Execute(OrganizationRequest organizationRequest, FakeOrganizationService fakeOrganizationService) =>
            new RetrieveAllEntitiesResponse
            {
                Results = { ["EntityMetadata"] = new EntityMetadata[]
                {
                    new() { LogicalName = "account", OwnershipType = OwnershipTypes.UserOwned },
                    new() { LogicalName = "contact", OwnershipType = OwnershipTypes.UserOwned },
                    new() { LogicalName = "organization", OwnershipType = OwnershipTypes.OrganizationOwned }
                } }
            };
    }

    private sealed class RecordsExecutor(Guid userId, int? contactFault = null, Action? onPage = null) : IOrganizationRequestFake
    {
        public Type ForType => typeof(RetrieveMultipleRequest);
        public List<(string Table, int Page, string? Cookie)> Pages { get; } = [];

        public OrganizationResponse Execute(OrganizationRequest organizationRequest, FakeOrganizationService fakeOrganizationService)
        {
            var query = (QueryExpression)((RetrieveMultipleRequest)organizationRequest).Query;
            var page = query.PageInfo.PageNumber;
            Pages.Add((query.EntityName, page, query.PageInfo.PagingCookie));
            if (query.EntityName == "contact" && contactFault.HasValue)
            {
                throw new FaultException<OrganizationServiceFault>(new OrganizationServiceFault
                    { ErrorCode = contactFault.Value, Message = "Table could not be read" });
            }
            onPage?.Invoke();
            var record = new Entity(query.EntityName, Guid.NewGuid())
            {
                ["ownerid"] = new EntityReference(page == 1 ? "team" : "systemuser", userId)
            };
            return new RetrieveMultipleResponse
            {
                [nameof(RetrieveMultipleResponse.EntityCollection)] = new EntityCollection([record])
                {
                    MoreRecords = page == 1,
                    PagingCookie = page == 1 ? "next" : null
                }
            };
        }
    }
}
