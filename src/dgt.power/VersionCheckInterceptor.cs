// SPDX-FileCopyrightText: DIGITALL Nature
// SPDX-License-Identifier: MS-RL

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Net.Http;
using dgt.power.common;
using dgt.power.common.Storage;
using NuGet.Common;
using NuGet.Protocol.Core.Types;
using Spectre.Console;
using Spectre.Console.Cli;

namespace dgt.power;

public class VersionCheckInterceptor(
    StateStore stateStore,
    PackageMetadataResource packageMetadataClient,
    IAnsiConsole console)
    : ICommandInterceptor
{
    private const int CheckBarrierInDays = 3;
    private static readonly TimeSpan s_checkTimeout = TimeSpan.FromSeconds(5);

    public void Intercept(CommandContext context, CommandSettings settings)
    {
        if (ExecutionEnvironment.IsCiAgent)
        {
            console.MarkupLine("[grey]Build agent detected - abort check for new version.[/]");
            return;
        }

        var today = DateTime.Today;
        var daysSinceLastCheck = (today - stateStore.LastVersionCheckOn.Date).TotalDays;
        if (daysSinceLastCheck > CheckBarrierInDays)
        {
            try
            {
                using var timeout = new CancellationTokenSource(s_checkTimeout);
                CheckForNewVersion(timeout.Token);
            }
            catch (Exception exception) when (
                exception is HttpRequestException or IOException or FatalProtocolException or OperationCanceledException)
            {
                console.MarkupLine("[grey]Could not check for a new version; continuing.[/]");
            }
            finally
            {
                stateStore.SetLastVersionCheckOn(today);
            }
        }
    }

    private void CheckForNewVersion(CancellationToken cancellationToken)
    {
        using var sourceCache = new SourceCacheContext();
        var packageMetadata = RunSynchronously(packageMetadataClient.GetMetadataAsync(
            "dgt.power",
            false,
            false,
            sourceCache,
            NullLogger.Instance,
            cancellationToken
        ), cancellationToken);
        var lastPackage = packageMetadata.OrderByDescending(package => package.Published).First();

        var localPackageVersion = typeof(VersionCheckInterceptor).Assembly.GetName().Version;
        var remoteVersion = lastPackage.Identity.Version.Version;
        if (remoteVersion > localPackageVersion)
        {
            console.MarkupLineInterpolated(CultureInfo.InvariantCulture, $"Theres a new version [green]({remoteVersion})[/] available");
            console.MarkupLine("[yellow]Consider upgrading dgt.power by running:[/]");
            console.MarkupLine("[grey]dotnet tool update -g dgt.power[/]");
        }
    }

    [SuppressMessage(
        "Usage",
        "VSTHRD002:Avoid problematic synchronous waits",
        Justification = "Spectre's ICommandInterceptor is synchronous. Version check runs once in CLI startup and has no async hook.")]
    private static T RunSynchronously<T>(Task<T> task, CancellationToken cancellationToken) =>
        task.WaitAsync(cancellationToken).ConfigureAwait(false).GetAwaiter().GetResult();
}
