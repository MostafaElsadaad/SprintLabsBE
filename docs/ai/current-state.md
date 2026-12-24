# SprintLabs current state

## 2026-12-25 - Unity Editor development coins

Ctrl+F10 requests 7,000 coins for the signed-in catalog development player. The Staging
profile opts in through appsettings.Staging.json. Other profiles default to disabled
and a runtime override can turn it off. The authentication guard, development key and isolated
database check still apply. See [shop API](../../specs/030-coin-shop/api.md).

## 2026-12-23 - Production backend reconciliation

Production was verified on `ce32bbb` with Atlas catalog publication, match history publishing, analytics receipts, British (IGCSE) signup and randomized match packs. Development added the Magical Box changes in `0ed79a5`. This integration keeps both histories. The production deployment and reward seed remain separate manual actions. Check client compatibility before either change.

On staging, check the VM runtime settings for the staging broker, analytics receiver and dedicated game server address before testing those features. A successful build alone does not enable them. Keep credentials on the VM and keep staging isolated from production.

New signups can select **British (IGCSE)** for grades 7 to 12 with eligible IG questions. The same label appears on profiles and Journeys. The stored curriculum and admin key remain `IG`. Existing IG questions are eligible under the gameplay publication policy. Inactive and retired rows do not unlock grades.


## 2026-12-18 - Player setup curriculum visibility

Signup reads active Atlas grades via the setup and Journey endpoints. Eg National maps to Egyptian National for 7-10 and The Egyptian Baccalaureate for 11. The game still reads Journeys anonymously, so existing accounts retain legacy Journeys. See specs/029-b2c-player-setup/api.md. Production has 15,891 active questions across grades 7 through 11. The previous game label Egyptian National Curriculum remains accepted for older profiles and requests. No Unity update or migration is required.

## 2026-12-18 · Match history and Atlas release

Production and staging now use backend code at 96189c8 on release/catalog-match-history. The opt-in hosted publisher sends one confirmed event per human player after completion commits. The independent receipt worker validates environment, event, player and match before recording the analytics reply. MatchHistoryBroker__ReceiveAnalytics enables that receiver. Apply the outbox, both catalog migrations and MatchAnalyticsReceipts. The paired Data worker code is 9e28c7d. Keep broker access private with separate credentials and virtual hosts per environment. Existing feature branches remain independent.

Atlas publication is enabled for its own environment. Production publication requires explicit owner approval. No new production questions were published by this rollout. Preserve existing legacy questions while reconciling shared IDs. The result is stored on the outbox row. No client UI change is included.

Release tests passed 867 with 20 opt-in skips. An isolated round trip verified confirmed delivery, student creation, duplicate suppression, diagnosis after 100 answers and retry when a question became available. Synthetic inputs began at the outbox. A live production match is still an acceptance check.


2026-12-13: Atlas catalog publication deployed to staging only from backend
d0b2ff0, Atlas773b9a6 and Data b2cb089. Additive catalog and legacy-retirement
migrations applied on Noxed_Game_Staging; Data uses a separate durable
Noxed_Catalog_Staging database. Private catalog authentication/environment checks,
existing grade7 reads, Atlas Publish frontend and matching schema checks passed.
Ingestion is enabled for staging; strict legacy cutover remains false pending
reviewed bulk publication/reconciliation. No question release was approved by the
deployment, production containers were unchanged, and feature branches remain
unmerged. Versioned images and previous containers/backups are retained under
/opt/noxed-staging/catalog-release-20261213. Carry these feature commits/config
into the next normal CI rollout; Data CI currently recreates its .env.

## 2026-12-12 - Match history broker integration (local feature branch)

`feature/match-history-broker` stages one immutable event per human player in the
match-completion transaction. An opt-in hosted worker uses RabbitMQ publisher
confirmations, mandatory routing and a leased retryable outbox. The paired data
branch stores manually acknowledged, deduplicated inbox receipts without creating
students or invoking analytics. Noor owns those next steps. See the
[handoff](../../specs/033-match-history-broker/NOOR-HANDOFF.md) for schema, contract,
configuration and rollout instructions. Apply the additive outbox migration before
running the new backend, even with publishing disabled. Capture is always active;
old completed matches are not backfilled.

Full local suites: backend 840 passed/20 skipped; data 353 passed/9 skipped,
4 xfailed/7 xpassed (existing baseline statuses). Five C# AMQP tests and two Python
cross-language worker tests separately passed against an isolated local RabbitMQ
4.4 broker. Live MySQL/staging acceptance remains unverified. User approved pinned
RabbitMQ.Client 7.3.0 and Pika 1.5.1. No push, merge, deployment, live schema change
or publication; owner review is required before rollout.

The burst refinement reuses a singleton publisher connection/confirmed channel,
serializes channel access and reconnects after failed sessions. The data compose
profile supports `MATCH_HISTORY_CONSUMER_REPLICAS` (default one) and enforces shared
MySQL inbox storage. A 300-history/6,000-answer burst from ten concurrent thirty-human
match completions passed with two real receiver processes, interruption recovery
and all-event duplicate replay. See
[burst verification](../../specs/033-match-history-broker/burst-verification.md)
for local measurements and the deferred in-flight confirmation-cancellation test.

2026-12-02 environment decision: existing public API/dashboard/Atlas are retained as production; new independent staging deployments are being provisioned on Oracle. See deploy/ENVIRONMENTS.md for explicit targets, full-snapshot initialization, isolated credentials, staging CI and manual production release. Dashboard staging is deferred; Learning Intelligence is untouched. New GCP production game VM exists at game.noxed.tech / 34.78.110.120; game runtime acceptance is tracked separately. Older notes calling api.noxed.tech staging describe the previous topology.

Last documentation review: 2026-12-02. This is shared repository context. Verify current source, branches and environments before acting.

## Architecture and authority

.NET 8: API -> Application/Infrastructure; Application -> Domain; Infrastructure -> Domain; Domain -> Shared. Follow AGENTS.md: thin controllers, MediatR slices, existing repositories, EF Core/MySQL and BaseResponse envelopes.

The backend owns persisted identity, wallet, XP, level, rank, inventory, mission progress and question history. Trusted Mirror servers report match facts. Player clients cannot award themselves rewards. Platform administration is checked against database users; community access uses active scoped membership and roles.

## Feature map

| Area | Source contracts |
|---|---|
| Identity, communities, teachers, students | Relevant `specs/001-*` through `specs/025-*`; later features extend earlier ones |
| Development player login | `specs/020-production-like-dev-auth/api.md` |
| Relational questions and typed history | `specs/026-question-data-scheme/api.md` |
| Match registration/completion and progression | `specs/022-match-progression-apis/api.md`, `specs/027-game-postmatch-integration/api.md`, current services/tests |
| Weekly/seasonal missions, claims/history | `specs/023-missions-system/api.md` |
| Bundled profile/avatar selection | `specs/028-bundled-profile-appearance/api.md` |
| B2C nickname/grade/curriculum/language | `specs/029-b2c-player-setup/api.md` |
| Coin shop, inventory and equipment | `specs/030-coin-shop/api.md`, `specs/030-coin-shop/game-integration.md` |

Older specs can describe earlier delivery stages. Resolve disagreements against actual controllers, DTOs, services and tests, then correct stale documentation.

## Important current behavior

- Anonymous GET `/api/v1/Question` reads relational Questions and typed tables, preserving `data.payloadJson.Questions` for the game. No legacy fallback. Assignment filters are rejected. Publish using admin PUT `/api/v1/Question/bank`; old root PUT maintains legacy packs only.
- Educational tooling generates shared question UUIDs once. Preserve question/answer identities across services. Question timers and typed history durations use seconds; some legacy match summary fields explicitly use milliseconds. Follow each DTO's units.
- Match registration/completion requires GameServer authentication; normal JWTs do not authorize trusted match facts. Completion is bulk per match with retry protection. Preserve stable registration/request identities.
- B2C setup reuses Players.Name/Grade, adding Curriculum/Language. Community-managed players cannot overwrite community setup through the B2C form.
- Shop uses the existing Gold wallet and inventory. Permanent purchases require a stable requestId for retries and do not auto-equip. Asset keys map to bundled Unity assets. No default shop listings are automatically seeded.
- Mission boxes and direct character shop listings are distinct. Do not convert existing non-character reward items through shop tooling.

- 2026-12-06 local change: mission response mapping supplies optional Arabic titles and descriptions for built-in weekly, seasonal and demo missions by stable key. Existing player snapshots are localized on read without a migration or reseed. Unity selects Arabic text using the display locale.

## Recorded rollout and limits

B2C setup and shop were merged through backend PR #44 into `development` as `741bc2d0d62b3aaaebeb09c1e102dcb27b1e94ab`. Staging workflow run `40801951920` succeeded on 2026-10-29. Both migrations and three example education pairs were verified. No shop seed or test purchase was executed during that deployment verification; recheck current content rather than assuming it remains empty.

Combined suite at that rollout: 700 passed, 13 opt-in MySQL tests skipped, 0 failed. Skipped tests do not establish live MySQL concurrency correctness. Backend deployment alone does not establish Unity integration: inspect the game's current source and PROJECT_HANDOFF.md.

## Environments and working copies

- Backend: `https://github.com/MostafaElsadaad/SprintLabsBE`; staging branch `development`.
- Unity: `https://github.com/MostafaElsadaad/SprintLab`; inspect its current branch, AGENTS.md and PROJECT_HANDOFF.md.
- Production API: `https://api.noxed.tech`; staging API: `https://staging-api.noxed.tech`; local example API: `http://localhost:5153`. Backend API and Mirror server addresses are separate settings.
- Paths vary by workstation. Never assume another developer's drive letters, credentials, branch or dirty files are available.

See [the developer guide](game-developer-guide.md) for local setup, seeds and cross-repository changes.

## Maintaining this memory

Update this file after material backend feature/integration/deployment changes, with factual behavior, links, validation and known limits. Update owning API/frontend docs too. When Unity changes, follow its PROJECT_HANDOFF.md rules. Distinguish implemented, tested and deployed states. Never record credentials, personal player data or copied conversation transcripts.

## 2026-12-04 - Crystal messages (local)

- Added the global bilingual crystal catalogue and platform-admin create, edit and delete operations.
  The one-time schema migration imports 67 dialogue, HUD and notification variants across 55 event keys.
- Public catalogue reads return an empty array when all variants are removed. Admin changes require
  an active, unlocked account with the platform-admin flag verified in the database.
- Focused HTTP tests with SQLite passed for reads, writes, deletion, validation and access control.
  The API is implemented locally and has not been deployed. See [the API contract](../../specs/031-crystal-messages/api.md).

## 2026-10-30 - Development school assignment (local branch only)

Branch codex/development-school-assignment adds an explicit platform-admin setup action
POST /api/v1/admin/development-players/{accountKey}/school for existing catalogue accounts,
under the existing non-Production development guard/key. It creates/activates a matching
Student license/membership using existing serializable enrollment transactions and seat
capacity. Stable tuple retries reuse the license; role/identity/enrollment conflicts are
rejected. Provider identity, player IDs, progression and normal login remain unchanged.
See specs/020-production-like-dev-auth/api.md and frontend.md. Twenty-one new SQLite/HTTP
checks pass. No schema or package changes. Not deployed; no live assignment performed.

## 2026-10-31 staging deployment recovery and demo leaderboard fixture

User merged PR #47, including the persisted-lockout regression without its UserService fix.
Release tests reproduced one failure. Restored the complete identity mapper as 925db67, then
merged PR #48 into development as f50316b after reconnecting GitHub securely. Staging workflow
completed successfully. Prior failed workflow stopped at Test before changing the live container.
No credentials are in this document, source or diagnostic outputs.

Local SeedLeaderboardDemo action now prepares eight existing catalogue students across three
classes in an explicitly chosen active school/grade. It reuses capacity-aware enrollment and
normal calculated match rewards; three tagged synthetic matches dated to UTC period starts
provide Year/Month/Week test data without resetting progression. Stable per-period keys prevent
duplicate rewards; fresh per-match scopes preserve interleaved normal rewards. Production and
ordinary users are refused by existing guard/admin checks. Docs: specs/020-production-like-dev-auth.
Ten fixture tests passed (including SQLite); no migration or package change. Not yet published
or invoked on staging. Next: final Release suite/review, publish, invoke once for Demo School
community 6 / Grade 7 ID33 / base Class7A ID1, and verify actual leaderboard/class subsets.
## 2026-11-07 - Local dashboard staging fixes

Clean publication worktree is on codex/staging-dashboard-fixes with uncommitted email-link and scoped student teacher-filter changes. Existing staging deployment is unchanged. No migration, seed or package change. Release suite: 792 passed, 15 opt-in MySQL tests skipped. See specs/028-staging-dashboard-fixes/api.md and frontend.md for contract and rollout checks. Deploy the matching frontend and backend, then retest fresh email links and all three public UI roles. Original backend checkout edits were preserved.

## 2026-11-07 - Dashboard fixes deployed to staging

PR #54 merged into development as e8d31b7; staging workflow 42403030539 succeeded.
Companion frontend PR #10 merged as bdfcfbb and workflow 42403045428 attempt 3
activated the new dashboard release. Twelve live API/email checks passed:
owner/teacher login, unchanged demo student totals, scoped teacher roster/stats/
CSV export, invalid filter rejection, teacher authorization, and fresh QA reset
email host/base/auth route plus HTTP availability. Frontend Chrome checks covered
all three role views and teacher direct owner-route rejection. No migrations,
seed changes or seeded password/enrollment writes. Public full mutation/mobile
acceptance still remains; see frontend STAGING_DASHBOARD_FIXES.md for deployment
key/cache configuration and backend specs/028-staging-dashboard-fixes for contracts.

## 2026-11-12 - Backend DNS migration

Staging API/SSH now use `api.noxed.tech`; the dashboard is at `https://dashboard.noxed.tech/`.
Namecheap DDClient is active and No-IP DUC has been removed. Existing-client compatibility
continues through the old virtual host only while its No-IP DNS remains maintained.
Unity settings and dashboard API/deployment settings were updated in companion repositories.
The staging workflow uses the new non-secret SSH hostname. Database connection configuration
must come from the process environment or User Secrets; the legacy tracked connection-string
fallback is now empty. Staging's database environment override was verified without printing it.
Mail fallback host uses the new API hostname; effective staging mail remains mailpit:1025.
Backend frontend links use the dedicated dashboard origin. Live API/question reads, authenticated
browser session refresh/Communities reads, and service health checks passed. No schema/seed changes.
Publication validation: Release suite 795 passed, 15 opt-in MySQL tests skipped, 0 failed.

## 2026-12-01 — Optional question prompt images

Backend PR #56 merged into development as e35025b9c30ea183c6289b682fdd591abc069c87. CI/CD run 46688802937 succeeded. Live staging verification confirmed nullable binary(16) Questions.ImageId and imageId in the public QuestionDataRequest Swagger schema. Release suite: 804 passed, 15 opt-in MySQL tests skipped. Existing question routes/history remain compatible; normal/live-game wrappers derive ImageUrl from the shared ImageId and configured HTTPS media base.

Atlas ZIP/media rollout is tracked in Noxed.EducationAuthoring PRs #13 and #14 (persistent /data/question-images, image-aware exports, backup/upload-limit changes). Its CI runs actual MySQL and browser tests; consult that rollout for current media/upload verification. Import remains separate from explicit publication into the game bank; this rollout does not insert the supplied placeholder questions or synchronize diagnostics.

The requested coordinated game/diagnostics release design is saved, deferred and unimplemented, in specs/coordinated-question-releases/plan.md. Atlas has a matching deferred-plan note. The invariant is that no new release becomes playable until both services acknowledge identical prepared content; no direct writes to another service's database.

Unity image rendering/preparation changes remain local on codex/question-images-vm. Native Unity/Mirror multiplayer/device validation and updated builds remain pending. Contracts: specs/question-images/api.md and frontend.md. Backend deployment evidence: https://github.com/MostafaElsadaad/SprintLabsBE/actions/runs/46688802937 .


## 2026-12-04 — Dashboard completion staging preview

Implemented in uncommitted codex/dashboard-completion worktrees: measured current-roster gameplay metrics, scoped match/participant/typed-answer reports, CSV, recipient-only notification read, coordinator identity/navigation and class hosting/scheduling. Teachers are restricted to assigned active classes; owner-designated ACADEMIC_COORDINATOR teacher memberships receive all active own-school classes without owner rights. LiveGame ClassId/ScheduledAt are nullable for legacy admin compatibility, with migration 20261204021356_AddClassHostedLiveGames. See specs/032-dashboard-completion/api.md and frontend.md.

Staging backend and isolated static dashboard preview are deployed at https://staging-api.noxed.tech/dashboard/ . Production was untouched. Seeded two QA schools, nine staff identities, twelve synthetic reporting players, eight additive existing development-player enrollments, six typed bank questions and four synthetic completed matches/48 answers through normal trusted APIs. Credentials are kept outside Git in a restricted local operator file. Completion replay, school/class isolation and all nine browser logins were verified. Private matches award normal XP/gold but no RP.

Release backend suite: 821 passed, 15 opt-in MySQL tests skipped. Dashboard: 124 passed, build successful, lint zero errors/one baseline warning. Global format check still has pre-existing failures. Matching Unity school/eligibility/reporting patch passed seven focused tests and a Development Linux dedicated-server build; it is NOT deployed, and a real two-client classroom match remains unverified. Game-server deployment needs explicit user approval. No commits/pushes/merges made. Proper staging-dashboard domain/CI remains deferred pending repository administrator access; the QA preview can be replaced by later CI deployments.


## 2026-12-02 — Atlas image package published to staging game bank

Explicitly published the live Atlas service export for context 01a1eaee-8527-756c-8849-f4af5d8fe44e through platform-admin PUT /api/v1/Question/bank at https://api.noxed.tech. All 28 question UUIDs and typed answer/image IDs were preserved: IG / Grade 7 / en / Science / Term 1, Unit 2 (1 question), Unit 5 (12), Unit 8 (15). Nine questions reference seven shared PNGs; the bytes stay on Atlas persistent storage. This was an API content publication, with no backend code/schema/deployment change and no diagnostics publication.

Verified every canonical question against the Atlas export, every package question through anonymous game GET, count=10 behavior for all three units, image ID/URL projection for all nine image questions, and valid public image/png bytes for all seven assets. Question 8a7c0b2f-17a0-5a8c-900d-b75e7622bc38 is an image MCQ in Unit 5. Full non-secret publication/read-back evidence is outside Git at K:/Projects/SprintLab-Artifacts/EDU/Image/atlas-ready-20261202/.

Unity inspection/image work is now merged through game PR #69, main 9aaeea415fff24defbbad931ee8360168f447b05 (supersedes the earlier local-only note). The current custom image UI still needs Unity/multiplayer/device validation; no build or play test was run during this publication. Handoff: specs/question-images/game-integration.md. Mapping/proposed answer times warrant education review; Atlas imports and game publications remain separate explicit operations.


## 2026-12-03 — Grade 7 test fixture IDs rotated in both environments

Owner explicitly requested fresh IDs for the current Grade 7 test copies so the original upload IDs can be reused. Production https://api.noxed.tech and staging https://staging-api.noxed.tech now share a new mapping for 28 IG / Grade 7 / en / Science / Term 1 questions, 96 typed answer IDs and seven PNG IDs. Atlas question copies had already been deleted; only their seven active image registrations/files were rekeyed in production and staging. Grade 8's deleted/reserved image records were left unchanged. Historic audit/upload records were not rewritten; a maintenance audit event was appended.

Operation 77bab385-7679-4202-9638-328c41ccf75c used a successful rollback rehearsal, private database/PNG backups, and one cross-schema transaction with foreign-key checks enabled. No saved QuestionHistory or live-game snapshots referenced these fixtures. All question/answer columns were compared before/after reversing the new IDs; contents/timers are unchanged. Both anonymous game APIs return all 28 new question IDs, nine correct image links, and valid typed answer IDs; all seven PNGs were hash-verified at both origins. The original ZIP passes preview again in both Atlas environments, without reimporting it.

The applied map, rollback/live verification, updated service export and game API snapshots are outside Git at K:/Projects/SprintLab-Artifacts/EDU/Image/identity-rotation-20261203/. The game developer handoff at specs/question-images/game-integration.md and the existing artifact Markdown now use the new IDs and an actual current MCQ response. Start a fresh match/reload the content lab to fetch the new IDs; existing in-memory question banks retain their old identifiers. No application code, migration or deployment was needed.

## 2026-12-07 - Dashboard integration publication preparation

Reconciled the pending classroom hosting/reporting changes with latest development, including Arabic mission titles. Release suite: 822 passed, 15 opt-in MySQL tests skipped. Design-time migration/model consistency check passed using Infrastructure as startup project without a live database connection. Includes scoped reports/typed answers, coordinator scope, class eligibility feed and nullable AddClassHostedLiveGames migration. Matching dashboard and Unity patches are published separately. Old term-reporting work was already delivered through PR53/039b712 and is not reintroduced from its stale branch. The Dec4 temporary legacy game-host production pairing ended on Dec6; gameserver.noxed.tech now targets staging-api while game.noxed.tech targets production. Full multiplayer acceptance remains a separate check.


## 2026-12-04 — Transactional email styling (local)

SmtpEmailService now shares an inline-styled, table-based SprintLabs layout for teacher invitations, administrator setup and password resets. Includes personalized greeting, action button, fallback URL, hidden preview text and explicit UTF-8 MIME encoding. Dynamic strings/URL attributes remain HTML-encoded. No API/schema/authentication or token changes. Infrastructure Release build passed (five existing nullable warnings); rendered exact template at 800px/375px and verified no horizontal overflow plus HTML/attribute encoding. Browser previews are not proof of Outlook/Gmail rendering. No email was sent and this styling is NOT deployed. Preview artifacts remain outside Git.


## 2026-12-07 - Transactional email publication preparation

Publishing the existing inline-styled invitation/admin-setup/password-reset layout and UTF-8 MIME encoding separately from dashboard APIs. Dynamic text and action URL attributes remain HTML-encoded; no API, schema, auth or token behavior changes. Combined Release suite passed: 822 tests, 15 opt-in MySQL tests skipped. No real email was sent during validation.


## 2026-12-07 - Pending feature publication completed

Backend PR64 (scoped reports/class hosting) and PR65 (transactional email layout) merged into development. Production release run47712319278 succeeded from reviewed8ac8eace code; staging run47712135513 succeeded from merge9aee1e6. Verified production/staging question reads200 and new report routes401 without login, production dashboard CORS, applied AddClassHostedLiveGames migration and both nullable columns. Production counts remained116 Players,547 Questions,66 Matches and285 QuestionHistory rows across deployment. Private database/configuration backup and previous image are retained on the VM; this is not off-host disaster recovery.

Dashboard PR12 merged and production CI47713113892 succeeded; the live Nginx release symlink matches e39171d5. Atlas PR20/21 merged. The initial post-merge image build failed before deployment because the canonical Markdown prompt was absent in the frontend Docker stage; the single-file Docker COPY fix passed full CI47712603262, including image build/staging deployment. The public staging Atlas bundle contains the ZIP-help feature. Production Atlas was not redeployed by this task.

Unity PR75 merged classroom eligibility/community reporting and the deployment handoff while retaining newer Arabic mission titles. PR76 publishes portable company/version metadata matching the Dec4 signed production artifacts: version0.1.3/code4. Seven focused native Unity tests passed in an isolated checkout. Unity workflows remain disabled; no game-server rebuild/deployment or Android rebuild occurred in this publication. Current GCP/Oracle game servers remain on their existing releases. Verified production trusted question read200; staging trusted read200 and staging credential rejected by production401. The temporary old-APK production pairing ended on Dec6 and remains ended.

Validation: backend822 passed/15 opt-in MySQL tests skipped; dashboard124 tests and production build passed, lint zero errors/one existing warning; scoped formatting passed. Full dashboard formatting remains baseline-failing on existing UTF-16 JSON examples/unrelated files. Atlas build/lint/three focused browser cases and CI real-MySQL/browser checks passed. Full device/multi-client classroom match acceptance remains outstanding.

Original working copies and stashes were preserved. Local font caches, Firebase/iOS/signing/workstation configurations, generated output and superseded question/term experiments are excluded. The old local term-reporting commit was already delivered through PR53/039b712; the old dashboard deployment commit was superseded by the current production workflow. No credentials, customer data or private artifact files were published. The complete nonsecret publication receipt is outside Git under K:/Projects/SprintLab-Artifacts/Git/merge-pending-20261207.

## 2026-12-22 - Magical Box wardrobe catalogue

The local backend and SprintLab client now share 34 rewards. See specs/031-magical-boxes/api.md.
The seed replaces legacy drops and redistributes pet odds without deleting inventory or changing
character rates. Publish compatible clients and coordinate backend activation with the authenticated
admin seed before reopening box purchasing. This checkout has not been deployed or seeded live.

## 2026-12-20 - Bio Alchemist

The magical-box seed includes Bio Alchemist as a Character reward with key bio-alchemist, prefab and icon characters/bio-alchemist, and default resale value 50. Character weights are unchanged. Shop tests verified repeat seeding, drawing, equip, reload and rejection for a second unowned account. Deploy matching Unity clients and game server before activating the expanded pool through the authenticated admin seed. No live seed or account change was made.


## 2026-12-13 - Atlas catalog publication gate (local)

- Added private service-key `/internal/catalog` inventory, immutable release/chunk staging,
  finalization/status/context and activation. Native typed validation/immutable publication
  is reused; raw six-type Atlas source/taxonomy, PNG bytes and verified Data receipts are
  retained. Activation requires exact committed Data receipt and transactional context
  generation compare-and-swap; declared predecessors retire only from selection.
- Managed staged/retired rows are always hidden from shared bank, journeys/lessons,
  live-game pool and new library selection. History/by-ID and frozen in-flight content
  remain available. Teacher private questions retain existing behavior. Legacy unmanaged
  bank rows remain selectable until explicit EnforcePublishedQuestions cutover (false
  by default); ingestion is disabled by default.
- Backend serves retained immutable PNGs at `/media/catalog/questions/{id}.png` using
  CatalogPublication:PublicAssetBaseUrl. No dependency on Atlas authoring media remains
  for managed content. See specs/032-atlas-catalog-publication for API/frontend/rollout,
  exact configuration and review-only SQL. No new packages/project references.
- Catalog tests use SQLite relational transactions, TestServer, fake Data HTTP and the
  shared six-type Arabic/false/8.125-second/PNG wire fixture. Final full Debug/Release suites: 847
  passed, 15 pre-existing opt-in MySQL skipped; final verification is recorded in rollout
  docs. No deployment or live migration application performed in this task.
