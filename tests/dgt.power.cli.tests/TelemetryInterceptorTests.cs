// SPDX-FileCopyrightText: DIGITALL Nature
// SPDX-License-Identifier: MS-RL

using dgt.power.common;
using dgt.power.Telemetry;
using dgt.power.telemetry.Base;
using Spectre.Console.Cli;

namespace dgt.power.cli.tests;

[NotInParallel(nameof(PowerCommandTests))]
public class TelemetryInterceptorTests
{
    [Before(Test)]
    public Task ResetSuppression()
    {
        TelemetryState.SuppressForInvocation = false;
        return Task.CompletedTask;
    }

    [After(Test)]
    public Task CleanupSuppression()
    {
        TelemetryState.SuppressForInvocation = false;
        return Task.CompletedTask;
    }

    [Test]
    public async Task Intercept_SetsSuppression_WhenNoTelemetryIsTrue()
    {
        var initialized = false;
        var interceptor = new TelemetryInterceptor(() => initialized = true);
        var settings = new TestSettings { NoTelemetry = true };
        var context = CreateCommandContext();

        interceptor.Intercept(context, settings);

        await Assert.That(TelemetryState.SuppressForInvocation).IsTrue();
        await Assert.That(initialized).IsFalse();
    }

    [Test]
    public async Task Intercept_SuppressesTelemetryForDisableCommand()
    {
        var initialized = false;
        var interceptor = new TelemetryInterceptor(() => initialized = true);

        interceptor.Intercept(CreateCommandContext(), new TelemetryDisableSettings());

        await Assert.That(TelemetryState.SuppressForInvocation).IsTrue();
        await Assert.That(initialized).IsFalse();
    }

    [Test]
    public async Task Intercept_DoesNotSetSuppression_WhenNoTelemetryIsFalse()
    {
        var initialized = false;
        var interceptor = new TelemetryInterceptor(() => initialized = true);
        var settings = new TestSettings { NoTelemetry = false };
        var context = CreateCommandContext();

        interceptor.Intercept(context, settings);

        await Assert.That(TelemetryState.SuppressForInvocation).IsFalse();
        await Assert.That(initialized).IsTrue();
    }

    [Test]
    public async Task Intercept_DoesNotSetSuppression_WhenSettingsIsNotBaseProgramSettings()
    {
        var interceptor = new TelemetryInterceptor();
        var settings = new NonBaseSettings();
        var context = CreateCommandContext();

        interceptor.Intercept(context, settings);

        await Assert.That(TelemetryState.SuppressForInvocation).IsFalse();
    }

    private static CommandContext CreateCommandContext()
    {
        return new CommandContext(Enumerable.Empty<string>(), new EmptyRemainingArguments(), "test", null);
    }

    private sealed class TestSettings : BaseProgramSettings;

    private sealed class NonBaseSettings : CommandSettings;

    private sealed class EmptyRemainingArguments : IRemainingArguments
    {
        public ILookup<string, string?> Parsed =>
            Array.Empty<KeyValuePair<string, string?>>().ToLookup(x => x.Key, x => x.Value);

        public IReadOnlyList<string> Raw => Array.Empty<string>();
    }
}
