// SPDX-FileCopyrightText: DIGITALL Nature
// SPDX-License-Identifier: MS-RL

using dgt.power.dataverse;
using dgt.power.plugin.tests.Repositories;
using Digitall.Dataverse.Testing;
using Digitall.Dataverse.Testing.Extensions;
using Digitall.Dataverse.Testing.OrganizationRequests;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;

namespace dgt.power.plugin.tests.Deployment.Reconciliation;

internal static class ProviderTableFixture
{
    internal static FakeOrganizationServiceAsync CreateService(
        bool includeTable = true,
        bool missing = false,
        bool incompatible = false,
        params IOrganizationRequestFake[] additionalRequests)
    {
        var backingId = Guid.NewGuid();
        var tableId = Guid.NewGuid();
        var tableProviderId = incompatible ? Guid.NewGuid() : backingId;
        var builder = new FakeDataverseBuilder()
            .AddData(new EntityDataProvider { Id = backingId, Name = "JsonConverter" })
            .AddOrganizationRequests(additionalRequests)
            .ReplaceOrganizationRequest(new ProviderRequestFake(typeof(RetrieveMetadataChangesRequest), _ =>
            {
                var metadata = new EntityMetadataCollection();
                if (includeTable && !missing)
                {
                    metadata.Add(new EntityMetadata
                    {
                        MetadataId = tableId,
                        LogicalName = "dgt_source",
                        SchemaName = "dgt_Source",
                        DataProviderId = tableProviderId,
                        OwnershipType = OwnershipTypes.OrganizationOwned
                    });
                }

                return new RetrieveMetadataChangesResponse { Results = { ["EntityMetadata"] = metadata } };
            }));
        return builder.GetOrganizationService();
    }
}
