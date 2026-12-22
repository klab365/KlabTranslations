using KlabTranslations.ApiExample.Translations;
using KlabTranslations.AspNetCore;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
builder.Services.AddKlabApiTranslations();

WebApplication app = builder.Build();
app.UseRequestLocalization(options => options
    .SetDefaultCulture("en-US")
    .AddSupportedCultures("en-US", "de-DE")
    .AddSupportedUICultures("en-US", "de-DE"));

app.MapGet("/users/{name}", (string name, ApiTranslationService translations) =>
    Results.NotFound(new {
        code = "USER_NOT_FOUND",
        message = translations.Translate(() => Strings.user_not_found,
            new Dictionary<string, object?> { ["name"] = name })
    }));

await app.RunAsync();
