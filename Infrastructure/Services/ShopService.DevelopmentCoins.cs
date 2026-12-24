using System.Net;
using Microsoft.EntityFrameworkCore;
using Shared.DevelopmentAuthentication;
using Shared.Responses.Shop;

namespace Infrastructure.Services;

public partial class ShopService
{
    // The legacy production host also runs under ASPNETCORE_ENVIRONMENT=Development.
    // Restrict the actual persistence target independently of the deployment flags.
    internal static bool SupportsCoinGrants(string? provider, string database) => provider switch
    {
        "Microsoft.EntityFrameworkCore.Sqlite" => true,
        "Pomelo.EntityFrameworkCore.MySql" => database is "Noxed_Game_Staging" or "Noxed_Game_Local",
        _ => false
    };

    public Task<DevelopmentCoinReceipt> GrantDevelopmentCoinsAsync(long userId, Guid requestId, CancellationToken ct)
    {
        const int amount = 7000;
        const string action = "DevCoins";
        if (!SupportsCoinGrants(context.Database.ProviderName, context.Database.GetDbConnection().Database))
            throw Missing();
        if (requestId == Guid.Empty) throw Invalid();

        return AtomicAsync(userId, async player =>
        {
            var user = await context.Users.AsNoTracking().SingleAsync(x => x.Id == userId, ct);
            if (!DevelopmentPlayerCatalog.TryGet(user.UserName, out var account)
                || user.IsPlatformAdmin || user.IsTeacherAccount
                || player.UserId != userId || !string.IsNullOrWhiteSpace(user.FirebaseUid)
                || !string.IsNullOrWhiteSpace(user.GoogleId) || !string.IsNullOrWhiteSpace(player.GoogleId)
                || !string.Equals(user.Email, account.Email, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(player.Email, account.Email, StringComparison.OrdinalIgnoreCase)
                || user.Name != account.DisplayName || player.Name != account.DisplayName)
                throw Error(HttpStatusCode.Forbidden, "Development player required.");

            var previous = await ReplayAsync<DevelopmentCoinReceipt>(player, requestId, action, player.Id, ct);
            if (previous != null) return previous;
            player.Gold = checked(player.Gold + amount);
            var receipt = new DevelopmentCoinReceipt(requestId, amount, player.Gold);
            SaveOperation(player, requestId, action, player.Id, receipt);
            return receipt;
        }, ct);
    }
}
