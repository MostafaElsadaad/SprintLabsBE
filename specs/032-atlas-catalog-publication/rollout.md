# Rollout and local verification

Implemented locally; no deployment, publication or live schema application is part of this change.

Configure backend with environment-specific secrets outside source control:

```
CatalogPublication__Enabled=false
CatalogPublication__EnvironmentName=<exact Atlas target name>
CatalogPublication__ApiKey=<at least 32 random characters>
CatalogPublication__DataBaseUrl=https://<configured-private-data-origin>
CatalogPublication__DataApiKey=<at least 32 random characters>
CatalogPublication__PublicAssetBaseUrl=https://<backend-public-origin>/media/catalog/questions/
CatalogPublication__EnforcePublishedQuestions=false
```

Defaults are disabled ingestion and non-enforcing legacy transition. Use isolated databases/keys per environment. DataBaseUrl must be an origin without userinfo/path/query/fragment. Trusted configured HTTPS DNS names are accepted; HTTP is allowed only for explicit loopback local tests. Data client redirects are disabled and timeout is 15 seconds. No request can select a private target URL. Managed PNGs are stored in backend DB and publicly delivered from its immutable media route. Image-bearing activation fails when the public asset URL is missing/invalid. Keep proxy body limits >=16 MiB and MySQL max_allowed_packet sufficient for a chunk and immutable source/assets. Preserve UTF8/utf8mb4.

Review `migration-review.sql` and the matching AtlasCatalogPublication EF migration, including restricted source/chunk foreign keys and generation concurrency token. Also review `retirement-migration-review.sql` and CatalogLegacyRetirement: retirement markers exclude explicitly replaced unmanaged questions even while legacy cutover is false, without deleting native history. Both migrations are additive. Generate scripts through Infrastructure's existing design-time factory, never API startup (which calls server-version auto-detection). Commands:

```
dotnet build SprintLabs.sln
dotnet test SprintLabs.sln
dotnet ef migrations script <previous-migration> <catalog-migration> --project Infrastructure --output specs/032-atlas-catalog-publication/migration-review.sql
```

Only apply the reviewed migration to an explicitly selected environment through its approved deployment process. The existing API startup performs automatic migrations, so deploying binaries is itself a schema-affecting operation. Do not launch that host pointed at production during verification.

1. Back up and inventory the environment's existing native IDs/content/assets using read-only Atlas reconciliation. Review conflicts; identical hashes or authoritative native equality establish adoption, counts alone do not.
2. Deploy Data importer/schema and backend gate/schema with publication disabled. Configure matching environment, independent keys and public immutable media URL. Confirm ordinary gameplay still uses legacy unmanaged content while cutover is false.
3. Enable private publication only after owner review. Use local/test fixture first: inventory -> Data stage/chunk/finalize -> backend stage/chunk/finalize. Confirm the new backend bank is empty before activation and that missing/wrong Data receipts fail.
4. Activate with exact Data ready receipt. Read bank/server/game pack, confirm shared IDs, six native shapes, Arabic, false, ordered arrays, 8.125 second timers and backend-owned PNG. Resolve IDs in Data native lookup/grading. Retry all steps with identical identities and confirm no duplicates or generation increment.
5. Publish a revision with explicit predecessor: only the new version is selected, while old ID histories/in-flight games and old immutable image remain usable. Test stale generation, partial chunks, image/source conflicts and worker retry/commit-timeout recovery.
6. After approved initial reconciliation/backfill, explicitly set EnforcePublishedQuestions=true and verify every remaining selectable shared-bank ID has matching committed Data source. This is a separate operational cutover; no protection claim covers unmanaged legacy questions before it.

Rollback ingestion by setting Enabled=false; active eligibility and immutable assets remain. Do not delete snapshots, chunks, source rows or media to undo publishing: those records explain receipts and retained histories. To revert selection, publish a new reviewed release with the current generation and explicit predecessor semantics; retrying an old active publication intentionally does not reactivate retired content. A general withdrawal endpoint is outside v1.

Tests use in-process TestServer, SQLite relational transactions, a fake Data HttpMessageHandler and the checked-in cross-service wire fixture. No live broker/database/service is required by the catalog suite. Existing opt-in MySQL suite remains skipped unless explicitly configured. SQLite verifies atomic rollback and concurrency-token SQL semantics, but production-provider lock/deadlock behavior needs isolated MySQL/staging acceptance in the cross-service task.

Local verification (2026-12-13): catalog suite 25 passed; full Debug and Release suites
847 passed / 15 existing opt-in MySQL skipped / 0 failed. Release build succeeded;
existing repository nullable/default/analyzer warnings remain. `git diff --check` passed.
Schema generation used Infrastructure-only design factory; the initial API-startup EF
command failed on connection discovery timeout before migration generation/application.
The successful migration/script commands perform no schema application. Cross-service
real-provider acceptance is owned by the integration task.
