using API.Logging;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
namespace Compass.Tests.Features.Catalog;
public class CatalogLoggingTests
{
    [Fact]
    public async Task Private_paths_and_any_service_key_header_never_enter_request_response_logger()
    {
        var logged = new List<string>();
        using var server = new TestServer(new WebHostBuilder().Configure(app =>
        {
            app.UseCatalogSafeRequestLogging(branch => branch.Use(async (context, next) =>
            {
                logged.Add(context.Request.Path); await next();
            }));
            app.Run(context => context.Response.WriteAsync("safe"));
        }));
        using var client = server.CreateClient();
        await client.GetAsync("/internal/catalog/releases");
        await client.GetAsync("/INTERNAL/CATALOG/inventory");
        using var request = new HttpRequestMessage(HttpMethod.Post, "/unrelated");
        request.Headers.Add("X-Catalog-Key", "secret-sentinel-do-not-log");
        request.Content = new StringContent("private-source-sentinel");
        await client.SendAsync(request);
        Assert.Empty(logged);
        await client.GetAsync("/ordinary");
        Assert.Equal(new[] { "/ordinary" }, logged);
    }
}
