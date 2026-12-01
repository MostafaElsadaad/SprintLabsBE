# Coordinated question releases — deferred plan

Saved 2026-12-01 at the user's request. Design only: do not implement or activate synchronization as part of the question-image rollout.

## Requirement

Atlas owns educational content. The game and diagnostics services own their databases and accept content through authenticated service APIs; no cross-service database writes or foreign keys. Questions must not become playable until both services have received and validated the identical release. A failed publication leaves the previous synchronized release available.

## Shared identity and immutable content

Preserve QuestionId, typed answer IDs and ImageId across every service. Atlas assigns a ReleaseId to an immutable manifest/snapshot, with a versioned contract and canonical content checksum. Corrected published questions/images receive new IDs and link to their predecessors. Match/history/diagnostic messages include ReleaseId and the shared question/answer IDs. Existing matches keep their release. Retain old content for historical interpretation.

## Prepare, verify, activate

1. Atlas validates/reviews a release and durably records its manifest and destination delivery work in one local transaction.
2. A worker calls each receiving service's authenticated prepare API. Each service validates and persists pending content in its own local transaction, then acknowledges the release ID/checksum.
3. The coordinator waits for matching durable acknowledgements from both game and diagnostics. One failure blocks this release; retry transient errors with bounded backoff and show validation failures to the education team.
4. Record a durable activation decision only when both destinations are ready. Gate new match admission on that coordinated decision, rather than two unrelated active flags. Requests carry ReleaseId so both systems resolve the same content. Define the exact activation/readiness API before implementation, including recovery after an acknowledgement is lost.
5. Reconcile release manifests/checksums after restarts and on a schedule. Duplicate deliveries must be idempotent. Retirement goes through the same ordered coordination; a delayed publish must not reactivate retired content.

Separate database commits cannot occur at exactly the same physical instant through ordinary HTTP. The guaranteed behavior is synchronized usable content, not a distributed wall-clock commit. Each release can exist as pending in one database while delivery to the other is retried.

## Failure policy

No partial new release becomes playable. Keep the last fully prepared/activated release usable during publication outages. If the business instead requires stopping gameplay whenever diagnostics is offline, implement an explicit availability gate; this stricter outage policy is not implicitly authorized. Pending retries and an activation decision must survive coordinator/service restarts. Do not roll back a successful destination by deleting referenced content.

## Minimal implementation later

Start with HTTP and durable Atlas outbox/publication delivery records; reuse existing receiver validation and immutable-ID rules. Add coordinator release/manifest state, per-destination readiness/status, restricted service credentials, Publish/Retry/status UI, and reconciliation. No broker is required initially. Do not implement automatic publication on ZIP import by accident.

## Acceptance checks

Both endpoints agree on release/checksum; one destination offline blocks new release; retries neither duplicate questions nor alter IDs; prepare/activation failures recover after restart; out-of-order publish/retire is rejected; active/history releases remain resolvable; no game/diagnostics database credentials in Atlas or Unity.

## Current scope separation

The image feature remains independent: Atlas ZIP -> Atlas question database + persistent VM PNGs -> existing explicit service export/publication -> game API returns ImageId/ImageUrl. No diagnostics integration or coordinated release code is included in that rollout.
