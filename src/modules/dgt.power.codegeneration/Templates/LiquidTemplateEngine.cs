// SPDX-FileCopyrightText: DIGITALL Nature
// SPDX-License-Identifier: MS-RL

using System.Collections.Concurrent;
using System.Reflection;
using Fluid;

namespace dgt.power.codegeneration.Templates;

/// <summary>
/// Shared Liquid template engine providing parsing, caching, and core filter registration.
/// Domain-specific renderers delegate to this engine for template loading and rendering.
/// </summary>
public static class LiquidTemplateEngine
{
    private static readonly FluidParser s_parser = new(new FluidParserOptions { AllowParentheses = true });

    private static readonly ConcurrentDictionary<string, IFluidTemplate> s_templateCache = new();

    /// <summary>
    /// Registers the shared core filters on the options builder.
    /// </summary>
    /// <param name="options">The builder used to configure template options.</param>
    public static void RegisterCoreFilters(TemplateOptionsBuilder options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.AddFilter("camelcase", CustomLiquidFilters.CamelCase);
        options.AddFilter("sanitize", CustomLiquidFilters.Sanitize);
        options.AddFilter("unique", CustomLiquidFilters.Unique);
    }

    internal static void RegisterModelMembers<T>(MemberAccessStrategy strategy)
    {
        ArgumentNullException.ThrowIfNull(strategy);
        strategy.Register<T, object?>((model, name) =>
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public;
            var modelType = typeof(T);
            var property = modelType.GetProperty(name, flags);
            if (property is not null)
            {
                return property.GetValue(model);
            }

            return modelType.GetField(name, flags)?.GetValue(model);
        });
    }

    /// <summary>
    /// Loads and caches a parsed Liquid template from an embedded resource.
    /// </summary>
    /// <param name="resourcePrefix">The embedded resource namespace prefix (e.g. "dgt.power.codegeneration.Templates.dotnet")</param>
    /// <param name="templateName">The template file name (e.g. "Entity.dotnet.liquid")</param>
    public static IFluidTemplate LoadTemplate(string resourcePrefix, string templateName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resourcePrefix);
        ArgumentException.ThrowIfNullOrWhiteSpace(templateName);

        var cacheKey = $"{resourcePrefix}.{templateName}";
        return s_templateCache.GetOrAdd(cacheKey, _ => ParseEmbeddedTemplate(resourcePrefix, templateName));
    }

    /// <summary>
    /// Renders a cached template with the given context.
    /// </summary>
    public static string Render(string resourcePrefix, string templateName, TemplateContext context)
    {
        var template = LoadTemplate(resourcePrefix, templateName);
        return template.Render(context);
    }

    /// <summary>
    /// Creates a new TemplateContext with the given options.
    /// </summary>
    public static TemplateContext CreateContext(TemplateOptions options)
    {
        return new TemplateContext(options);
    }

    /// <summary>
    /// Creates a new TemplateContext with a model as root object.
    /// </summary>
    public static TemplateContext CreateContext(object model, TemplateOptions options)
    {
        return new TemplateContext(model, options);
    }

    private static IFluidTemplate ParseEmbeddedTemplate(string resourcePrefix, string templateName)
    {
        var resourceName = $"{resourcePrefix}.{templateName}";
        using var stream = typeof(LiquidTemplateEngine).Assembly.GetManifestResourceStream(resourceName);
        if (stream is null)
        {
            throw new InvalidOperationException($"Liquid template resource '{resourceName}' was not found.");
        }

        using var reader = new StreamReader(stream);
        var content = reader.ReadToEnd();

        if (!s_parser.TryParse(content, out var template, out var error))
        {
            throw new InvalidOperationException($"Failed to parse liquid template '{resourceName}': {error}");
        }

        return template ?? throw new InvalidOperationException($"Template parser returned no template for '{resourceName}'.");
    }
}
