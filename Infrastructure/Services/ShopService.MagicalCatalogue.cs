using System.Text.Json;
using Domain.Models;
using Microsoft.EntityFrameworkCore;
using Shared.Responses.Shop;
namespace Infrastructure.Services;

public partial class ShopService
{
    private static readonly (string Category,string Key,string Name,int Price)[] MagicalItems =
    {
        ("Character","characters/tech-smith","Tech Smith",50), ("Character","characters/soul-mendrix","Soul Mendrix",50),
        ("Character","characters/bio-alchemist","Bio Alchemist",50),
        ("Skin","skins/scholar-eclipse-archivist","Eclipse Archivist",20),
        ("Skin","skins/scholar-frost-sage","Frost Sage",20),
        ("Skin","skins/scholar-ember-sage","Ember Sage",20),
        ("Skin","skins/scholar-emerald-sage","Emerald Sage",20),
        ("Accessory","accessories/scholar-azure-codex","Azure Codex",10),
        ("Accessory","accessories/scholar-crimson-codex","Crimson Codex",10),
        ("Accessory","accessories/scholar-verdant-codex","Verdant Codex",10),
        ("Effect","effects/scholar-arcane-gate","Arcane Gate",10),
        ("Effect","effects/scholar-page-storm","Page Storm",10),
        ("Effect","effects/scholar-time-fracture","Time Fracture",10),
        ("Skin","skins/tech-solar-foundry","Solar Foundry",20),
        ("Skin","skins/tech-glacier-relay","Glacier Relay",20),
        ("Skin","skins/tech-canopy-scout","Canopy Scout",20),
        ("Skin","skins/tech-copper-core","Copper Core",20),
        ("Effect","effects/tech-nitro-boost","Nitro Boost",10),
        ("Effect","effects/tech-boot-launch","Boot Launch",10),
        ("Skin","skins/soul-dawn-sanctuary","Dawn Sanctuary",20),
        ("Skin","skins/soul-tide-warden","Tide Warden",20),
        ("Skin","skins/soul-eclipse-heart","Eclipse Heart",20),
        ("Accessory","accessories/soul-dawn-sanctuary-staff","Dawn Sanctuary Staff",10),
        ("Accessory","accessories/soul-tide-warden-staff","Tide Warden Staff",10),
        ("Accessory","accessories/soul-eclipse-heart-staff","Eclipse Heart Staff",10),
        ("Effect","effects/soul-spirit-gate","Spirit Gate",10),
        ("Effect","effects/soul-butterfly-flight","Butterfly Flight",10),
        ("Effect","effects/soul-soul-stream","Soul Stream",10),
        ("Skin","skins/bio-frost-alchemist","Frost Alchemist",20),
        ("Skin","skins/bio-ember-alchemist","Ember Alchemist",20),
        ("Skin","skins/bio-twilight-alchemist","Twilight Alchemist",20),
        ("Accessory","accessories/bio-frost-pot","Frost Pot",10),
        ("Accessory","accessories/bio-ember-pot","Ember Pot",10),
        ("Accessory","accessories/bio-twilight-pot","Twilight Pot",10),
    };
    // Old receipts and owned items retain their IDs and equipment support, never draw eligibility.
    private static readonly HashSet<(string? Category, string Key)> LegacyCosmetics = new()
    {
        ("Skin","skins/emerald"),
        ("Skin","skins/rose"),
        ("Skin","skins/royal"),
        ("Pet","pets/frost"),
        ("Pet","pets/amber"),
        ("Pet","pets/moon"),
        ("Accessory","accessories/crystal-crown"),
        ("Accessory","accessories/amethyst-crown"),
        ("Accessory","accessories/royal-crown"),
        ("Effect","effects/frost"),
        ("Effect","effects/golden"),
        ("Effect","effects/void"),
        ("Effect","effects/emerald-wisps"),
        ("Effect","effects/portal-echo"),
        ("Effect","effects/frost-crown"),
        ("Effect","effects/ember-feathers"),
        ("Effect","effects/storm-lattice"),
        ("Effect","effects/solar-halo"),
        ("Effect","effects/moonfall"),
        ("Effect","effects/tidal-crest"),
        ("Effect","effects/spectrum-ribbon"),
        ("Effect","effects/gravity-well"),
        ("Effect","effects/clockwork-sigil"),
        ("Effect","effects/petal-bloom"),
        ("Effect","effects/aurora-veil"),
        ("Effect","effects/obsidian-wings"),
        ("Effect","effects/meteor-shower"),
        ("Effect","effects/aether-chains"),
        ("Effect","effects/prism-beacon"),
    };

    private static bool BundledReward(Item item) => MagicalItems.Any(x=>x.Category==CategoryOf(item) && x.Key==item.PrefabKey);
    public async Task<List<ShopBoxResponse>> SeedMagicalBoxesAsync(long adminUserId,CancellationToken ct)
    {
        await AdminAsync(adminUserId,ct);
        try
        {
            await using var tx=await context.Database.BeginTransactionAsync(ct);
            foreach (var old in await context.Items.Where(x => x.IsBoxReward && !x.IsCharacter).ToListAsync(ct))
                if (LegacyCosmetics.Contains((old.Category, old.PrefabKey))) old.IsBoxReward = false;

            foreach(var definition in MagicalItems)
            {
                var key=definition.Category=="Character" ? definition.Key.Split('/')[1] : definition.Key.Replace('/','-');
                var item=await context.Items.SingleOrDefaultAsync(x=>x.ItemKey==key,ct);
                if(item==null)context.Items.Add(new Item{ItemKey=key,Name=definition.Name,Category=definition.Category,IsCharacter=definition.Category=="Character",
                    SellPrice=definition.Price,IsBoxReward=true,IconKey=definition.Key,PrefabKey=definition.Key});
                else if(item.Category==null && item.IsCharacter && definition.Category=="Character")
                { // Enrich pre-feature characters once; retain every existing visual/name and operator setting.
                    item.Category="Character";item.SellPrice=definition.Price;item.IsBoxReward=true;
                }
            }
            var definitions=new[] {("normal-box","Normal Box","boxes/normal",1,100,new[]{5,39,0,33,23}),
                ("crystal-box","Crystal Box","boxes/crystal",5,200,new[]{10,37,0,27,26}),
                ("galaxy-box","Galaxy Box","boxes/galaxy",9,300,new[]{20,35,0,20,25})};
            // Move retired pet odds on existing boxes exactly once. Keep character odds and operator settings.
            foreach (var box in await context.ShopProducts.Where(x => x.BoxKey != null).ToListAsync(ct))
            {
                var odds = Odds(box);
                var pet = odds.SingleOrDefault(x => x.Category == "Pet");
                if (pet == null) continue;
                odds.Remove(pet);
                var categories = new[] { "Skin", "Accessory", "Effect" };
                for (int i = 0; i < categories.Length && i < pet.Percent; i++)
                {
                    var slot = odds.SingleOrDefault(x => x.Category == categories[i]);
                    if (slot == null) odds.Add(slot = new() { Category = categories[i] });
                    slot.Percent += pet.Percent / 3 + (i < pet.Percent % 3 ? 1 : 0);
                }
                box.CategoryOddsJson = JsonSerializer.Serialize(odds);
            }
            foreach(var d in definitions)
                if(!await context.ShopProducts.AnyAsync(x=>x.BoxKey==d.Item1,ct))context.ShopProducts.Add(new ShopProduct{BoxKey=d.Item1,Name=d.Item2,
                    IconKey=d.Item3,DisplayLevel=d.Item4,CoinPrice=d.Item5,CategoryOddsJson=JsonSerializer.Serialize(Categories.Select((c,i)=>new ShopCategoryOddsResponse{Category=c,Percent=d.Item6[i]}).Where(x => x.Category != "Pet"))});
            await context.SaveChangesAsync(ct);await tx.CommitAsync(ct);
            return (await context.ShopProducts.AsNoTracking().Where(x=>x.BoxKey!=null).OrderBy(x=>x.Id).ToListAsync(ct)).Select(x=>BoxView(x,0)).ToList();
        }
        catch(DbUpdateException){context.ChangeTracker.Clear();throw Unavailable();}
        catch(System.Data.Common.DbException){context.ChangeTracker.Clear();throw Unavailable();}
    }
}
