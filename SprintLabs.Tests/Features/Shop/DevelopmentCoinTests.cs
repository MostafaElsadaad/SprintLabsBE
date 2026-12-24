using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Shared.DevelopmentAuthentication;
using Shared.Options;

namespace Compass.Tests.Features.Shop;

public partial class ShopApiTests
{
    private const string GrantRoute = "/api/v1/Shop/me/development-coins";

    [Theory]
    [InlineData("Production", true, true)]
    [InlineData("Development", false, true)]
    [InlineData("Development", true, false)]
    public async Task Grant_requires_opt_in_and_configured_key_outside_production(string environment, bool enabled, bool keyed)
    {
        var key = Guid.NewGuid().ToString();
        using var f = new Fixture(devKey: keyed ? key : null, grants: enabled, environment: environment);
        using var client = Client(f);
        client.DefaultRequestHeaders.Add(DevelopmentAuthenticationOptions.HeaderName, key);
        (await client.PostAsJsonAsync(GrantRoute, new { requestId = Guid.NewGuid() })).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("Pomelo.EntityFrameworkCore.MySql", "Noxed_Game_Staging", true)]
    [InlineData("Pomelo.EntityFrameworkCore.MySql", "Noxed_Game_Local", true)]
    [InlineData("Pomelo.EntityFrameworkCore.MySql", "Noxed_Game", false)]
    [InlineData("Pomelo.EntityFrameworkCore.MySql", "Noxed_Game_Staging_Copy", false)]
    [InlineData("Unknown", "Noxed_Game_Staging", false)]
    public void Grants_require_an_isolated_wallet_database(string provider, string database, bool allowed)
    {
        Infrastructure.Services.ShopService.SupportsCoinGrants(provider, database).Should().Be(allowed);
    }

    [Fact]
    public async Task Only_authenticated_dev_player_can_credit_own_wallet_once_per_request()
    {
        var key = Guid.NewGuid().ToString();
        using var f = new Fixture(devKey: key, grants: true);
        await f.SeedAsync();
        using var client = Client(f);
        using var anonymous = Client(f, null);
        var intent = new { requestId = Guid.NewGuid(), amount = 999999, userId = 11 };
        (await anonymous.PostAsJsonAsync(GrantRoute, intent)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await client.PostAsJsonAsync(GrantRoute, intent)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        client.DefaultRequestHeaders.Add(DevelopmentAuthenticationOptions.HeaderName, Guid.NewGuid().ToString());
        (await client.PostAsJsonAsync(GrantRoute, intent)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        client.DefaultRequestHeaders.Remove(DevelopmentAuthenticationOptions.HeaderName);
        client.DefaultRequestHeaders.Add(DevelopmentAuthenticationOptions.HeaderName, key);
        (await client.PostAsJsonAsync(GrantRoute, intent)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        using var db = f.Context();
        var user = await db.Users.SingleAsync(x => x.Id == 10);
        var player = await db.Players.SingleAsync(x => x.Id == 100);
        var account = DevelopmentPlayerCatalog.All.First();
        user.UserName = account.AccountKey;
        user.Name = player.Name = account.DisplayName;
        user.Email = player.Email = account.Email;
        await db.SaveChangesAsync();
        (await client.PostAsJsonAsync(GrantRoute, new { requestId = Guid.Empty })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        for (int i = 0; i < 2; i++)
        {
            var result = await Data(await client.PostAsJsonAsync(GrantRoute, intent));
            result.GetProperty("coinsAfter").GetInt32().Should().Be(8000);
            result.GetProperty("coinsGranted").GetInt32().Should().Be(7000);
        }
        (await client.PostAsJsonAsync(BoxBuy(1), intent)).StatusCode.Should().Be(HttpStatusCode.Conflict);
        using var check = f.Context();
        (await check.Players.SingleAsync(x => x.Id == 100)).Gold.Should().Be(8000);
        (await check.Players.SingleAsync(x => x.Id == 200)).Gold.Should().Be(0);
    }
}
