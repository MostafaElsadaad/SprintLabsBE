# Magical boxes API

Implemented locally 2026-10-31; deployment, migration application and live seeding are separate steps.
Requires additive migration `20261031163813_AddMagicalBoxes`. All responses use the existing
`BaseResponse<T>` envelope (`data` below). IDs are Int64; coins and quantities are Int32.

## Authentication and authority

All player routes require the normal SprintLabs JWT. The user/profile comes only from that bearer.
Unknown users/profiles return404; suspended or locked accounts return403. Client fields such as
userId, playerProfileId, price, coins, category rewards or quantities cannot grant authority.
Admin seed requires an active, unlocked platform administrator from the database.

## Unity character rewards

The explicit magical-box seed includes Bio Alchemist (characters/bio-alchemist), Tech Smith and Soul Mendrix. Each has a default resale value of 50 coins. Reseeding adds missing rewards without granting ownership. Character odds remain 5%, 10% and 20%.

## Read endpoints

`GET /api/v1/Shop` returns `{coins, products:[], boxes:ShopBox[]}`. Direct character listings are hidden.
Only active magical boxes appear. `GET /api/v1/Shop/me/inventory` returns
`{coins,equippedCharacterItemId,items:ShopItem[],boxes:ShopBox[],equippedCosmetics:[{category,itemId}]}`.
Inventory includes positive owned quantities, including owned inactive/retired content.

ShopBox: `{productId,boxKey,name,iconKey,displayLevel,coinPrice,drawCount:5,isActive,quantityOwned,
odds:[{category,percent}]}`. Display levels1/5/9 are labels and never restrict buying/opening.
ShopItem retains itemId/itemKey/name/iconKey/prefabKey/quantityOwned/isCharacter/isEquipped and adds
nullable category and sellPrice. Legacy mission items can have null category and zero sale value.
Categories are exact strings: Character, Skin, Pet, Accessory, Effect.

| Default box | Price | Label | Character/Skin/Accessory/Effect per draw |
|---|---:|---:|---|
| normal-box |100|1|5/39/33/23|
| crystal-box |200|5|10/37/27/26|
| galaxy-box |300|9|20/35/20/25|

## Mutations

Each buy/open/sell accepts only intent IDs in the route and `{ "requestId": "<nonempty UUID>" }`.
Reuse the same UUID after timeout or503. Its scope is the authenticated player across all three actions
and older direct purchases. Reusing a UUID for a different action or target returns409.
Transactions lock/reload the player wallet and resolve dependent inventory rows after the lock.
The saved response and exact reward order commit atomically with all balances/quantities.

| Method and endpoint | Success data |
|---|---|
| POST `/api/v1/Shop/boxes/{productId}/purchase` | `{requestId,productId,coinsSpent,coinsAfter,quantityOwned,isReplay}` |
| POST `/api/v1/Shop/me/boxes/{productId}/open` | `{requestId,productId,rewards:ShopItem[5],quantityOwned,coinsAfter,isReplay}` |
| POST `/api/v1/Shop/me/items/{itemId}/sell` | `{requestId,itemId,quantitySold:1,coinsGained,coinsAfter,quantityOwned,isReplay}` |
| PUT `/api/v1/Shop/me/equipped-item` | ShopInventory |

Buy stores one unopened box and charges its database price. Open consumes one owned box and performs
exactly five independent cryptographic category draws with replacement; each category's eligible item
is selected uniformly, also with replacement. All enabled category pools must contain a recognized
bundled asset before either buying or opening. An inactive owned box can still be opened.
Duplicate draws stack in the existing player inventory. Draw results report final quantity after that
opening and preserve the generation-time item fields on replay, even after later sale/equip/config edits.

Sell removes one positive owned copy and credits its database sale price: defaults Character50,
Skin20,Pet15,Accessory10,Effect10. The last equipped copy cannot sell; duplicates can.
Quantum Scholar remains free/default and is never a box reward or sellable item. Legacy mission
items retain their old category/price semantics. Arithmetic overflow refuses the transaction.

Equip body: `{ "itemId": 123 }` derives the slot from the owned item; client category cannot override it.
Clearing requires `{ "itemId": null, "category": "Skin" }` (or another exact category).
Character null restores the default. Equip consumes no items/coins. Non-character visuals must map to
an explicitly bundled key. Existing `PUT /me/equipped-character` remains compatible, including null.
The itemId property must be present even when null; omitted property returns400.

Common responses:400 invalid UUID/ID/slot;401 missing bearer;403 unavailable account/admin denied;
404 missing product/user/profile;409 insufficient coins, missing ownership, unavailable catalogue,
last equipped copy, nonsellable item or UUID mismatch;503 transient database conflict/write failure.
A failed transaction grants/spends nothing and the same UUID can safely retry.
After successful mutation or replay, refresh inventory; receipt coinsAfter/quantities are historical
snapshots and must never overwrite newer confirmed wallet/inventory reads.

## Explicit default seed

`POST /api/v1/admin/shop/seed/magical-boxes` has no request body and returns ShopBox[]. It creates
missing boxes and up to 34 rewards. ShopService.MagicalCatalogue lists the three characters,
14 wardrobe skins, nine accessories and eight movement effects. Default outfits and normal movement
remain free. Old generic skins, crowns, pets and effects are excluded from new draws. Their rows
are retained for inventory, equipment, resale and receipt replay.

Run the authorized admin seed with the matching release before allowing purchases. It disables
legacy drops and splits existing Pet percentage points evenly across Skin, Accessory and Effect,
in that order for integer remainders. Repeated seeds preserve the remaining odds, configured
prices, visibility, wallet, stock and ownership. A unique-key seed race returns 503 and can be retried.

Box icon keys: boxes/normal,boxes/crystal,boxes/galaxy. No remote asset loading is authorized.

## Compatibility and persistence

New direct `POST /products/{productId}/purchase` requests return409. A previously completed matching
request still returns its original direct receipt and does not charge/grant again. Existing direct
history, unique ownership receipt indexes, mission BoxRewardEntries and mission box claim behavior
are retained. New receipt storage is ShopOperations; unopened stock is PlayerBoxes; cosmetic slots
are PlayerCosmeticEquipment. The new migration writes no player, mission or catalogue data.
Do not downgrade the database after creating magical products without a deliberate data plan;
the previous product constraint cannot represent those new rows.
