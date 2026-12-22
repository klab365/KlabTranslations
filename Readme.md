# KlabTranslations

[![CI](https://github.com/klab365/KlabTranslations/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/klab365/KlabTranslations/actions/workflows/ci.yml)
[![Quality Gate Status](https://sonarcloud.io/api/project_badges/measure?project=klab365_KlabTranslations&metric=alert_status)](https://sonarcloud.io/summary/new_code?id=klab365_KlabTranslations)

KlabTranslations generates strongly typed C# translation units from a CSV file at build time. The generated API can be used from ordinary .NET code or through the optional Avalonia, Blazor, and ASP.NET Core API adapters.

## Getting started

### Requirements

- A .NET project and an SDK compatible with its target framework. This repository uses the SDK declared in `mise.toml`; the ASP.NET Core adapter targets .NET 10.
- For a plain .NET project, the `KlabTranslations.Generator` and `KlabTranslations.Core` NuGet packages. Framework adapters include the generator and Core dependency.
- A file named exactly `Translations.csv` included as an MSBuild `AdditionalFiles` item.

### 1. Add the package

For a plain .NET project, reference both packages, replacing `<version>` with the desired published version:

```xml
<ItemGroup>
  <PackageReference Include="KlabTranslations.Generator" Version="<version>" />
  <PackageReference Include="KlabTranslations.Core" Version="<version>" />
  <AdditionalFiles Include="Translations.csv" />
</ItemGroup>
```

The source generator runs during compilation; no runtime CSV loading is required. For Avalonia, Blazor, or ASP.NET Core, use the matching adapter package instead of adding these packages separately: the adapter includes the generator and depends on Core.

### 2. Create `Translations.csv`

```csv
Key,de-DE,en-US
hello_world,Hallo Welt,Hello world
welcome_user,"Willkommen, {0}!","Welcome, {0}!"
```

The first column must be `Key`; every other header is a culture name such as `de-DE` or `en-US`. Each data row must have a unique, non-empty key and one field per language column. Wrap fields containing commas in double quotes and keep each record on one line. Keys become C# property names, so use valid C# identifiers.

Plural forms can be expressed by adding a category to a culture column, for example `en-US.one` and `en-US.other`. Supported categories are `zero`, `one`, `two`, `few`, `many`, and `other`.

### 3. Use the generated API

The generator creates `Strings` in `<AssemblyName>.Translations` (normally your project's root namespace plus `.Translations`). For example, if the assembly name is `MyApp`:

```csharp
using System.Globalization;
using KlabTranslations.Core;
using MyApp.Translations;

using TranslationUnit hello = Strings.hello_world;
string text = hello.CurrentValue;
string german = hello.GetValue(CultureInfo.GetCultureInfo("de-DE"));

using TranslationUnit welcome = Strings.welcome_user;
welcome.Parameters[0] = "Ada";
string greeting = welcome.GetValue(CultureInfo.GetCultureInfo("en-US"));
```

Use your actual assembly name in the `using` directive. Each generated property creates a new disposable `TranslationUnit`; retain and dispose it after use. Generated source is produced during build and may not appear in the source tree until the project has compiled.

For an end-to-end runnable example, see [the console sample](samples/KlabTranslations.ConsoleExample/). Avalonia and Blazor examples are in `samples/` as well.

## Culture and fallback

Lookups try the requested culture, its parent where available, a culture with the same two-letter language, an invariant translation, and finally the key itself. An existing empty value can resolve to an empty string. For parameterized strings, set values matching the `{0}`, `{1}`, … or `{name}` placeholders.

## Framework adapters

- **Avalonia:** reference `KlabTranslations.Generator.Avalonia`; it includes the source generator. See [the Avalonia sample](samples/KlabTranslations.AvaloniaExample/).
- **Blazor:** reference `KlabTranslations.Generator.Blazor`; it includes the source generator. Register the service with `builder.Services.AddKlabTranslations()` and use `<Translate Unit="Strings.hello_world" />`. Culture state is scoped to the Blazor circuit. See [the Blazor sample](samples/KlabTranslations.BlazorExample/).
- **ASP.NET Core API:** reference `KlabTranslations.AspNetCore`; it includes the source generator. Register with `builder.Services.AddKlabApiTranslations()` and configure ASP.NET Core request localization. See below and [the API sample](samples/KlabTranslations.ApiExample/).

### ASP.NET Core integration

In a .NET 10 ASP.NET Core project, add the adapter and the CSV file to your project file. The adapter includes the source generator; do not add a separate generator reference:

```xml
<ItemGroup>
  <PackageReference Include="KlabTranslations.AspNetCore" Version="<version>" />
  <AdditionalFiles Include="Translations.csv" />
</ItemGroup>
```

Use the `welcome_user` row from the CSV above, then register the service and configure request localization:

```csharp
using KlabTranslations.AspNetCore;
using MyApp.Translations;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddKlabApiTranslations();
var app = builder.Build();
app.UseRequestLocalization(options => options
    .SetDefaultCulture("en-US")
    .AddSupportedCultures("en-US", "de-DE")
    .AddSupportedUICultures("en-US", "de-DE"));

app.MapGet("/welcome/{name}", (string name, ApiTranslationService translations) =>
    Results.Ok(new {
        code = "WELCOME_USER",
        message = translations.TranslateIndexed(() => Strings.welcome_user, name)
    }));
await app.RunAsync();
```

ASP.NET Core's built-in request localization middleware selects a supported UI culture, including from `Accept-Language`, and uses `en-US` when no provider selects a supported culture. Its default providers also consider query parameters and cookies. Place the middleware before endpoints that translate messages. If the application already configures request localization, reuse that configuration; without a request culture feature the service uses `CultureInfo.CurrentUICulture`.

`TranslateIndexed` accepts positional parameters; `Translate` accepts named parameters as an `IReadOnlyDictionary<string, object?>` (use a named placeholder such as `{name}` in the CSV). Both resolve only the specific unit requested; no arbitrary response text is translated automatically. Their factory must return a **new** translation unit each time: generated `Strings` properties do this, and the service disposes the returned unit.

Try [the API sample](samples/KlabTranslations.ApiExample/):

```bash
dotnet run --project samples/KlabTranslations.ApiExample --urls http://localhost:5000
```

In another terminal:

```bash
curl -i -H 'Accept-Language: de-DE' http://localhost:5000/users/Ada
```

The sample returns HTTP 404 with `"message":"Benutzer Ada wurde nicht gefunden."`. Your application controls its own status codes and response format; the adapter works equally for success, error, and other text.

## CLI: validate translation files

`KlabTranslations.Cli` is an optional .NET tool. It validates CSV structure and reports filled and missing fields per language column; it does not generate translations. It targets .NET 10.

Install it globally:

```bash
dotnet tool install --global KlabTranslations.Cli
klab-translations path/to/Translations.csv
```

Alternatively, install it as a repository-local tool (omit `dotnet new tool-manifest` if your repository already has a manifest):

```bash
dotnet new tool-manifest
dotnet tool install KlabTranslations.Cli --local
dotnet tool run klab-translations -- path/to/Translations.csv
```

Commit `.config/dotnet-tools.json` to share a local tool with your team. In CI, run `dotnet tool restore` before `dotnet tool run klab-translations -- path/to/Translations.csv`. The CLI also supports `--help`; see [the CLI README](src/KlabTranslations.Cli/README.md) for the mise installation option.

The exit codes are **0** for structurally valid CSV (including when fields are missing), **1** for invalid CSV or a read error, and **2** for invalid usage or a missing file. Missing fields are printed in the coverage report but do not fail the command. The source generator performs additional checks during build, so run both the CLI and your build in CI.

## FAQ / common stumbling blocks

### No `Strings` class or generated translations

Check that the file is named exactly `Translations.csv`, is included as an `<AdditionalFiles>` item in the project that compiles it, and has content. Then rebuild. The generator searches for that filename; a differently named CSV is not picked up.

### `Strings` is in a different namespace than expected

The generated namespace is based on the assembly name, followed by `.Translations`. Check `<AssemblyName>` in your `.csproj` and adjust the `using` statement accordingly.

### Build fails with a CSV diagnostic

The header must start with `Key`, have at least one non-empty language column, and contain no duplicate column names. Every row must have the same number of fields, unique non-empty keys, and valid plural category suffixes. Inspect the diagnostic for the file and line.

### A value containing a comma breaks the CSV

Wrap the field in double quotes, e.g. `hello,"Hallo, Welt"`. Avoid literal double quotes in translation values: the current source generator does not preserve escaped quotes reliably.

### Translation shows the key, another language, or an empty string

Verify the requested culture, supported UI cultures, and CSV headers. If no translation exists for a culture, lookup can fall back to a parent, another matching language, an invariant translation, or the key. An existing empty value can resolve to an empty string; use the CLI coverage report to find empty fields.

### Parameter placeholders are not replaced

Set the unit's `Parameters` before reading its value, or use `TranslateIndexed` / `Translate` with the ASP.NET Core adapter. Check that indexed placeholders start at 0 and that named parameters match the CSV.

### Avalonia/Blazor markup cannot resolve the translation

Ensure the matching adapter package is referenced and follow the sample's XML/Razor namespaces and service registration. The Avalonia and Blazor adapter packages include the source generator, so a separate generator package reference is not required. Rebuild after changing package references.

## Packages

| Package | Purpose |
|---|---|
| `KlabTranslations.Generator` | CSV source generator |
| `KlabTranslations.Core` | Runtime translation types for plain .NET projects |
| `KlabTranslations.Generator.Avalonia` | Avalonia XAML markup integration |
| `KlabTranslations.Generator.Blazor` | Blazor translation component and scoped culture context |
| `KlabTranslations.AspNetCore` | ASP.NET Core request-localized messages |
| `KlabTranslations.Cli` | .NET tool for CSV validation and coverage reporting |

## Repository development

The repository uses `mise.toml` for tool versions and tasks. Install the configured tools and restore dependencies, then run:

```bash
mise install
mise run build
mise run test
mise run test-consumers
mise run check-format
```

`test-consumers` packs the Avalonia, Blazor, and ASP.NET Core adapters and checks them in clean consumer projects. Runnable samples are under `samples/`; source projects and tests are under `src/`. For issues or feature requests, open a GitHub issue.
