using System.Collections.Concurrent;
using System.Text.Encodings.Web;
using CoinBucket.Modules.Notifications.Application.Abstractions;
using CoinBucket.Modules.Notifications.Application.Templates;
using Fluid;
using Microsoft.Extensions.Options;

namespace CoinBucket.Modules.Notifications.Infrastructure.Rendering;

internal sealed class FluidEmailTemplateRenderer : IEmailTemplateRenderer
{
    private static readonly FluidParser Parser = new();
    private static readonly TemplateOptions Options = CreateOptions();

    private static readonly ConcurrentDictionary<string, IFluidTemplate> Cache = new(StringComparer.Ordinal);

    private readonly IOptions<NotificationsOptions> _options;

    public FluidEmailTemplateRenderer(IOptions<NotificationsOptions> options)
    {
        _options = options;
    }

    public Task<RenderedEmail> RenderAsync(
        string templateKey,
        int templateVersion,
        string locale,
        object model,
        CancellationToken cancellationToken = default
    )
    {
        var definition = TemplateCatalog.Get(templateKey, templateVersion);
        if (!definition.ModelType.IsInstanceOfType(model))
        {
            throw new InvalidOperationException(
                $"Template '{templateKey}' v{templateVersion} expects model '{definition.ModelType.Name}'."
            );
        }

        var resolvedLocale = ResolveLocale(templateKey, templateVersion, locale);
        var antiPhishingCode = GetProperty(model, "AntiPhishingCode")?.ToString() ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(antiPhishingCode))
        {
            EnsureAntiPhishingPlaceholder(templateKey, templateVersion, resolvedLocale);
        }

        var subject = Render(
            templateKey,
            templateVersion,
            resolvedLocale,
            "subject.liquid",
            model,
            antiPhishingCode,
            NullEncoder.Default
        );
        var textBody = Render(
            templateKey,
            templateVersion,
            resolvedLocale,
            "body.txt.liquid",
            model,
            antiPhishingCode,
            NullEncoder.Default
        );
        var htmlBody = RenderHtml(templateKey, templateVersion, resolvedLocale, model, antiPhishingCode);

        return Task.FromResult(new RenderedEmail(subject.Trim(), htmlBody, textBody.TrimEnd()));
    }

    private static void EnsureAntiPhishingPlaceholder(string templateKey, int templateVersion, string locale)
    {
        var layout = ReadTemplate(ResourceName("_layout", 1, locale, "layout.html.liquid"));
        var txt = ReadTemplate(ResourceName(templateKey, templateVersion, locale, "body.txt.liquid"));
        var html = ReadTemplate(ResourceName(templateKey, templateVersion, locale, "body.html.liquid"));
        var hasPlaceholder = layout.Contains("anti_phishing_code", StringComparison.Ordinal)
            || (txt.Contains("anti_phishing_code", StringComparison.Ordinal)
                && html.Contains("anti_phishing_code", StringComparison.Ordinal));
        if (!hasPlaceholder)
        {
            throw new InvalidOperationException(
                $"Template '{templateKey}' v{templateVersion} locale '{locale}' is missing anti-phishing placeholder."
            );
        }
    }

    private string RenderHtml(
        string templateKey,
        int templateVersion,
        string locale,
        object model,
        string antiPhishingCode
    )
    {
        var content = Render(
            templateKey,
            templateVersion,
            locale,
            "body.html.liquid",
            model,
            antiPhishingCode,
            HtmlEncoder.Default
        );
        var layout = GetOrParse(ResourceName("_layout", 1, locale, "layout.html.liquid"));
        var context = CreateContext(model, antiPhishingCode);
        context.SetValue("body_html", content);
        return layout.Render(context, HtmlEncoder.Default);
    }

    private string Render(
        string templateKey,
        int templateVersion,
        string locale,
        string fileName,
        object model,
        string antiPhishingCode,
        TextEncoder encoder
    )
    {
        var template = GetOrParse(ResourceName(templateKey, templateVersion, locale, fileName));
        var context = CreateContext(model, antiPhishingCode);
        return template.Render(context, encoder);
    }

    private static TemplateContext CreateContext(object model, string antiPhishingCode)
    {
        var context = new TemplateContext(model, Options);
        context.SetValue("anti_phishing_code", antiPhishingCode);
        return context;
    }

    private string ResolveLocale(string templateKey, int templateVersion, string locale)
    {
        if (ResourceExists(ResourceName(templateKey, templateVersion, locale, "subject.liquid")))
        {
            return locale;
        }

        var defaultLocale = _options.Value.DefaultLocale;
        if (ResourceExists(ResourceName(templateKey, templateVersion, defaultLocale, "subject.liquid")))
        {
            return defaultLocale;
        }

        if (ResourceExists(ResourceName(templateKey, templateVersion, "en", "subject.liquid")))
        {
            return "en";
        }

        throw new InvalidOperationException(
            $"No template locale found for '{templateKey}' v{templateVersion} (requested '{locale}')."
        );
    }

    private static string ReadTemplate(string resourceName)
    {
        using var stream =
            typeof(FluidEmailTemplateRenderer).Assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Embedded template not found: '{resourceName}'.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static IFluidTemplate GetOrParse(string resourceName) =>
        Cache.GetOrAdd(
            resourceName,
            static name =>
            {
                var source = ReadTemplate(name);
                if (!Parser.TryParse(source, out var template, out var error))
                {
                    throw new InvalidOperationException($"Template parse error '{name}': {error}");
                }

                return template;
            }
        );

    private static bool ResourceExists(string resourceName) =>
        typeof(FluidEmailTemplateRenderer).Assembly.GetManifestResourceInfo(resourceName) is not null;

    private static string ResourceName(string templateKey, int templateVersion, string locale, string fileName) =>
        // MSBuild sanitizes folder names in manifest resources: '-' becomes '_'.
        $"CoinBucket.Modules.Notifications.Infrastructure.Templates.{templateKey.Replace('-', '_')}.v{templateVersion}.{locale}.{fileName}";

    private static object? GetProperty(object model, string name) => model.GetType().GetProperty(name)?.GetValue(model);

    private static TemplateOptions CreateOptions()
    {
        var options = new TemplateOptions();
        options.MemberAccessStrategy.Register<Application.Templates.Models.WelcomeEmailModel>();
        options.MemberAccessStrategy.Register<Application.Templates.Models.NewDeviceLoginEmailModel>();
        return options;
    }
}
