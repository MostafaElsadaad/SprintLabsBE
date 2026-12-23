using Microsoft.AspNetCore.Builder;
namespace API.Logging;
public static class CatalogRequestLogging
{
    public static void UseCatalogSafeRequestLogging(this IApplicationBuilder app, Action<IApplicationBuilder> configureLogging)
        => app.UseWhen(context =>
            !context.Request.Path.StartsWithSegments("/internal/catalog", StringComparison.OrdinalIgnoreCase) &&
            !context.Request.Headers.ContainsKey("X-Catalog-Key"), configureLogging);
}
