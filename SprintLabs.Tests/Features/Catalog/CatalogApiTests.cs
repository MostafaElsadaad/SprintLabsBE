using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using API.Controllers;
using API.Exceptions;

using Compass.Tests.Features.QuestionData;

using Domain.Services;

using Infrastructure.Services;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Shared.Catalog;

using static Compass.Tests.Features.Catalog.CatalogPublicationTests;
namespace Compass.Tests.Features.Catalog;

public class CatalogApiTests
{
    [Fact]
    public async Task Every_internal_route_requires_service_key_and_returns_exact_camel_case_receipts()
    {
        await using var f = await QuestionDataServiceTests.Fixture.CreateAsync(); var catalog = new CatalogPublicationService(f.Context, Microsoft.Extensions.Options.Options.Create(Options()), new HttpClient(new DataHandler()));
        using var server = new TestServer(new WebHostBuilder().ConfigureServices(services => { services.AddLogging(x => x.ClearProviders()); services.AddControllers().AddApplicationPart(typeof(CatalogController).Assembly); services.AddApiVersioning(); services.AddAuthorization(); services.AddSingleton<ICatalogPublicationService>(catalog); }).Configure(app => { app.UseMiddleware<GlobalExceptionHandler>(); app.UseRouting(); app.UseAuthorization(); app.UseEndpoints(endpoints => endpoints.MapControllers()); })); using var client = server.CreateClient();
        var id = Guid.NewGuid(); foreach (var (method, path) in new[] { ("GET", $"releases/{id}"), ("GET", $"contexts/{ContextId}"), ("POST", "releases"), ("PUT", $"releases/{id}/chunks/0"), ("POST", $"releases/{id}/finalize"), ("POST", $"releases/{id}/activate"), ("POST", "inventory") })
        { using var request = new HttpRequestMessage(new HttpMethod(method), "/internal/catalog/" + path) { Content = JsonContent.Create(new { }) }; Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(request)).StatusCode); }
        client.DefaultRequestHeaders.Add("Authorization", "Bearer human-token"); Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync($"/internal/catalog/releases/{id}")).StatusCode); client.DefaultRequestHeaders.Add("X-Catalog-Key", "wrong"); Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync($"/internal/catalog/releases/{id}")).StatusCode);
        client.DefaultRequestHeaders.Remove("X-Catalog-Key"); client.DefaultRequestHeaders.Add("X-Catalog-Key", new string('k', 32)); Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/internal/catalog/releases/{id}")).StatusCode);
        var create = await client.PostAsJsonAsync("/internal/catalog/releases", Release(Source())); Assert.Equal(HttpStatusCode.OK, create.StatusCode); using var json = JsonDocument.Parse(await create.Content.ReadAsStringAsync()); Assert.Equal("staging", json.RootElement.GetProperty("status").GetString()); Assert.False(json.RootElement.TryGetProperty("data", out _)); Assert.Equal(0, json.RootElement.GetProperty("generation").GetInt64());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/internal/catalog/contexts/{ContextId}")).StatusCode);
    }
}
