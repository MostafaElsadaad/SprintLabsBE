using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using API.Controllers;
using API.Exceptions;
using Application;
using Asp.Versioning;
using Domain.Repositories;
using Domain.Services;
using Infrastructure.DataAccess;
using Infrastructure.Migrations;
using Infrastructure.Repositories;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Shared.Responses;

namespace Compass.Tests.Features.CrystalMessages;

public sealed class CrystalMessagesApiTests
{
    private const string PublicRoute = "/api/v1/crystal-messages";
    private const string AdminRoute = "/api/v1/admin/crystal-messages";

    [Fact]
    public async Task Admin_can_add_update_and_remove_the_final_variant()
    {
        using var fixture = new Fixture();
        using var admin = fixture.CreateClient(1);
        using var player = fixture.CreateClient();

        Assert.Equal(0, (await Data(await player.GetAsync(PublicRoute))).GetArrayLength());

        var added = await Data(await admin.PostAsJsonAsync(AdminRoute,
            new { eventKey = "SkipUsed", englishText = "{actor} froze {target}.", arabicText = "{actor} وقف {target} عن الحركة" }));
        var id = added.GetProperty("id").GetInt64();
        Assert.True(id > 0);
        Assert.Equal("SkipUsed", added.GetProperty("eventKey").GetString());
        Assert.Equal("{actor} وقف {target} عن الحركة", added.GetProperty("arabicText").GetString());
        Assert.Equal(id, (await Data(await player.GetAsync(PublicRoute)))[0].GetProperty("id").GetInt64());

        var updated = await Data(await admin.PutAsJsonAsync($"{AdminRoute}/{id}",
            new { eventKey = "Activation", englishText = " New line ", arabicText = "رسالة جديدة" }));
        Assert.Equal(id, updated.GetProperty("id").GetInt64());
        Assert.Equal("New line", updated.GetProperty("englishText").GetString());
        Assert.Equal("Activation", (await Data(await player.GetAsync(PublicRoute)))[0].GetProperty("eventKey").GetString());

        await Data(await admin.DeleteAsync($"{AdminRoute}/{id}"));
        Assert.Equal(0, (await Data(await player.GetAsync(PublicRoute))).GetArrayLength());
        Assert.Equal(HttpStatusCode.NotFound, (await admin.DeleteAsync($"{AdminRoute}/{id}")).StatusCode);
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData(2, HttpStatusCode.Forbidden)]
    [InlineData(3, HttpStatusCode.Forbidden)]
    [InlineData(4, HttpStatusCode.Forbidden)]
    [InlineData(5, HttpStatusCode.Forbidden)]
    public async Task Administration_requires_an_active_unlocked_platform_admin(int? userId, HttpStatusCode expected)
    {
        using var fixture = new Fixture();
        using var client = fixture.CreateClient(userId);

        var request = new { eventKey = "Activation", englishText = "Tap me", arabicText = "اضغط" };
        Assert.Equal(expected, (await client.PostAsJsonAsync(AdminRoute, request)).StatusCode);
        Assert.Equal(expected, (await client.PutAsJsonAsync($"{AdminRoute}/123", request)).StatusCode);
        Assert.Equal(expected, (await client.DeleteAsync($"{AdminRoute}/123")).StatusCode);
    }

    [Fact]
    public async Task Migration_seeds_the_full_catalogue_with_templates_admins_can_edit()
    {
        var migration = new AddCrystalMessages();
        var table = Assert.Single(migration.UpOperations.OfType<CreateTableOperation>());
        var seed = Assert.Single(migration.UpOperations.OfType<InsertDataOperation>());
        Assert.Equal("CrystalMessages", table.Name);
        Assert.Equal(table.Name, seed.Table);
        Assert.Equal(67, seed.Values.GetLength(0));

        using var fixture = new Fixture();
        using var admin = fixture.CreateClient(1);
        var keys = new HashSet<string>(StringComparer.Ordinal);
        for (int row = 0; row < seed.Values.GetLength(0); row++)
        {
            var key = Assert.IsType<string>(seed.Values[row, 1]);
            keys.Add(key);
            await Data(await admin.PostAsJsonAsync(AdminRoute, new
            {
                eventKey = key,
                englishText = Assert.IsType<string>(seed.Values[row, 2]),
                arabicText = Assert.IsType<string>(seed.Values[row, 3])
            }));
        }
        Assert.Equal(55, keys.Count);
        Assert.Equal(67, (await Data(await admin.GetAsync(PublicRoute))).GetArrayLength());
    }

    [Theory]
    [InlineData("Unknown", "Tap me", "اضغط")]
    [InlineData("Activation", " ", "اضغط")]
    [InlineData("Activation", "Tap me", "")]
    [InlineData("Activation", "<b>Tap me</b>", "اضغط")]
    [InlineData("Activation", "{rank}", "اضغط")]
    [InlineData("SkipUsed", "{actor}}", "اضغط")]
    public async Task Invalid_templates_are_rejected_before_writing(string eventKey, string englishText, string arabicText)
    {
        using var fixture = new Fixture();
        using var client = fixture.CreateClient(1);

        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync(AdminRoute, new { eventKey, englishText, arabicText })).StatusCode);
        Assert.Equal(0, (await Data(await client.GetAsync(PublicRoute))).GetArrayLength());
    }

    private static async Task<JsonElement> Data(HttpResponseMessage response)
    {
        using (response)
        {
            response.EnsureSuccessStatusCode();
            return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
        }
    }

    private sealed class Fixture : IDisposable
    {
        private readonly SqliteConnection connection = new("Data Source=:memory:");
        private readonly TestServer server;

        public Fixture()
        {
            connection.Open();
            var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options;
            using (var context = new CrystalSqliteContext(options))
                context.Database.EnsureCreated();

            var users = new Mock<IUserService>();
            users.Setup(service => service.GetCurrentUser(It.IsAny<long>())).ReturnsAsync((long id) =>
                id == 5 ? null : new UserIdentityResponse
                {
                    Id = id,
                    IsPlatformAdmin = id != 2,
                    IsSuspended = id == 3,
                    IsLockedOut = id == 4,
                    Status = "Active"
                });
            server = new TestServer(new WebHostBuilder().ConfigureServices(services =>
            {
                services.AddLogging(logging => logging.ClearProviders());
                services.AddControllers().AddApplicationPart(typeof(CrystalMessagesController).Assembly);
                services.AddApiVersioning(versioning => versioning.ApiVersionReader = new UrlSegmentApiVersionReader());
                services.AddApplicationServices(new ConfigurationBuilder().Build());
                services.AddScoped<ApplicationDbContext>(_ => new CrystalSqliteContext(options));
                services.AddScoped(typeof(IBaseRepository<>), typeof(BaseRepository<>));
                services.AddSingleton(users.Object);
                services.AddAuthentication("CrystalTest")
                    .AddScheme<AuthenticationSchemeOptions, CrystalTestAuthentication>("CrystalTest", _ => { });
                services.AddAuthorization();
            }).Configure(app =>
            {
                app.UseMiddleware<GlobalExceptionHandler>();
                app.UseRouting();
                app.UseAuthentication();
                app.UseAuthorization();
                app.UseEndpoints(endpoints => endpoints.MapControllers());
            }));
        }

        public HttpClient CreateClient(int? userId = null)
        {
            var client = server.CreateClient();
            if (userId.HasValue) client.DefaultRequestHeaders.Add("X-Test-User", userId.ToString());
            return client;
        }

        public void Dispose()
        {
            server.Dispose();
            connection.Dispose();
        }
    }

    private sealed class CrystalSqliteContext(DbContextOptions<ApplicationDbContext> options) : ApplicationDbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            foreach (var property in modelBuilder.Model.GetEntityTypes().SelectMany(entity => entity.GetProperties()))
                if (property.GetDefaultValueSql() == "CURRENT_TIMESTAMP(6)")
                    property.SetDefaultValueSql("CURRENT_TIMESTAMP");
        }
    }

    private sealed class CrystalTestAuthentication(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!long.TryParse(Request.Headers["X-Test-User"], out var id))
                return Task.FromResult(AuthenticateResult.NoResult());

            var identity = new ClaimsIdentity(new[] { new Claim("userId", id.ToString()) }, Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }
}
