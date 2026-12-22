using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace KlabTranslations.AspNetCore;

/// <summary>Dependency-injection setup for API translations.</summary>
public static class TranslationServiceCollectionExtensions
{
    /// <summary>Registers the request-scoped API translation service.</summary>
    public static IServiceCollection AddKlabApiTranslations(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddHttpContextAccessor();
        services.TryAddScoped<ApiTranslationService>();
        return services;
    }
}
