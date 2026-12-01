// SPDX-FileCopyrightText: DIGITALL Nature
// SPDX-License-Identifier: MS-RL

using dgt.power.usermapping.Logic;
using Digitall.Dataverse.Testing;
using Digitall.Dataverse.Testing.OrganizationRequests;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Query;

namespace dgt.power.usermapping.tests.Logic;

public class SourceUserInventoryTests
{
    [Test]
    public async Task ReadAsync_SelectsEnabledAndDisabledUsersAcrossPages()
    {
        var enabled = User("first@example.com");
        enabled["isdisabled"] = false;
        var disabled = User("second@example.com");
        disabled["isdisabled"] = true;
        var application = User("app@example.com");
        application["applicationid"] = Guid.NewGuid();
        var nonInteractive = User("noninteractive@example.com");
        nonInteractive["accessmode"] = new OptionSetValue(4);
        var executor = new PagingExecutor([enabled, application], [disabled, nonInteractive]);
        var service = new FakeOrganizationServiceAsync();
        service.AddRequests(executor);

        var result = await new SourceUserInventory(service).ReadAsync();

        await Assert.That(result.Users.Select(user => user.Source)).IsEquivalentTo(
            ["first@example.com", "second@example.com"]);
        await Assert.That(result.Users.Single(user => user.Id == disabled.Id).Disabled).IsTrue();
        await Assert.That(result.Users.Single(user => user.Id == enabled.Id).Disabled).IsFalse();
        await Assert.That(result.Excluded).Count().IsEqualTo(0);
        await Assert.That(executor.Pages).IsEquivalentTo([1, 2]);
    }

    [Test]
    public async Task ReadAsync_ReportsMissingIdentityAndDirectoryStates()
    {
        var missingId = User(" ");
        var deleted = User("deleted@example.com", 1);
        var notFound = User("missing@example.com", 2);
        var unknown = User("unknown@example.com", null);
        var unexpected = User("unexpected@example.com", 99);
        var service = new FakeOrganizationServiceAsync();
        service.AddRequests(new PagingExecutor([missingId, deleted, notFound, unknown, unexpected]));

        var result = await new SourceUserInventory(service).ReadAsync();

        await Assert.That(result.Users).Count().IsEqualTo(0);
        await Assert.That(result.Excluded.Single(user => user.Id == missingId.Id).Reasons)
            .Contains("Windows Live ID is missing");
        await Assert.That(result.Excluded.Single(user => user.Id == deleted.Id).Reasons)
            .Contains("directory account is soft-deleted");
        await Assert.That(result.Excluded.Single(user => user.Id == notFound.Id).Reasons)
            .Contains("directory account was not found");
        await Assert.That(result.Excluded.Single(user => user.Id == unknown.Id).Reasons)
            .Contains("directory state is unknown");
        await Assert.That(result.Excluded.Single(user => user.Id == unexpected.Id).Reasons)
            .Contains("directory state is unknown");
    }

    [Test]
    public async Task ReadAsync_RequestedBusinessUnit_RequiresAndDisplaysName()
    {
        var user = User("first@example.com");
        user["businessunitid"] = new EntityReference("businessunit", Guid.NewGuid()) { Name = "North" };
        var service = new FakeOrganizationServiceAsync();
        service.AddRequests(new PagingExecutor([user]));
        var result = await new SourceUserInventory(service).ReadAsync(includeBusinessUnit: true);
        await Assert.That(result.Users.Single().BusinessUnit).IsEqualTo("North");

        user["businessunitid"] = new EntityReference("businessunit", Guid.NewGuid());
        await Assert.That(async () => await new SourceUserInventory(service).ReadAsync(includeBusinessUnit: true))
            .Throws<MappingFileException>();
    }

    private static Entity User(string source, int? state = 0)
    {
        var user = new Entity("systemuser", Guid.NewGuid())
        {
            ["fullname"] = "Example",
            ["windowsliveid"] = source,
            ["accessmode"] = new OptionSetValue(0)
        };
        if (state.HasValue)
        {
            user["azurestate"] = new OptionSetValue(state.Value);
        }
        return user;
    }

    private sealed class PagingExecutor(params Entity[][] pages) : IOrganizationRequestFake
    {
        public Type ForType => typeof(RetrieveMultipleRequest);
        public List<int> Pages { get; } = [];

        public OrganizationResponse Execute(OrganizationRequest organizationRequest, FakeOrganizationService fakeOrganizationService)
        {
            var query = (QueryExpression)((RetrieveMultipleRequest)organizationRequest).Query;
            var page = query.PageInfo.PageNumber;
            Pages.Add(page);
            return new RetrieveMultipleResponse
            {
                [nameof(RetrieveMultipleResponse.EntityCollection)] = new EntityCollection(pages[page - 1])
                {
                    MoreRecords = page < pages.Length,
                    PagingCookie = page < pages.Length ? "next-page" : null
                }
            };
        }
    }
}
