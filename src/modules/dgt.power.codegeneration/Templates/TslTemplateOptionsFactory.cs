// SPDX-FileCopyrightText: DIGITALL Nature
// SPDX-License-Identifier: MS-RL

using System.Globalization;
using dgt.power.codegeneration.Model;
using dgt.power.codegeneration.Templates.tsl.ViewModels;
using dgt.power.common;
using Fluid;
using Microsoft.Xrm.Sdk.Metadata;

namespace dgt.power.codegeneration.Templates;

internal static class TslTemplateOptionsFactory
{
    internal const int DefaultTemplateMaxSteps = 20_000;
    private const string StrictModeEnvironmentVariable = "DGTP_TSL_STRICT_MODE";
    internal const string MaxStepsEnvironmentVariable = "DGTP_TSL_MAX_STEPS";

    public static TemplateOptions Create() =>
        Create(
            Environment.GetEnvironmentVariable(StrictModeEnvironmentVariable),
            ExecutionEnvironment.IsCiAgent,
            Environment.GetEnvironmentVariable(MaxStepsEnvironmentVariable));

    internal static TemplateOptions Create(string? strictModeValue, bool isCiAgent, string? maxStepsValue)
    {
        var builder = new TemplateOptionsBuilder().WithMaxSteps(ResolveMaxSteps(maxStepsValue));
        ConfigureStrictValidationMode(builder, strictModeValue, isCiAgent);
        RegisterFilters(builder);
        RegisterValueConverters(builder);
        RegisterMemberAccess(builder);
        return builder.Build();
    }

    private static int ResolveMaxSteps(string? maxStepsValue)
    {
        if (string.IsNullOrWhiteSpace(maxStepsValue))
        {
            return DefaultTemplateMaxSteps;
        }

        if (!int.TryParse(maxStepsValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out var maxSteps) ||
            maxSteps <= 0)
        {
            throw new InvalidOperationException(
                $"Invalid {MaxStepsEnvironmentVariable} value '{maxStepsValue}'. Expected a positive integer.");
        }

        return maxSteps;
    }

    private static void ConfigureStrictValidationMode(
        TemplateOptionsBuilder options,
        string? strictModeValue,
        bool isCiAgent)
    {
        ArgumentNullException.ThrowIfNull(options);

        var strictModeEnabled = !string.IsNullOrWhiteSpace(strictModeValue)
            ? ExecutionEnvironment.IsTruthy(strictModeValue)
            : isCiAgent;

        if (!strictModeEnabled)
        {
            return;
        }

        options.WithUndefined((name, _) =>
            throw new InvalidOperationException(
                $"Undefined liquid value encountered in strict validation mode: '{name}'."));
    }

    private static void RegisterFilters(TemplateOptionsBuilder options)
    {
        ArgumentNullException.ThrowIfNull(options);
        LiquidTemplateEngine.RegisterCoreFilters(options);
        options.AddFilter("controltype", CustomLiquidFilters.Controltype);
        options.AddFilter("attributetype", CustomLiquidFilters.Attributetype);
        options.AddFilter("localize", CustomLiquidFilters.Localize);
        options.AddFilter("formControlType", CustomLiquidFilters.GetControlTypeFromFormControl);
        options.AddFilter("xrmMockAttributeType", CustomLiquidFilters.XrmMockAttributetype);
        options.AddFilter("xrmMockControlType", CustomLiquidFilters.GetControlXrmMockFormFromAttribute);
        options.AddFilter("requiredAttributeLevel", CustomLiquidFilters.GetRequiredAttributeLevel);
        options.AddFilter("getAttributeItem", CustomLiquidFilters.GetAttributeItem);
    }

    private static void RegisterValueConverters(TemplateOptionsBuilder options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.AddValueConverter(o => o is AttributeMetadata p ? new AttributeMetadataViewModel(p) : null);
        options.AddValueConverter(o => o is OptionMetadata l ? new OptionMetadataViewModel(l) : null);
        options.AddValueConverter(o => o is BpfControlDetail r ? new BpfControlViewModel(r) : null);
        options.AddValueConverter(o => o is FormXmlControlData r ? new FormControlViewModel(r) : null);
        options.AddValueConverter(o => o is WfParameter wp ? new CustomApiParameterViewModel(wp) : null);
        options.AddValueConverter(o => o is KeyValuePair<string, List<Option>> k ? new OptionViewModel(k) : null);
        options.AddValueConverter(o => o is KeyValuePair<string, SectionDetail> td ? new SectionDetailsViewModel(td) : null);
    }

    private static void RegisterMemberAccess(TemplateOptionsBuilder options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.ConfigureMemberAccess(strategy =>
        {
            LiquidTemplateEngine.RegisterModelMembers<AttributeMetadataViewModel>(strategy);
            LiquidTemplateEngine.RegisterModelMembers<OptionMetadataViewModel>(strategy);
            LiquidTemplateEngine.RegisterModelMembers<OptionViewModel>(strategy);
            LiquidTemplateEngine.RegisterModelMembers<Option>(strategy);
            LiquidTemplateEngine.RegisterModelMembers<SdkMessageViewModel>(strategy);
            LiquidTemplateEngine.RegisterModelMembers<FormDetail>(strategy);
            LiquidTemplateEngine.RegisterModelMembers<QuickViewFormControl>(strategy);
            LiquidTemplateEngine.RegisterModelMembers<FormAttributeData>(strategy);
            LiquidTemplateEngine.RegisterModelMembers<FormControlViewModel>(strategy);
            LiquidTemplateEngine.RegisterModelMembers<BpfControlViewModel>(strategy);
            LiquidTemplateEngine.RegisterModelMembers<CustomApiParameterViewModel>(strategy);
            LiquidTemplateEngine.RegisterModelMembers<TabDetail>(strategy);
            LiquidTemplateEngine.RegisterModelMembers<SectionDetailsViewModel>(strategy);
            LiquidTemplateEngine.RegisterModelMembers<SectionDetail>(strategy);
        });
    }
}
