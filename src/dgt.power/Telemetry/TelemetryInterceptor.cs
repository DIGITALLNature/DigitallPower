// SPDX-FileCopyrightText: DIGITALL Nature
// SPDX-License-Identifier: MS-RL

using dgt.power.common;
using dgt.power.telemetry.Base;
using Spectre.Console.Cli;

namespace dgt.power.Telemetry;

/// <summary>
/// Intercepts command execution to suppress telemetry for opted-out invocations.
/// </summary>
internal sealed class TelemetryInterceptor(Action? initialize = null) : ICommandInterceptor
{
    public void Intercept(CommandContext context, CommandSettings settings)
    {
        if (settings is BaseProgramSettings { NoTelemetry: true } or TelemetryDisableSettings)
        {
            TelemetryState.SuppressForInvocation = true;
            return;
        }

        initialize?.Invoke();
    }
}
