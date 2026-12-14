// SPDX-FileCopyrightText: DIGITALL Nature
// SPDX-License-Identifier: MS-RL

using dgt.power.plugin.Deployment.Local;
using dgt.power.plugin.Models;

namespace dgt.power.plugin.Deployment.Reconciliation;

internal sealed record RegistrationSnapshot(
    IReadOnlyList<RemotePluginType> Types,
    IReadOnlyDictionary<Guid, IReadOnlyList<RemotePluginStep>> StepsByType,
    IReadOnlyDictionary<Guid, IReadOnlyList<RemotePluginStepImage>> ImagesByStep)
{
    internal bool Matches(RegistrationSnapshot other)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (!Types.OrderBy(type => type.Id).SequenceEqual(other.Types.OrderBy(type => type.Id)) ||
            StepsByType.Count != other.StepsByType.Count ||
            ImagesByStep.Count != other.ImagesByStep.Count)
        {
            return false;
        }

        foreach (var (typeId, steps) in StepsByType)
        {
            if (!other.StepsByType.TryGetValue(typeId, out var otherSteps))
            {
                return false;
            }

            var declarativeSteps = steps.Where(step => LocalPluginStepValidator.IsDeclarativeStage(step.Stage)).OrderBy(step => step.Id).ToArray();
            var otherDeclarativeSteps = otherSteps.Where(step => LocalPluginStepValidator.IsDeclarativeStage(step.Stage)).OrderBy(step => step.Id).ToArray();
            if (declarativeSteps.Length != otherDeclarativeSteps.Length ||
                !declarativeSteps.Zip(otherDeclarativeSteps, Matches).All(matches => matches))
            {
                return false;
            }
        }

        foreach (var (stepId, images) in ImagesByStep)
        {
            if (!other.ImagesByStep.TryGetValue(stepId, out var otherImages) ||
                images.Count != otherImages.Count ||
                !images.OrderBy(image => image.Id).Zip(otherImages.OrderBy(image => image.Id), Matches).All(matches => matches))
            {
                return false;
            }
        }

        return true;
    }

    private static bool Matches(RemotePluginStep left, RemotePluginStep right) =>
        (left with { FilterAttributes = null }) == (right with { FilterAttributes = null }) &&
        SameStrings(left.FilterAttributes, right.FilterAttributes);

    private static bool Matches(RemotePluginStepImage left, RemotePluginStepImage right) =>
        (left with { Attributes = null }) == (right with { Attributes = null }) &&
        SameStrings(left.Attributes, right.Attributes);

    private static bool SameStrings(IReadOnlyList<string>? left, IReadOnlyList<string>? right) =>
        (left ?? []).Order(StringComparer.Ordinal).SequenceEqual((right ?? []).Order(StringComparer.Ordinal), StringComparer.Ordinal);
}
