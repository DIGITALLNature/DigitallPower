// SPDX-FileCopyrightText: DIGITALL Nature
// SPDX-License-Identifier: MS-RL

using System.ServiceModel;
using dgt.power.dataverse;
using Digitall.Dataverse.Testing;

namespace dgt.power.solution.tests;

[NotInParallel("AnsiConsole")]
public class AddAppCommandTests : CommandTestsBase<AddAppCommand, AddAppSettings>
{
    private const string TargetSolutionName = "target_solution";
    private const string AppUniqueName = "sample_app";
    private const int AppSettingComponentType = 10246;
    private static readonly Guid s_appId = Guid.NewGuid();
    private static readonly Guid s_preExistingComponentId = Guid.NewGuid();
    private static readonly Guid s_expandedComponentId = Guid.NewGuid();
    private static readonly Guid s_appSettingComponentId = Guid.NewGuid();
    private static readonly Guid s_preExistingComponentRowId = Guid.NewGuid();
    private static readonly Guid s_expandedComponentRowId = Guid.NewGuid();
    private static readonly Guid s_secondExpandedComponentId = Guid.NewGuid();
    private static readonly Guid s_secondExpandedComponentRowId = Guid.NewGuid();

    [Test]
    public async Task ShouldFailWhenTargetSolutionNotFoundWithoutAddingApp()
    {
        var additions = new List<Microsoft.Crm.Sdk.Messages.AddSolutionComponentRequest>();
        var context = CreateBuilder(includeTarget: false)
            .WithExecutionMock<Microsoft.Crm.Sdk.Messages.AddSolutionComponentRequest>(request =>
            {
                additions.Add((Microsoft.Crm.Sdk.Messages.AddSolutionComponentRequest)request);
                return new Microsoft.Crm.Sdk.Messages.AddSolutionComponentResponse();
            })
            .Build();

        await Assert.That(context.Execute(new AddAppSettings { Target = TargetSolutionName, App = AppUniqueName })).IsFalse();

        await Assert.That(additions).IsEmpty();
    }

    [Test]
    public async Task ShouldFailWhenTargetSolutionIsManagedWithoutAddingApp()
    {
        var additions = new List<Microsoft.Crm.Sdk.Messages.AddSolutionComponentRequest>();
        var context = CreateBuilder(targetIsManaged: true)
            .WithExecutionMock<Microsoft.Crm.Sdk.Messages.AddSolutionComponentRequest>(request =>
            {
                additions.Add((Microsoft.Crm.Sdk.Messages.AddSolutionComponentRequest)request);
                return new Microsoft.Crm.Sdk.Messages.AddSolutionComponentResponse();
            })
            .Build();

        await Assert.That(context.Execute(new AddAppSettings { Target = TargetSolutionName, App = AppUniqueName })).IsFalse();

        await Assert.That(additions).IsEmpty();
    }

    [Test]
    public async Task ShouldFailWhenAppIsNotFoundWithoutAddingApp()
    {
        var additions = new List<Microsoft.Crm.Sdk.Messages.AddSolutionComponentRequest>();
        var context = CreateBuilder(includeApp: false)
            .WithExecutionMock<Microsoft.Crm.Sdk.Messages.AddSolutionComponentRequest>(request =>
            {
                additions.Add((Microsoft.Crm.Sdk.Messages.AddSolutionComponentRequest)request);
                return new Microsoft.Crm.Sdk.Messages.AddSolutionComponentResponse();
            })
            .Build();

        await Assert.That(context.Execute(new AddAppSettings { Target = TargetSolutionName, App = AppUniqueName })).IsFalse();

        await Assert.That(additions).IsEmpty();
    }

    [Test]
    public async Task ShouldAddResolvedModelDrivenAppToTargetSolution()
    {
        var additions = new List<Microsoft.Crm.Sdk.Messages.AddSolutionComponentRequest>();
        var context = CreateBuilder()
            .WithExecutionMock<Microsoft.Crm.Sdk.Messages.AddSolutionComponentRequest>(request =>
            {
                additions.Add((Microsoft.Crm.Sdk.Messages.AddSolutionComponentRequest)request);
                return new Microsoft.Crm.Sdk.Messages.AddSolutionComponentResponse();
            })
            .Build();

        await Assert.That(context.Execute(new AddAppSettings { Target = TargetSolutionName, App = AppUniqueName })).IsTrue();

        await Assert.That(additions.Count).IsEqualTo(1);
        await Assert.That(additions[0].ComponentId).IsEqualTo(s_appId);
        await Assert.That(additions[0].ComponentType).IsEqualTo(CopyComponentsContext.AppModuleComponentType);
        await Assert.That(additions[0].SolutionUniqueName).IsEqualTo(TargetSolutionName);
        await Assert.That(additions[0].AddRequiredComponents).IsFalse();
    }

    [Test]
    public async Task ShouldRemoveOnlyNewNonAppBoundComponents()
    {
        FakeOrganizationServiceAsync? service = null;
        var removed = new List<Microsoft.Crm.Sdk.Messages.RemoveSolutionComponentRequest>();
        var context = CreateBuilder(includeDefinitions: true, includeExistingComponent: true, onServiceCreated: fake => service = fake)
            .WithExecutionMock<Microsoft.Crm.Sdk.Messages.AddSolutionComponentRequest>(request =>
            {
                AddAppExpansion(service!);
                return new Microsoft.Crm.Sdk.Messages.AddSolutionComponentResponse();
            })
            .WithExecutionMock<Microsoft.Crm.Sdk.Messages.RemoveSolutionComponentRequest>(request =>
            {
                var remove = (Microsoft.Crm.Sdk.Messages.RemoveSolutionComponentRequest)request;
                removed.Add(remove);
                service!.Delete(SolutionComponent.EntityLogicalName, s_expandedComponentRowId);
                return new Microsoft.Crm.Sdk.Messages.RemoveSolutionComponentResponse();
            })
            .Build();

        await Assert.That(context.Execute(new AddAppSettings { Target = TargetSolutionName, App = AppUniqueName })).IsTrue();

        await Assert.That(removed.Count).IsEqualTo(1);
        await Assert.That(removed[0].ComponentId).IsEqualTo(s_expandedComponentId);
        await Assert.That(removed[0].ComponentType).IsEqualTo(SolutionComponent.Options.ComponentType.Entity);
        await Assert.That(removed[0].SolutionUniqueName).IsEqualTo(TargetSolutionName);
    }

    [Test]
    public async Task ShouldNotSubmitMutationsOnDryRun()
    {
        TestConsole.Profile.Width = 500;
        var addCount = 0;
        var removeCount = 0;
        var context = CreateBuilder()
            .WithExecutionMock<Microsoft.Crm.Sdk.Messages.AddSolutionComponentRequest>(_ =>
            {
                addCount++;
                return new Microsoft.Crm.Sdk.Messages.AddSolutionComponentResponse();
            })
            .WithExecutionMock<Microsoft.Crm.Sdk.Messages.RemoveSolutionComponentRequest>(_ =>
            {
                removeCount++;
                return new Microsoft.Crm.Sdk.Messages.RemoveSolutionComponentResponse();
            })
            .Build();

        await Assert.That(context.Execute(new AddAppSettings
        {
            Target = TargetSolutionName,
            App = AppUniqueName,
            DryRun = true
        })).IsTrue();

        await Assert.That(addCount).IsEqualTo(0);
        await Assert.That(removeCount).IsEqualTo(0);
        await Assert.That(TestConsole.Output).Contains("--dry-run: no changes were made");
        await Assert.That(TestConsole.Output).Contains("New non-app-bound components");
    }

    [Test]
    public async Task ShouldReportAppAdditionFailureWithoutCleanup()
    {
        TestConsole.Profile.Width = 500;
        var removeCount = 0;
        var context = CreateBuilder(includeDefinitions: true)
            .WithExecutionMock<Microsoft.Crm.Sdk.Messages.AddSolutionComponentRequest>(_ =>
                throw new FaultException<OrganizationServiceFault>(new OrganizationServiceFault(), "App add denied"))
            .WithExecutionMock<Microsoft.Crm.Sdk.Messages.RemoveSolutionComponentRequest>(_ =>
            {
                removeCount++;
                return new Microsoft.Crm.Sdk.Messages.RemoveSolutionComponentResponse();
            })
            .Build();

        await Assert.That(context.Execute(new AddAppSettings { Target = TargetSolutionName, App = AppUniqueName })).IsFalse();

        await Assert.That(removeCount).IsEqualTo(0);
        await Assert.That(TestConsole.Output).Contains("App add denied");
        await Assert.That(TestConsole.Output).Contains("Model-driven app add failed or unconfirmed");
    }

    [Test]
    public async Task ShouldReportPartialEffectsWhenCleanupFails()
    {
        TestConsole.Profile.Width = 500;
        FakeOrganizationServiceAsync? service = null;
        var removalCount = 0;
        var confirmedRemovalId = Guid.Empty;
        var failedRemovalId = Guid.Empty;
        var context = CreateBuilder(
                includeDefinitions: true,
                includeExistingComponent: true,
                onServiceCreated: fake => service = fake)
            .WithExecutionMock<Microsoft.Crm.Sdk.Messages.AddSolutionComponentRequest>(_ =>
            {
                AddAppExpansion(service!);
                service!.Create(new SolutionComponent(s_secondExpandedComponentRowId)
                {
                    [SolutionComponent.LogicalNames.ComponentType] =
                        new Microsoft.Xrm.Sdk.OptionSetValue(SolutionComponent.Options.ComponentType.Entity),
                    [SolutionComponent.LogicalNames.ObjectId] = s_secondExpandedComponentId,
                    [SolutionComponent.LogicalNames.SolutionId] = new EntityReference(Solution.EntityLogicalName, TargetSolutionId)
                });
                return new Microsoft.Crm.Sdk.Messages.AddSolutionComponentResponse();
            })
            .WithExecutionMock<Microsoft.Crm.Sdk.Messages.RemoveSolutionComponentRequest>(request =>
            {
                var component = (Microsoft.Crm.Sdk.Messages.RemoveSolutionComponentRequest)request;
                removalCount++;
                if (removalCount == 1)
                {
                    confirmedRemovalId = component.ComponentId;
                    var rowId = component.ComponentId == s_expandedComponentId
                        ? s_expandedComponentRowId
                        : s_secondExpandedComponentRowId;
                    service!.Delete(SolutionComponent.EntityLogicalName, rowId);
                    return new Microsoft.Crm.Sdk.Messages.RemoveSolutionComponentResponse();
                }

                failedRemovalId = component.ComponentId;
                throw new FaultException<OrganizationServiceFault>(new OrganizationServiceFault(), "Cleanup denied");
            })
            .Build();

        await Assert.That(context.Execute(new AddAppSettings { Target = TargetSolutionName, App = AppUniqueName })).IsFalse();

        await Assert.That(TestConsole.Output).Contains("Cleanup denied");
        await Assert.That(TestConsole.Output).Contains($"confirmed app addition '{AppUniqueName}'");
        await Assert.That(TestConsole.Output).Contains($"Confirmed cleanup removal: Entity {confirmedRemovalId}");
        await Assert.That(TestConsole.Output).Contains("App cleanup failed or unconfirmed");
        await Assert.That(TestConsole.Output).Contains($"Entity {failedRemovalId}");
        await Assert.That(TestConsole.Output).Contains("No rollback was attempted");
    }

    private CommandTestContextBuilder<AddAppCommand, AddAppSettings> CreateBuilder(
        bool includeTarget = true,
        bool targetIsManaged = false,
        bool includeApp = true,
        bool includeDefinitions = false,
        bool includeExistingComponent = false,
        Action<FakeOrganizationServiceAsync>? onServiceCreated = null)
    {
        return GetBuilder().WithMetaData(BuildAppModuleMetadata()).WithData(fake =>
        {
            onServiceCreated?.Invoke(fake);
            return PrepareData(includeTarget, targetIsManaged, includeApp, includeDefinitions, includeExistingComponent);
        });
    }

    private static void AddAppExpansion(FakeOrganizationServiceAsync service)
    {
        service.Create(new SolutionComponent(Guid.NewGuid())
        {
            [SolutionComponent.LogicalNames.ComponentType] =
                new Microsoft.Xrm.Sdk.OptionSetValue(CopyComponentsContext.AppModuleComponentType),
            [SolutionComponent.LogicalNames.ObjectId] = s_appId,
            [SolutionComponent.LogicalNames.SolutionId] = new EntityReference(Solution.EntityLogicalName, TargetSolutionId)
        });
        service.Create(new SolutionComponent(Guid.NewGuid())
        {
            [SolutionComponent.LogicalNames.ComponentType] =
                new Microsoft.Xrm.Sdk.OptionSetValue(AppSettingComponentType),
            [SolutionComponent.LogicalNames.ObjectId] = s_appSettingComponentId,
            [SolutionComponent.LogicalNames.SolutionId] = new EntityReference(Solution.EntityLogicalName, TargetSolutionId)
        });
        service.Create(new SolutionComponent(s_expandedComponentRowId)
        {
            [SolutionComponent.LogicalNames.ComponentType] =
                new Microsoft.Xrm.Sdk.OptionSetValue(SolutionComponent.Options.ComponentType.Entity),
            [SolutionComponent.LogicalNames.ObjectId] = s_expandedComponentId,
            [SolutionComponent.LogicalNames.SolutionId] = new EntityReference(Solution.EntityLogicalName, TargetSolutionId)
        });
    }

    private static IEnumerable<Entity> PrepareData(
        bool includeTarget = true,
        bool targetIsManaged = false,
        bool includeApp = true,
        bool includeDefinitions = false,
        bool includeExistingComponent = false)
    {
        var target = new Solution(TargetSolutionId)
        {
            UniqueName = TargetSolutionName,
            [Solution.LogicalNames.IsManaged] = targetIsManaged
        };
        var entities = new List<Entity>();
        if (includeTarget)
        {
            entities.Add(target);
        }

        if (includeApp)
        {
            entities.Add(new Entity("appmodule", s_appId)
            {
                ["appmoduleid"] = s_appId,
                ["uniquename"] = AppUniqueName
            });
        }

        if (includeExistingComponent)
        {
            entities.Add(new SolutionComponent(s_preExistingComponentRowId)
            {
                [SolutionComponent.LogicalNames.ComponentType] =
                    new Microsoft.Xrm.Sdk.OptionSetValue(SolutionComponent.Options.ComponentType.Entity),
                [SolutionComponent.LogicalNames.ObjectId] = s_preExistingComponentId,
                [SolutionComponent.LogicalNames.SolutionId] = target.ToEntityReference()
            });
        }

        if (includeDefinitions)
        {
            entities.AddRange([
                new SolutionComponentDefinition(Guid.NewGuid())
                {
                    ["solutioncomponenttype"] = CopyComponentsContext.AppModuleComponentType,
                    ["name"] = "AppModule"
                },
                new SolutionComponentDefinition(Guid.NewGuid())
                {
                    ["solutioncomponenttype"] = SolutionComponent.Options.ComponentType.Entity,
                    ["name"] = "Entity"
                },
                new SolutionComponentDefinition(Guid.NewGuid())
                {
                    ["solutioncomponenttype"] = AppSettingComponentType,
                    ["name"] = "AppSetting"
                }
            ]);
        }

        return entities;
    }

    private static readonly Guid TargetSolutionId = Guid.NewGuid();

    private static EntityMetadata BuildAppModuleMetadata()
    {
        var metadata = new EntityMetadata { LogicalName = "appmodule" };
        dgt.power.tests.Extensions.MetadataExtensions.SetSealedPropertyValue(metadata, nameof(EntityMetadata.PrimaryIdAttribute), "appmoduleid");
        dgt.power.tests.Extensions.MetadataExtensions.SetAttributeCollection(metadata, [
            new AttributeMetadata { LogicalName = "appmoduleid" },
            new AttributeMetadata { LogicalName = "uniquename" }
        ]);
        return metadata;
    }
}
