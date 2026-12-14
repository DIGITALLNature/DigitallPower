// SPDX-FileCopyrightText: DIGITALL Nature
// SPDX-License-Identifier: MS-RL

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Collections;
using System.Text;
using dgt.power.codegeneration.Extensions;
using dgt.power.codegeneration.Logic;
using dgt.power.codegeneration.Model;
using dgt.power.codegeneration.Templates.tsl.ViewModels;
using Fluid;
using Fluid.Values;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Metadata;
using Spectre.Console;

namespace dgt.power.codegeneration.Templates;

// Fluid callback names are part of the template DSL and must stay stable.
[SuppressMessage(
    "Naming",
    "VSTHRD200:Use Async suffix for async methods",
    Justification = "Filter callback names map to Liquid DSL tokens and are intentionally non-Async.")]
public static class CustomLiquidFilters
{
    private const string UniqueTokensStateKey = "dgt.power.codegeneration.uniqueTokens";
    private const string ConsoleStateKey = "dgt.power.codegeneration.console";
    private const string CurrentFilterStateKey = "dgt.power.codegeneration.currentFilter";

    public static void ConfigureTemplateContext(TemplateContext context, IAnsiConsole console)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(console);
        context.AmbientValues[ConsoleStateKey] = console;
    }

    public static bool TryGetCurrentFilter(TemplateContext context, out string? currentFilter)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.AmbientValues.TryGetValue(CurrentFilterStateKey, out var filterName) &&
            filterName is string filterAsString &&
            !string.IsNullOrWhiteSpace(filterAsString))
        {
            currentFilter = filterAsString;
            return true;
        }

        currentFilter = null;
        return false;
    }

#pragma warning disable IDE0060 // Remove unused parameter
    public static ValueTask<FluidValue> CamelCase(FluidValue input, FilterArguments arguments, TemplateContext context)
#pragma warning disable IDE0060 // Remove unused parameter
    {
        SetCurrentFilter(context, "camelcase");
        ArgumentNullException.ThrowIfNull(input);
        return StringValue.Create(Formatter.CamelCase(input.ToStringValue(context)));
    }

#pragma warning disable IDE0060 // Remove unused parameter
    public static ValueTask<FluidValue> Sanitize(FluidValue input, FilterArguments arguments, TemplateContext context)
#pragma warning disable IDE0060 // Remove unused parameter
    {
        SetCurrentFilter(context, "sanitize");
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(arguments);
        var allowWhiteSpace = arguments.HasNamed("allowWhiteSpace") && arguments["allowWhiteSpace"].ToBooleanValue(context);
        var allowSafeStringChars = arguments.HasNamed("allowSafeStringChars") &&
                                   arguments["allowSafeStringChars"].ToBooleanValue(context);
        var allowFirstNumber = arguments.HasNamed("allowFirstNumber") &&
                               arguments["allowFirstNumber"].ToBooleanValue(context);

        return StringValue.Create(Formatter.Sanitize(input.ToStringValue(context), allowWhiteSpace, allowSafeStringChars,
            allowFirstNumber));
    }

    public static ValueTask<FluidValue> Unique(FluidValue input, FilterArguments arguments, TemplateContext context)
#pragma warning disable IDE0060 // Remove unused parameter
    {
        SetCurrentFilter(context, "unique");
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(context);
        var scope = arguments.At(0).ToStringValue(context);
        var uniqueValue = input.ToStringValue(context);
        var usedTokensByScope = GetOrCreateUniqueTokensByScope(context);

        if (!usedTokensByScope.TryGetValue(scope, out var usedTokens))
        {
            usedTokens = new HashSet<string>(StringComparer.Ordinal);
            usedTokensByScope[scope] = usedTokens;
        }

        var sb = new StringBuilder(uniqueValue);
        while (!usedTokens.Add(sb.ToString()))
        {
            sb.Append('_');
        }

        return StringValue.Create(sb.ToString());
    }

#pragma warning disable IDE0060 // Remove unused parameter
    public static ValueTask<FluidValue> Controltype(FluidValue input, FilterArguments arguments, TemplateContext context)
#pragma warning disable IDE0060 // Remove unused parameter
    {
        SetCurrentFilter(context, "controltype");
        ArgumentNullException.ThrowIfNull(input);
        return StringValue.Create(GetAttributeByLogicalName(input, arguments, context).DefinitelyTypedControlType);
    }

#pragma warning disable IDE0060 // Remove unused parameter
    public static ValueTask<FluidValue> Attributetype(FluidValue input, FilterArguments arguments, TemplateContext context)
#pragma warning disable IDE0060 // Remove unused parameter
    {
        SetCurrentFilter(context, "attributetype");
        ArgumentNullException.ThrowIfNull(input);
        return StringValue.Create(GetAttributeByLogicalName(input, arguments, context).DefinitelyTypedAttributeType);
    }

    public static ValueTask<FluidValue> GetControlXrmMockFormFromAttribute(FluidValue input, FilterArguments arguments, TemplateContext context)
#pragma warning restore IDE0060 // Remove unused parameter
    {
        SetCurrentFilter(context, "xrmMockControlType");
        ArgumentNullException.ThrowIfNull(input);
        return StringValue.Create(GetAttributeByLogicalName(input, arguments, context).XrmMockControlType);
    }

    public static ValueTask<FluidValue> GetRequiredAttributeLevel(FluidValue input, FilterArguments arguments, TemplateContext context)
#pragma warning restore IDE0060 // Remove unused parameter
    {
        SetCurrentFilter(context, "requiredAttributeLevel");
        ArgumentNullException.ThrowIfNull(input);
        return StringValue.Create(GetAttributeByLogicalName(input, arguments, context).RequiredLevel);
    }
    public static ValueTask<FluidValue> XrmMockAttributetype(FluidValue input, FilterArguments arguments, TemplateContext context)
#pragma warning disable IDE0060 // Remove unused parameter
    {
        SetCurrentFilter(context, "xrmMockAttributeType");
        ArgumentNullException.ThrowIfNull(input);
        return StringValue.Create(GetAttributeByLogicalName(input, arguments, context).XrmMockTypeAttributeType);
    }

#pragma warning disable IDE0060 // Remove unused parameter
    public static ValueTask<FluidValue> Localize(FluidValue input, FilterArguments arguments, TemplateContext context)
#pragma warning restore IDE0060 // Remove unused parameter
    {
        SetCurrentFilter(context, "localize");
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(arguments);
        var label = (Label)input.ToObjectValue(context);
        var languageCode = arguments.At(0).ToObjectValue(context);

        return languageCode == null
            ? StringValue.Create(label.GetLocalizedLabel())
            : StringValue.Create(label.GetLocalizedLabel(Convert.ToInt32(languageCode, CultureInfo.InvariantCulture)));
    }

#pragma warning disable IDE0060 // Remove unused parameter
    public static ValueTask<FluidValue> GetControlTypeFromFormControl(FluidValue input, FilterArguments arguments, TemplateContext context)
#pragma warning restore IDE0060 // Remove unused parameter
    {
        SetCurrentFilter(context, "formControlType");
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(arguments);
        return StringValue.Create(GetControlByControlName(input, arguments, context)?.DefinitelyTypedControlType);
    }

    public static ValueTask<FluidValue> IsAttributeInList(FluidValue input, FilterArguments arguments, TemplateContext context)
    {
        SetCurrentFilter(context, "isAttributeInList");
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(arguments);
        var value = input.ToStringValue(context);
        var result = QueryAttributeByLogicalName(value, arguments, context);
        return BooleanValue.Create(result != null);
    }

#pragma warning disable IDE0060 // Remove unused parameter
    public static ValueTask<FluidValue> GetAttributeItem(FluidValue input, FilterArguments arguments, TemplateContext context)
#pragma warning disable IDE0060 // Remove unused parameter
    {
        SetCurrentFilter(context, "getAttributeItem");
        ArgumentNullException.ThrowIfNull(input);
        return ObjectValue.Create(GetAttributeByLogicalName(input, arguments, context));
    }


    private static Dictionary<string, HashSet<string>> GetOrCreateUniqueTokensByScope(TemplateContext context)
    {
        if (context.AmbientValues.TryGetValue(UniqueTokensStateKey, out var currentTokensByScope) &&
            currentTokensByScope is Dictionary<string, HashSet<string>> usedTokensByScope)
        {
            return usedTokensByScope;
        }

        var uniqueTokensByScope = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        context.AmbientValues[UniqueTokensStateKey] = uniqueTokensByScope;
        return uniqueTokensByScope;
    }

    private static void SetCurrentFilter(TemplateContext context, string filterName)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentException.ThrowIfNullOrWhiteSpace(filterName);
        context.AmbientValues[CurrentFilterStateKey] = filterName;
    }

    private static FormControlViewModel? GetControlByControlName(
        FluidValue input,
        FilterArguments arguments,
        TemplateContext context)
    {
        var scope = arguments.At(0).ToObjectValue(context);
        var value = input.ToStringValue(context);

        return ConvertSequence(scope, item => item switch
        {
            FormControlViewModel control => control,
            FormXmlControlData formData => new FormControlViewModel(formData),
            _ => throw new InvalidOperationException(
                $"The form-control filter received an unsupported item type '{item?.GetType().FullName ?? "null"}'.")
        }, "form controls").SingleOrDefault(control => control.ControlName == value);
    }

    private static AttributeMetadataViewModel GetAttributeByLogicalName(FluidValue input, FilterArguments arguments, TemplateContext context)
    {
        var value = input.ToStringValue(context);
        var result = QueryAttributeByLogicalName(value, arguments, context);
        if (result != null)
        {
            return result;
        }
        GetConsole(context).MarkupLine($"[red]Warning:[/] cant find Attributemetadata for: {value}");
        return new AttributeMetadataViewModel(new AttributeMetadata{LogicalName = value, RequiredLevel = new AttributeRequiredLevelManagedProperty(AttributeRequiredLevel.None)});
    }

    private static AttributeMetadataViewModel? QueryAttributeByLogicalName(
        string? value,
        FilterArguments arguments,
        TemplateContext context)
    {
        var scope = arguments.At(0).ToObjectValue(context);
        var result = ConvertSequence(scope, item => item switch
        {
            AttributeMetadataViewModel attribute => attribute,
            AttributeMetadata metadata => new AttributeMetadataViewModel(metadata),
            _ => throw new InvalidOperationException(
                $"The attribute filter received an unsupported item type '{item?.GetType().FullName ?? "null"}'.")
        }, "attributes").SingleOrDefault(attribute => attribute.LogicalName == value);
        if (result != null)
        {
            return result;
        }
        return null;
    }

    private static IEnumerable<T> ConvertSequence<T>(object? value, Func<object?, T> convert, string description)
    {
        if (value is not IEnumerable items)
        {
            throw new InvalidOperationException($"The filter argument must be a sequence of {description}.");
        }

        return items.Cast<object?>().Select(convert);
    }

    private static IAnsiConsole GetConsole(TemplateContext context)
    {
        if (context.AmbientValues.TryGetValue(ConsoleStateKey, out var contextConsole) &&
            contextConsole is IAnsiConsole console)
        {
            return console;
        }

        return AnsiConsole.Console;
    }
}
