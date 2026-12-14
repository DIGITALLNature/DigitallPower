// SPDX-FileCopyrightText: DIGITALL Nature
// SPDX-License-Identifier: MS-RL

using dgt.power.plugin.Deployment.Local;
using dgt.power.plugin.Models;

namespace dgt.power.plugin.Deployment.Reconciliation;

internal sealed record StandaloneDeploymentChanges(
    LocalAssembly Desired,
    Guid? ExistingAssemblyId,
    bool UpdateContent,
    RegistrationChanges Registrations,
    IReadOnlyDictionary<PluginStepReference, ResolvedSdkMessage> Messages,
    IReadOnlyList<RemoteAssembly> ExpectedAssemblies,
    RemoteAssembly? AssemblyToDelete,
    IReadOnlyList<CustomApiChange> CustomApis,
    StandaloneSolutionChanges? Solution,
    IReadOnlyList<DataProviderChange> Providers,
    IReadOnlyDictionary<Guid, RegistrationSnapshot> ExpectedRegistrationSnapshots)
{
    internal int DestructiveCount => Registrations.DestructiveCount + CustomApis.Count(api => api.PreviousHandlerId is not null) +
        Providers.Sum(provider => provider.DestructiveCount) + (AssemblyToDelete is null ? 0 : 1);

    internal bool HasChanges
    {
        get
        {
            if (ExistingAssemblyId is null || UpdateContent || AssemblyToDelete is not null)
            {
                return true;
            }

            return Registrations.HasChanges || CustomApis.Count > 0 || Solution is { HasChanges: true } || Providers.Count > 0;
        }
    }
}
