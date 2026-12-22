using System.Globalization;
using AwesomeAssertions;
using KlabTranslations.AspNetCore.Tests.Translations;
using KlabTranslations.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace KlabTranslations.AspNetCore.Tests;

public sealed class ApiAdapterTests
{
    [Fact]
    public void Registration_IsScopedAndIdempotent()
    {
        ServiceCollection services = new();
        services.AddKlabApiTranslations().AddKlabApiTranslations();
        using ServiceProvider provider = services.BuildServiceProvider();
        using IServiceScope first = provider.CreateScope();
        using IServiceScope second = provider.CreateScope();

        first.ServiceProvider.GetRequiredService<ApiTranslationService>()
            .Should().BeSameAs(first.ServiceProvider.GetRequiredService<ApiTranslationService>());
        first.ServiceProvider.GetRequiredService<ApiTranslationService>()
            .Should().NotBeSameAs(second.ServiceProvider.GetRequiredService<ApiTranslationService>());
        services.Count(d => d.ServiceType == typeof(ApiTranslationService)).Should().Be(1);
    }

    [Fact]
    public async Task Middleware_SeparatesConcurrentRequestsAndUsesDefaultCulture()
    {
        ServiceCollection services = new();
        services.AddLogging();
        services.AddKlabApiTranslations();
        using ServiceProvider provider = services.BuildServiceProvider();

        ApplicationBuilder app = new(provider);
        app.UseRequestLocalization(options => options
            .SetDefaultCulture("en-US")
            .AddSupportedCultures("en-US", "de-DE")
            .AddSupportedUICultures("en-US", "de-DE"));
        app.Run(async context =>
        {
            await Task.Yield();
            ApiTranslationService translations = context.RequestServices.GetRequiredService<ApiTranslationService>();
            string name = (string)context.Items["name"]!;
            context.Items["result"] = translations.Translate(() => Strings.greeting,
                new Dictionary<string, object?> { ["name"] = name });
        });
        RequestDelegate pipeline = app.Build();

        async Task<string> Request(string language, string name)
        {
            using IServiceScope scope = provider.CreateScope();
            DefaultHttpContext context = new() { RequestServices = scope.ServiceProvider };
            context.Request.Headers.AcceptLanguage = language;
            context.Items["name"] = name;
            IHttpContextAccessor accessor = provider.GetRequiredService<IHttpContextAccessor>();
            accessor.HttpContext = context;
            try
            {
                await pipeline(context);
                return (string)context.Items["result"]!;
            }
            finally
            {
                accessor.HttpContext = null;
            }
        }

        Task<string>[] requests = Enumerable.Range(0, 40)
            .Select(i => i % 2 == 0 ? Request("de-DE", $"DE{i}") : Request("en-US", $"EN{i}"))
            .ToArray();
        string[] results = await Task.WhenAll(requests);
        for (int i = 0; i < results.Length; i++)
            results[i].Should().Be(i % 2 == 0 ? $"Hallo DE{i}" : $"Hello EN{i}");

        (await Request("", "Ada")).Should().Be("Hello Ada");
        (await Request("fr-FR", "Ada")).Should().Be("Hello Ada");
    }

    [Fact]
    public void Translate_DisposesTheCreatedUnit()
    {
        ApiTranslationService translations = new(new HttpContextAccessor());
        TranslationUnit unit = Strings.greeting;
        translations.Translate(() => unit);
        Assert.Throws<ObjectDisposedException>(() => unit.CurrentValue);
    }

    [Fact]
    public void Translate_WithoutLocalizationMiddleware_UsesCurrentUiCulture()
    {
        CultureInfo previous = CultureInfo.CurrentUICulture;
        HttpContextAccessor accessor = new() { HttpContext = new DefaultHttpContext() };
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-DE");
            ApiTranslationService translations = new(accessor);
            translations.TranslateIndexed(() => Strings.indexed, "Ada").Should().Be("Hallo Ada");
        }
        finally
        {
            accessor.HttpContext = null;
            CultureInfo.CurrentUICulture = previous;
        }
    }

    [Fact]
    public void Translate_ResolvesIndexedNamedAndPluralParameters()
    {
        CultureInfo previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
            ApiTranslationService translations = new(new HttpContextAccessor());
            translations.TranslateIndexed(() => Strings.indexed, "Ada").Should().Be("Hello Ada");
            translations.Translate(() => Strings.count, new Dictionary<string, object?> { ["count"] = 1 })
                .Should().Be("1 message");
            translations.Translate(() => Strings.count, new Dictionary<string, object?> { ["count"] = 2 })
                .Should().Be("2 messages");
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("fr-FR");
            translations.Translate(() => Strings.greeting).Should().Be("greeting");
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }
}
