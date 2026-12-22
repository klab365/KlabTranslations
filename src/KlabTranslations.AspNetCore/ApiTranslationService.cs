using System.Globalization;
using KlabTranslations.Core;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Localization;

namespace KlabTranslations.AspNetCore;

/// <summary>Resolves generated translations using the current request's UI culture.</summary>
public sealed class ApiTranslationService(IHttpContextAccessor httpContextAccessor)
{
    private CultureInfo RequestCulture => httpContextAccessor.HttpContext?.Features.Get<IRequestCultureFeature>()?.RequestCulture.UICulture
        ?? CultureInfo.CurrentUICulture;

    /// <summary>
    /// Resolves named parameters. The factory must return a new translation unit;
    /// this service owns and disposes it after each call.
    /// </summary>
    public string Translate(Func<TranslationUnit> createUnit, IReadOnlyDictionary<string, object?>? parameters = null)
    {
        ArgumentNullException.ThrowIfNull(createUnit);
        using TranslationUnit unit = createUnit();
        if (parameters != null)
        {
            foreach (KeyValuePair<string, object?> parameter in parameters)
                unit.Parameters[parameter.Key] = parameter.Value;
        }

        return unit.GetValue(RequestCulture);
    }

    /// <summary>
    /// Resolves indexed parameters. The factory must return a new translation unit;
    /// this service owns and disposes it after each call.
    /// </summary>
    public string TranslateIndexed(Func<TranslationUnit> createUnit, params object?[] parameters)
    {
        ArgumentNullException.ThrowIfNull(createUnit);
        ArgumentNullException.ThrowIfNull(parameters);
        using TranslationUnit unit = createUnit();
        for (int i = 0; i < parameters.Length; i++)
            unit.Parameters[i] = parameters[i];

        return unit.GetValue(RequestCulture);
    }
}
