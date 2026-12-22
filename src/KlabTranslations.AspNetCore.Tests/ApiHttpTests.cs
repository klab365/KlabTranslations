using System.Text.Json;
using AwesomeAssertions;
using KlabTranslations.AspNetCore.Tests.Translations;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace KlabTranslations.AspNetCore.Tests;

public sealed class ApiHttpTests
{
    [Fact]
    public async Task RequestLocalization_ResolvesTextsForRealConcurrentHttpRequests()
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(ApiHttpTests).Assembly.FullName,
            EnvironmentName = "Development"
        });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddKlabApiTranslations();
        await using WebApplication app = builder.Build();
        app.UseRequestLocalization(options => options
            .SetDefaultCulture("en-US")
            .AddSupportedCultures("en-US", "de-DE")
            .AddSupportedUICultures("en-US", "de-DE"));
        app.MapGet("/messages/{name}", async (string name, ApiTranslationService translations) =>
        {
            await Task.Yield();
            return Results.Ok(new {
                message = translations.Translate(() => Strings.greeting,
                    new Dictionary<string, object?> { ["name"] = name }),
                indexed = translations.TranslateIndexed(() => Strings.indexed, name),
                count = translations.Translate(() => Strings.count,
                    new Dictionary<string, object?> { ["count"] = 2 })
            });
        });

        await app.StartAsync(TestContext.Current.CancellationToken);
        try
        {
            using HttpClient client = new() { BaseAddress = new Uri(app.Urls.Single()) };

            async Task<(string Message, string Indexed, string Count)> Request(string path, string? language)
            {
                using HttpRequestMessage request = new(HttpMethod.Get, path);
                if (language != null)
                    request.Headers.Add("Accept-Language", language);
                using HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken);
                response.EnsureSuccessStatusCode();
                using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
                return (body.RootElement.GetProperty("message").GetString()!,
                    body.RootElement.GetProperty("indexed").GetString()!,
                    body.RootElement.GetProperty("count").GetString()!);
            }

            (await Request("/messages/Ada", "de-DE")).Should().Be(("Hallo Ada", "Hallo Ada", "2 Nachrichten"));
            (await Request("/messages/Ada", "en-US")).Should().Be(("Hello Ada", "Hello Ada", "2 messages"));
            (await Request("/messages/Ada", null)).Message.Should().Be("Hello Ada");
            (await Request("/messages/Ada", "fr-FR")).Message.Should().Be("Hello Ada");
            (await Request("/messages/Ada", "de-DE;q=0.3, en-US;q=0.9")).Message.Should().Be("Hello Ada");
            (await Request("/messages/Ada", "fr-FR, de-DE;q=0.8")).Message.Should().Be("Hallo Ada");
            (await Request("/messages/Ada?culture=en-US&ui-culture=de-DE", "en-US"))
                .Message.Should().Be("Hallo Ada");

            Task<(string Message, string Indexed, string Count)>[] requests = Enumerable.Range(0, 40)
                .Select(i => Request($"/messages/{i}", i % 2 == 0 ? "de-DE" : "en-US"))
                .ToArray();
            (string Message, string Indexed, string Count)[] results = await Task.WhenAll(requests);
            for (int i = 0; i < results.Length; i++)
            {
                string expected = i % 2 == 0 ? $"Hallo {i}" : $"Hello {i}";
                results[i].Message.Should().Be(expected);
                results[i].Indexed.Should().Be(expected);
                results[i].Count.Should().Be(i % 2 == 0 ? "2 Nachrichten" : "2 messages");
            }
        }
        finally
        {
            await app.StopAsync(TestContext.Current.CancellationToken);
        }
    }
}
