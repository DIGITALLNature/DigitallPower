// SPDX-FileCopyrightText: DIGITALL Nature
// SPDX-License-Identifier: MS-RL

using dgt.power.common;
using dgt.power.common.Storage;
using NuGet.Common;
using NuGet.Protocol.Core.Types;
using Spectre.Console.Cli;
using Spectre.Console.Testing;

namespace dgt.power.cli.tests;

[NotInParallel("CiEnvironmentVariables")]
public class VersionCheckInterceptorTests
{
    [Test]
    public async Task Intercept_NuGetUnavailable_ContinuesAndRecordsCheckAttempt()
    {
        var savedVariables = ExecutionEnvironment.CiEnvironmentVariables
            .ToDictionary(variable => variable, Environment.GetEnvironmentVariable);
        var directory = Directory.CreateTempSubdirectory("dgtp-version-check-");
        try
        {
            foreach (var variable in ExecutionEnvironment.CiEnvironmentVariables)
            {
                Environment.SetEnvironmentVariable(variable, null);
            }

            var home = new DgtpHome(directory.FullName);
            var stateStore = new StateStore(home);
            var metadata = Mock.Of<PackageMetadataResource>();
            metadata.GetMetadataAsync(
                    Any<string>(),
                    Any<bool>(),
                    Any<bool>(),
                    Any<SourceCacheContext>(),
                    Any<ILogger>(),
                    Any<CancellationToken>())
                .Throws(new HttpRequestException("NuGet is unavailable."));
            using var console = new TestConsole();
            var interceptor = new VersionCheckInterceptor(stateStore, metadata.Object, console);

            interceptor.Intercept(CreateCommandContext(), new TestSettings());

            await Assert.That(stateStore.LastVersionCheckOn).IsEqualTo(DateTime.Today);
            await Assert.That(console.Output).Contains("Could not check for a new version");
        }
        finally
        {
            foreach (var (variable, value) in savedVariables)
            {
                Environment.SetEnvironmentVariable(variable, value);
            }

            directory.Delete(recursive: true);
        }
    }

    private static CommandContext CreateCommandContext() =>
        new(Enumerable.Empty<string>(), new EmptyRemainingArguments(), "test", null);

    private sealed class TestSettings : CommandSettings;

    private sealed class EmptyRemainingArguments : IRemainingArguments
    {
        public ILookup<string, string?> Parsed =>
            Array.Empty<KeyValuePair<string, string?>>().ToLookup(value => value.Key, value => value.Value);

        public IReadOnlyList<string> Raw => Array.Empty<string>();
    }
}
