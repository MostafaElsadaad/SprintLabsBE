# Broker burst refinement implementation plan

The user approved this refinement on 2026-12-12. Continue inline in the existing
feature worktrees; preserve all existing changes and stop before push/merge/deploy.

## Design

Keep one event per human player. Make the existing publisher an async-disposable
singleton with one lazily opened connection and confirmed channel. Serialize channel
access with a semaphore; discard failed/closed resources and reconnect on the next
outbox retry. Never resend transparently inside the publisher: retain stable IDs
and let the durable outbox own retry/ambiguity. Dispose resources on host shutdown.
Consumer concurrency uses separate compose replicas, default one, each with its
own AMQP connection, prefetch one and manual ACK. No new dependencies or contract
changes. SQLite tests demonstrate local behavior, not MySQL production throughput.

## Tasks

- [x] Add real local RabbitMQ tests proving repeated/concurrent sends use one
  connection/channel, mandatory failure retains retry semantics, and a broker-closed
  connection is replaced on the next send. Observe reuse tests fail first.
- [x] Implement lifecycle in `RabbitMqMatchHistoryPublisher`, register as singleton
  in `ServiceConfig`, and update tests to dispose publishers.
- [x] Configure `MATCH_HISTORY_CONSUMER_REPLICAS` in the optional compose profile;
  document explicit `--scale history-consumer=N` override and shared durable DB.
- [x] Add a local burst test: complete ten real matches of thirty human players,
  retain 300 immutable histories with representative answers, drain using the real
  dispatcher/publisher, and record completion/publication durations and bytes.
  Ten completions start together using independent relational contexts; local
  SQLite locking may serialize commits.
- [x] Run two actual Python consumer processes against those 300 events. Assert
  all exact payloads persisted, both consumers participated, and replay causes no
  new inbox rows. Verify interrupted receiver recovery and test existing database/
  quarantine failure boundaries. Record durations; no production SLA claim.
- [x] Run backend build/full tests and Python full tests, inspect diff, perform
  independent review, resolve material findings, update both Noor handoffs and
  shared context. Remove only the owned temporary local broker container.

## Review focus

No disposed singleton reused, no concurrent channel access, no swallowed publish
failure, cancellation does not corrupt the next send, closed channels reconnect,
disabled startup opens nothing, scaled consumers share durable storage, no change
to per-player capture or independent deduplication. Real MySQL/staging acceptance
and representative maximum-payload production capacity remain rollout checks.

## Execution evidence and review rulings

- Reuse tests failed before implementation (no retained connection), then passed against the isolated broker. Management inventory is eventually consistent, so the test waits for observed session counts.
- Compose replica rendering failed before the setting, then passed for one and two replicas.
- Actual burst: 300 distinct humans, ten concurrent completion scopes, 300 events/6,000 answers; two receipt processes recovered from interruption and deduplicated all 300 replays. See burst-verification.md.
- Ruling: independently scaled receiver processes share MySQL in Compose, enforced by a config flag. Local SQLite remains test-only for scaled-process evidence; deployed consumers require MySQL configuration.
- Final review: fixed the important separate-inbox storage defect with tests observed RED then GREEN. Fixed the startup subscription race to prevent false failures on fast receivers.
- Final minor (deferred): cancellation while a publisher confirmation is pending is not separately fault-injected; pre-send cancellation and broker/channel failure recovery are covered.
- Final ruling: live MySQL throughput, staging acceptance and maximum-payload capacity remain unverified rollout checks; local test evidence must not be presented as production certification.
- Final suites: backend 840 passed/20 skipped; Python 353 passed/9 skipped/4 xfailed/7 xpassed, no failures. Build and whitespace checks recorded in the handoff. No commits, push, merge or deployment.
