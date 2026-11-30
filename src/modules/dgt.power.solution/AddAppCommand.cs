// SPDX-FileCopyrightText: DIGITALL Nature
// SPDX-License-Identifier: MS-RL

using System.ServiceModel;
using dgt.power.common;
using dgt.power.dataverse;
using dgt.power.solution.Base;
using Microsoft.Crm.Sdk.Messages;
using Microsoft.PowerPlatform.Dataverse.Client;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using Spectre.Console;

namespace dgt.power.solution;

// ReSharper disable once ClassNeverInstantiated.Global — instantiated by the DI container via Spectre.Console.Cli
public class AddAppCommand(
    ICommandSpanFactory spans,
    IDataverseConnection connection,
    IAnsiConsole console)
    : PowerCommand<AddAppSettings>(spans, console)
{
    protected override async Task<bool> RunAsync(AddAppSettings settings, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(settings.Target))
        {
            Console.MarkupLine("[red]Invalid or empty target solution name[/]");
            return false;
        }

        if (string.IsNullOrWhiteSpace(settings.App))
        {
            Console.MarkupLine("[red]--app is required and must contain a model-driven app unique name[/]");
            return false;
        }

        var orgService = await connection.GetServiceAsync();
        var target = await RetrieveSolutionAsync(orgService, settings.Target, cancellationToken);
        if (target == null)
        {
            Console.MarkupLine($"[red]Target solution '{Markup.Escape(settings.Target)}' not found[/]");
            return false;
        }

        if (target.IsManaged == true)
        {
            Console.MarkupLine($"[red]Target solution '{Markup.Escape(settings.Target)}' is managed - components can only be added to an unmanaged solution[/]");
            return false;
        }

        var app = await RetrieveAppAsync(orgService, settings.App, cancellationToken);
        if (app == null)
        {
            Console.MarkupLine($"[red]Model-driven app '{Markup.Escape(settings.App)}' not found[/]");
            return false;
        }

        var appId = app.GetAttributeValue<Guid>("appmoduleid");
        if (appId == Guid.Empty)
        {
            Console.MarkupLine($"[red]Model-driven app '{Markup.Escape(settings.App)}' has no valid appmoduleid[/]");
            return false;
        }

        if (settings.DryRun)
        {
            Console.MarkupLine(
                $"Would add model-driven app [green]{Markup.Escape(settings.App)}[/] to solution [green]{Markup.Escape(target.UniqueName!)}[/]. " +
                "New non-app-bound components added by Dataverse during this operation will be removed.");
            Console.MarkupLine("[yellow]--dry-run: no changes were made[/]");
            return true;
        }

        var definitionsByType = await CopyComponentsContext.RetrieveComponentDefinitionsAsync(orgService, cancellationToken);
        var membershipBefore = await SolutionComponentMembership.RetrieveKeysAsync(orgService, target.Id, cancellationToken);
        var removedComponents = new List<(int ComponentType, Guid ObjectId)>();
        var alreadyGoneComponents = new List<(int ComponentType, Guid ObjectId)>();
        var appAdded = false;
        var completed = false;
        string? pendingEffect = null;
        try
        {
            await Console.Status()
                .Spinner(Spinner.Known.Pong)
                .SpinnerStyle(Style.Parse("green bold"))
                .StartAsync($"Adding model-driven app '{Markup.Escape(settings.App)}' to solution '{Markup.Escape(target.UniqueName!)}'...", async status =>
                {
                    status.Status($"Adding model-driven app {Markup.Escape(settings.App)}...");
                    pendingEffect = $"Model-driven app add failed or unconfirmed: {settings.App}";
                    await orgService.ExecuteAsync(new AddSolutionComponentRequest
                    {
                        ComponentId = appId,
                        ComponentType = CopyComponentsContext.AppModuleComponentType,
                        SolutionUniqueName = target.UniqueName!,
                        AddRequiredComponents = false
                    }, cancellationToken);
                    appAdded = true;
                    pendingEffect = null;

                    pendingEffect = "Automatic component membership read failed; app was added but cleanup is incomplete or unconfirmed";
                    var membershipAfter = await SolutionComponentMembership.RetrieveKeysAsync(orgService, target.Id, cancellationToken);
                    pendingEffect = null;

                    var orderedRemovals = SolutionComponentMembership.FindNewKeys(membershipBefore, membershipAfter)
                        .Where(key => key.ComponentType != CopyComponentsContext.AppModuleComponentType &&
                            !definitionsByType.GetValueOrDefault(key.ComponentType).IsAppBound)
                        .OrderBy(static key => key.ComponentType == SolutionComponent.Options.ComponentType.Entity ? 1 : 0)
                        .ToList();

                    for (var index = 0; index < orderedRemovals.Count; index++)
                    {
                        var component = orderedRemovals[index];
                        var typeName = TypeNameOf(definitionsByType, component.ComponentType);
                        status.Status($"Removing automatically added component {Markup.Escape(typeName)} {component.ObjectId} ({index + 1}/{orderedRemovals.Count})...");
                        pendingEffect = $"App cleanup failed or unconfirmed: {typeName} {component.ObjectId}";
                        try
                        {
                            await orgService.ExecuteAsync(new RemoveSolutionComponentRequest
                            {
                                ComponentId = component.ObjectId,
                                ComponentType = component.ComponentType,
                                SolutionUniqueName = target.UniqueName!
                            }, cancellationToken);
                            removedComponents.Add(component);
                            pendingEffect = null;
                        }
                        catch (FaultException<OrganizationServiceFault>)
                        {
                            var currentMembership = await SolutionComponentMembership.RetrieveKeysAsync(orgService, target.Id, cancellationToken);
                            if (currentMembership.Contains(component))
                            {
                                throw;
                            }

                            alreadyGoneComponents.Add(component);
                            pendingEffect = null;
                        }
                    }
                });
            completed = true;
        }
        catch (FaultException<OrganizationServiceFault> exception)
        {
            Console.MarkupLine($"[red]App add or cleanup failed: {Markup.Escape(exception.Message)}[/]");
            return false;
        }
        finally
        {
            if (!completed)
            {
                var additionResult = appAdded
                    ? $"confirmed app addition '{Markup.Escape(settings.App)}'"
                    : "no confirmed app addition";
                Console.MarkupLine(
                    $"[red]Failed: {additionResult}; {removedComponents.Count} confirmed cleanup removal(s), " +
                    $"{alreadyGoneComponents.Count} component(s) already gone. No rollback was attempted.[/]");
                foreach (var component in removedComponents)
                {
                    Console.MarkupLine(
                        $"[green]Confirmed cleanup removal: {Markup.Escape(TypeNameOf(definitionsByType, component.ComponentType))} {component.ObjectId}[/]");
                }

                foreach (var component in alreadyGoneComponents)
                {
                    Console.MarkupLine(
                        $"[yellow]Component already gone during cleanup: {Markup.Escape(TypeNameOf(definitionsByType, component.ComponentType))} {component.ObjectId}[/]");
                }

                if (pendingEffect is not null)
                {
                    Console.MarkupLine($"[yellow]{Markup.Escape(pendingEffect)}. In-flight server effects may be uncertain.[/]");
                }
            }
        }

        Console.MarkupLine(
            $"Added model-driven app [green]{Markup.Escape(settings.App)}[/] to solution [green]{Markup.Escape(target.UniqueName!)}[/]. " +
            $"Removed {removedComponents.Count} automatically added non-app-bound component(s); {alreadyGoneComponents.Count} were already gone.");
        foreach (var component in removedComponents)
        {
            Console.MarkupLine(
                $"  [grey]{Markup.Escape(TypeNameOf(definitionsByType, component.ComponentType))}: {component.ObjectId}[/]");
        }

        Console.MarkupLine("[yellow]Validate the app before deployment; removed components may be referenced by the app.[/]");
        return true;
    }

    private static string TypeNameOf(
        IReadOnlyDictionary<int, SolutionComponentDefinitionInfo> definitionsByType,
        int componentType) =>
        definitionsByType.GetValueOrDefault(componentType).Name ?? $"componenttype {componentType}";

    private static async Task<Solution?> RetrieveSolutionAsync(
        IOrganizationServiceAsync2 orgService,
        string uniqueName,
        CancellationToken cancellationToken)
    {
        var query = new QueryExpression(Solution.EntityLogicalName)
        {
            NoLock = true,
            ColumnSet = new ColumnSet(Solution.LogicalNames.UniqueName, Solution.LogicalNames.IsManaged)
        };
        query.Criteria.AddCondition(Solution.LogicalNames.UniqueName, ConditionOperator.Equal, uniqueName);

        return (await orgService.RetrieveMultipleAsync(query, cancellationToken)).Entities
            .Select(static entity => entity.ToEntity<Solution>())
            .SingleOrDefault();
    }

    private static async Task<Entity?> RetrieveAppAsync(
        IOrganizationServiceAsync2 orgService,
        string uniqueName,
        CancellationToken cancellationToken)
    {
        var query = new QueryExpression("appmodule")
        {
            NoLock = true,
            ColumnSet = new ColumnSet("appmoduleid", "uniquename")
        };
        query.Criteria.AddCondition("uniquename", ConditionOperator.Equal, uniqueName);

        return (await orgService.RetrieveMultipleAsync(query, cancellationToken)).Entities.SingleOrDefault();
    }
}
