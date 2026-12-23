# Match-history broker implementation plan

> Execute inline; keep both repositories on `feature/match-history-broker`.

**Goal:** retain and deliver each human player's completed-match history to the data
service, ready for Noor's subsequent integration.

**Design:** [design.md](design.md). No public API/frontend behavior changes.

- [x] Add failing completion/outbox relational tests (including replay and rollback).
- [x] Add outbox entity/model/migration and immutable per-player payload staging in
  `MatchProgressionService`, preserving the existing transaction and reward response.
- [x] Test and implement leased outbox dispatch with bounded retry delays and stable
  event IDs; only mark published after successful confirmation.
- [x] After dependency approval, add the AMQP publisher and disabled-by-default hosted
  worker with secret-safe logging and deployment configuration validation.
- [x] Add receiver tests, strict versioned-event validation and a durable SQLAlchemy
  inbox independent of student records. Add explicit schema initialization.
- [x] After dependency approval, add the consumer with manual ACK, confirmed quarantine,
  reconnect handling and an optional worker compose profile.
- [x] Validate backend-generated payloads with the Python intake, run focused then
  full regression checks and generate/review additive SQL without applying it remotely.
- [x] Write `NOOR-HANDOFF.md`, configuration examples, rollout/rollback/testing steps
  and clear receipt-versus-analytics status. Present the diff and test evidence to the
  user; do not merge, deploy, or publish test data to the live broker.

## Progress and rulings

- Latest bases: backend `b794604`, data `90af6b5`; original dirty checkouts untouched.
- Backend baseline: 90 progression tests passed, 4 opt-in MySQL tests skipped.
- Reuse observed broker topology; it currently has zero consumers/messages. This was
  read-only inspection, not a deployment or a live publication.
- Choose receipt-only storage for Noor, an option already offered by the user; do not
  fabricate diagnostic inputs or create student identities during transport intake.

- User approved RabbitMQ client dependencies: RabbitMQ.Client 7.3.0, Pika 1.5.1.
- Final regression commands: `dotnet test SprintLabs.sln --no-restore --verbosity quiet`
  passed 840 tests, skipped 20, zero failures; Python `python -m pytest tests/ -q`
  passed 353, skipped 9, xfailed 4, xpassed 7. Expected/unexpected-pass baseline
  statuses are unchanged. Optional MySQL and local broker checks are skipped by default.
- Separately, 5 real local C# AMQP tests and 2 cross-language worker integration tests
  passed with RabbitMQ 4.4 and unique durable quorum queues. This proved actual
  completion -> confirmed publication -> durable receipt, duplicate handling,
  database outage retry, malformed-event quarantine and quarantine-routing failure.
- Backend-generated examples for all six typed response cases are accepted by Python.
- EF generated/reviewed the additive MySQL migration SQL without applying it remotely.
- Detailed Noor handoff and API/frontend impact notes describe implemented versus
  locally tested versus unverified deployment behavior. Nothing pushed, merged or deployed.
- Whole-feature independent code review found two issues, both corrected:
  require an explicit environment even with publishing disabled, and avoid HTML
  escaping expansion in transport JSON. Five regression cases passed; Python
  accepted the actual 3,438,549-byte 1,000-answer completion event without truncation.
