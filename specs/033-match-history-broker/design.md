# Completed-match history broker handoff

Implement the user's send-and-receive option. Noor owns later student registration,
identity mapping and analytics ingestion. No merge, deployment, live publication,
or modification of production/staging data is authorized before the user's review.

## Existing behavior and selected approach

`MatchProgressionService.CompleteCoreAsync` validates the authoritative human roster,
stages typed question responses and saves rewards inside one transaction. Repeated
completion returns saved rewards. The data service currently expects separately
registered students and has no broker intake. The existing RabbitMQ `sprintlabs`
vhost has durable topic exchange `sprintlabs.events`, quorum queue
`sprintlabs.diagnostics`, and binding `student.question-history.recorded.v1`.

Use one versioned event per human player per completed match. Save its immutable
JSON in a transactional backend outbox alongside the match, histories and rewards.
A separate worker publishes persistent messages with mandatory routing and publisher
confirmation, using recoverable database leases and retry backoff. Delivery is at
least once. The data worker stores a durable inbox receipt before acknowledgement;
same-ID redelivery is a no-op and changed same-ID payloads are quarantined.

Direct publication inside match completion would couple rewards to broker uptime;
publication only after commit could lose messages during a crash. Automatically
running analytics would require making identity and incomplete-answer assumptions
that the user explicitly allowed Noor to finish. Those approaches are excluded.

## Contract and boundaries

Use stable `eventId`, event type/schema version, source/environment, backend match
and player-profile IDs as decimal strings, match context, player result, and answers
in the original per-player order. Include shared question UUIDs and typed selections
when available; preserve legacy numeric IDs separately. Preserve measured times in
seconds and milliseconds explicitly. Unrecorded timeout, stress and hint data stay
unknown. Never identify a student by backend account ID, email or display name.
Zero-answer human players still get an event; bots are not added to the human roster.
No question text, correct-answer bank, credentials or personal identity fields are sent.

Receipt means persisted for Noor, not registered, diagnosed, or processed by ML.
Inbox records require no existing student row. Unknown schema/malformed or conflicting
events are sent to the existing failed exchange/queue with confirmation before the
original delivery is acknowledged. Storage/transport failures leave delivery retryable.

## Configuration, isolation and verification

Both components default to no live broker connections. Environment identity and broker
connection secrets must be provided explicitly for deployment. Separate queue/vhost
configuration is required for staging versus production; this task does not provision
or change the live broker. The user approved the pinned AMQP client dependencies:
RabbitMQ.Client 7.3.0 and Pika 1.5.1. Existing application dependencies may be restored for tests.

Prove atomic rollback, completion replay, immutable ordered payloads, unknown fields,
retry/lease recovery and multi-worker claims using relational tests. On the receiver,
prove restart persistence, duplicate suppression, identity independence, poison-message
quarantine and acknowledgement only after durable success. Include a shared example
fixture and a detailed Markdown contract/operations handoff for Noor.
