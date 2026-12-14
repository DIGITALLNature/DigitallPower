// SPDX-FileCopyrightText: DIGITALL Nature
// SPDX-License-Identifier: MS-RL

using System.Diagnostics.CodeAnalysis;
using dgt.power.codegeneration.Model;
using dgt.power.codegeneration.Templates.tsl.ViewModels;
using Fluid;
using Fluid.Values;

namespace dgt.power.codegeneration.Templates.dotnet;

// Fluid callback names are part of the template DSL and must stay stable.
[SuppressMessage(
    "Naming",
    "VSTHRD200:Use Async suffix for async methods",
    Justification = "Filter callback names map to Liquid DSL tokens and are intentionally non-Async.")]
public static class DotNetLiquidRenderer
{
    private const string ResourcePrefix = "dgt.power.codegeneration.Templates.dotnet";

    private static readonly TemplateOptions s_options = InitializeOptions();

    private static readonly string[] s_protectedNames = ["ExtensionData", "Parameters", "RequestId", "RequestName"];

    private static TemplateOptions InitializeOptions()
    {
        var options = new TemplateOptionsBuilder();
        LiquidTemplateEngine.RegisterCoreFilters(options);
        options.AddFilter("maskoverrides", MaskOverrides);
        options.AddValueConverter(o => o is KeyValuePair<string, List<Option>> k ? new OptionViewModel(k) : null);
        options.ConfigureMemberAccess(strategy =>
        {
            LiquidTemplateEngine.RegisterModelMembers<SdkMessageViewModel>(strategy);
            LiquidTemplateEngine.RegisterModelMembers<OptionViewModel>(strategy);
            LiquidTemplateEngine.RegisterModelMembers<Option>(strategy);
            LiquidTemplateEngine.RegisterModelMembers<WfAction>(strategy);
            LiquidTemplateEngine.RegisterModelMembers<WfParameter>(strategy);
            LiquidTemplateEngine.RegisterModelMembers<DotNetAttributeModel>(strategy);
            LiquidTemplateEngine.RegisterModelMembers<DotNetNavigationPropertyModel>(strategy);
            LiquidTemplateEngine.RegisterModelMembers<DotNetOptionFieldModel>(strategy);
            LiquidTemplateEngine.RegisterModelMembers<DotNetOptionModel>(strategy);
        });
        return options.Build();
    }

#pragma warning disable IDE0060
    public static ValueTask<FluidValue> MaskOverrides(FluidValue input, FilterArguments arguments, TemplateContext context)
#pragma warning restore IDE0060
    {
        ArgumentNullException.ThrowIfNull(input);
        var value = input.ToStringValue(context);
        return StringValue.Create(s_protectedNames.Contains(value) ? $"{value}Parameter" : value);
    }

    public static string Render(string templateName, TemplateContext context)
    {
        return LiquidTemplateEngine.Render(ResourcePrefix, templateName, context);
    }

    public static TemplateContext CreateContext()
    {
        return LiquidTemplateEngine.CreateContext(s_options);
    }
}
