using Domain.Services;

using Microsoft.AspNetCore.Mvc.Filters;
namespace API.Authentication;

[AttributeUsage(AttributeTargets.Class)]
public sealed class CatalogKeyAttribute : Attribute, IAsyncAuthorizationFilter
{
    public Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var values = context.HttpContext.Request.Headers["X-Catalog-Key"];
        context.HttpContext.RequestServices.GetRequiredService<ICatalogPublicationService>().Authenticate(values.Count == 1 ? values[0] : null);
        return Task.CompletedTask;
    }
}
