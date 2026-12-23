# B2C player setup API

New signups can select **British (IGCSE)** for grades 7 to 12 with eligible IG questions. The same label appears on profiles and Journeys. The stored curriculum and admin key remain `IG`. Existing IG questions are eligible under the gameplay publication policy. Inactive and retired rows do not unlock grades.


Integrated with the coin shop on `codex/coin-shop`. Requires migration `20261028230451_AddB2CPlayerSetup` before `20261029005140_AddCoinShop`.

All endpoints use existing SprintLabs JWT bearer authentication and API version 1. JWT `userId` selects the player; do not submit a user or player ID. Routes also accept the existing `player-profiles` controller alias. Every success uses the existing envelope `data`, `message`, `statusCode`, `errorCode` (Success = 1).

## Check after login

**GET `/api/v1/PlayerProfiles/me/setup`** — authenticated player. No body.

```json
{
  "data": {
    "playerProfileId": 23,
    "nickname": "Space Explorer",
    "grade": 7,
    "curriculum": "Egyptian National",
    "language": "en",
    "gender": "female",
    "isCommunityManaged": false,
    "requiresSetup": false
  },
  "message": "Success",
  "statusCode": 200,
  "errorCode": 1
}
```

`requiresSetup` is true for a B2C profile with a blank name, grade outside 7–12, blank curriculum, or blank language. Existing provider-created names alone do not complete setup. First-time curriculum/language are null. Call after each successful login/session restore; no new token claim or change to existing login/refresh contracts.

Community management is determined server-side by a non-revoked student license matching the player ID, user ID, or email (including pending invitations). A community-managed player always returns `isCommunityManaged=true`, `requiresSetup=false`; community-managed data continues to come from the community flow. This feature does not implement new B2B education mappings.

## Dropdown choices

**GET `/api/v1/PlayerProfiles/setup-options`** — authenticated. No body.

```json
{
  "data": {
    "grades": [7, 9, 10],
    "genders": ["male", "female"],
    "educationOptions": [
      { "curriculum": "Egyptian National", "language": "ar" },
      { "curriculum": "Egyptian National", "language": "en" }
    ]
  },
  "message": "Success",
  "statusCode": 200,
  "errorCode": 1
}
```

Egyptian profiles get grades from active, non-retired Atlas releases under `Eg National`. Grades 7 through 10 use `Egyptian National`. Grade 11 uses `The Egyptian Baccalaureate`. An empty, staged or retired grade contributes no choice. Academic language codes apply per curriculum. Older requests using the previous game label `Egyptian National Curriculum` resolve to `Egyptian National`. Profile reads and saves use the current label. The seeded education pairs no longer populate signup. Completed legacy profiles keep their own curriculum, language and grade options in settings. School management is unchanged.

**GET `/api/v1/Question/journeys`** accepts an anonymous request with no body. The success envelope contains rows with `curriculum`, `grade`, `subject` and `unit`. Intersect these rows with setup options by exact curriculum name and grade. Legacy rows remain available for existing players. Authenticated platform administrators and teachers receive the original catalogue keys for host tools. The shared list remains publicly readable.

**GET `/api/v1/Question?curriculum=Egyptian%20National&grade=7&subject=Science&unit=1`** accepts the player label without authentication and returns the existing game pack. An Egyptian label resolves only for its matching grades and active Atlas rows. British (IGCSE) resolves to playable IG rows. An empty selection returns 404. Invalid filters return 400. Existing bank keys and the trusted game-server API are unchanged.

## Save setup

**POST `/api/v1/PlayerProfiles/me/setup`** — authenticated B2C player only.

```json
{
  "nickname": "Space Explorer",
  "grade": 7,
  "curriculum": "Egyptian National",
  "language": "en",
  "gender": "female"
}
```

Returns HTTP 200 with the same setup envelope above and `requiresSetup=false` after successful persistence. All four values are required. Nickname is trimmed, 1–100 characters, no control characters; duplicates allowed. Grade must belong to the selected curriculum at save time. The alternate PATCH /api/v1/PlayerProfiles/me route also rejects invalid grade changes for these labels with HTTP 400. Curriculum (max 120) and language (max 40) must be a returned pair. Strings are trimmed before comparison. Null, blank, unknown choices and wrong types are rejected. Validation finishes before any player field is changed.

Nickname is the existing `Players.Name`, not a second name column. Curriculum and language are new nullable columns; grade reuses `Players.Grade`. Saving does not change account/legal/Google name, XP, gold, rank, pictures or community records. Repeating the same form is safe; later valid B2C form saves may update these four fields. There is no separate completed timestamp/flag. A normal save requires one database SaveChanges operation. Existing GET `/api/v1/Users/me/player-profile` also returns the new `curriculum` and `language` and the selected nickname as `name`.

`gender` is optional for compatibility with existing profiles and older clients. The API validates
listed values after trimming and lowercasing. Omitting the field or sending `null` preserves the
saved selection. A completed profile without a gender can still enter the lobby. The setup response
returns the saved selection or `null`.

## Errors

- 400: invalid input/pair/grade/missing values. Controlled validation envelope: `{"message":"Invalid Data","statusCode":400,"errorCode":3}`. Malformed JSON/type binding may return ASP.NET validation ProblemDetails instead; handle by HTTP status.
- 401: missing/expired JWT or invalid user ID claim; authentication may return an empty body.
- 403: suspended/locked account, or a community-managed player attempts to save setup. Existing controlled forbidden envelope uses `message: "InvalidAccessToken"`, statusCode 403, errorCode 3; use the GET management flag to decide UI, not the message text.
- 404: signed-in account/player record unavailable; do not create a fake player locally.

## Local/deployment verification

Run `dotnet build SprintLabs.sln`, then `dotnet test SprintLabs.sln`. Apply the migration through the normal deployment process before calling the APIs against a database. Never put JWTs/database credentials in the integration document or game assets. Verify both migrations in the target environment after deployment.
