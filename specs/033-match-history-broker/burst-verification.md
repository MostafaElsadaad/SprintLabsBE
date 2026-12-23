# Local broker burst verification

Date: 2026-12-12. Prepared feature branches only; no push, merge or deployment.

## Workload and assertions

Ten independently registered matches, each containing thirty distinct human
players, completed from ten concurrent tasks with independent relational contexts.
There were 300 distinct players and 6,000 answers (twenty per player). The real
completion service atomically retained 300 immutable outgoing histories. Replaying
all ten completions left the exact event IDs and payloads unchanged.

The actual outbox dispatcher drained those events through the refined publisher
into an isolated local RabbitMQ 4.4 durable quorum queue. All 300 outbox rows were
marked published only after mandatory routed publication and confirmation. Payload
size in the final run was 1,953,650 bytes in total. No live broker was used.

Two real Python worker processes consumed against one file-backed SQLite inbox.
A test-only SQL trigger forced INSERT failure after fifty committed receipts. Both
workers requeued failed deliveries; after terminating them, fifty rows remained
durable and 250 messages remained ready. After removing the trigger and restarting
the workers, all remaining messages were received with exact JSON payloads. A test
write lock ensured both replicas subscribed before releasing the backlog. The
restarted workers received 124 and 126 messages respectively. All 300 events were
then published again: 300 duplicate outcomes, still exactly 300 inbox rows, no
quarantine messages and no analytics processing.

## Measurements and limits

In the final local run, the ten concurrent completion tasks finished in **3.37 s**.
The subsequent confirmed outbox drain took **10.76 s**. After receiver restart,
the remaining 250 receipts took **2.75 s**, including process startup and waiting
for both subscriptions. The intentional interruption and total receipt recovery
phase took **4.06 s**; publishing and acknowledging the duplicate replay took
**1.61 s**.

These are separate sequential test phases, not an end-to-end production latency
measurement. The local Windows/Docker/SQLite filesystem and serialized SQLite
transactions affect timings. This verifies delivery/recovery for the stated
workload; it does not establish a production SLA, continuous arrival capacity,
maximum-payload capacity, live MySQL throughput or staging connectivity. Repeat
representative acceptance tests on staging after owner approval to deploy.

## Connection lifecycle and concurrency checks

`MatchHistoryPublisherReuseAmqpTests` observed thirty concurrent sends using one
connection and one channel. A canceled call before sending retained that healthy
session. Disposing the publisher removed the session and prevented further sends.
The recovery test verified an unroutable mandatory send fails, repaired routing
works on the next attempt, a broker-forced connection closure creates a different
connection, and publishing after exchange deletion fails then recovers after the
exchange/binding is restored. Failures are not silently resent by the publisher.

Compose configuration rendering verified replica settings one and two, no exposed
consumer ports, and forced `MATCH_HISTORY_REQUIRE_SHARED_DATABASE=true`. Unit tests
first reproduced acceptance of container-local SQLite, then verified it is rejected
with this flag, including explicit schema initialization. MySQL settings validate
without opening a connection; live MySQL behavior is still unverified.

## Reproduction

Use only an isolated local test broker. The tests require a loopback AMQP URI with
vhost `match-history-test`. Provision a temporary user and pass credentials through
the local test environment, not tracked files. Local broker example ports are
5679 for AMQP and 15679 for management; do not reuse production credentials.

Set `SPRINTLAB_TEST_AMQP_URI`, and for inventory/reconnect tests set
`SPRINTLAB_TEST_RABBITMQ_MANAGEMENT_URI` to the matching loopback management URL.
Set `SPRINTLAB_BURST_EVIDENCE_PATH` to an absolute temporary JSON path, then run:

```sh
dotnet test SprintLabs.Tests/Compass.Tests.csproj --no-restore --filter FullyQualifiedName~MatchHistoryPublisherReuseAmqpTests
dotnet test SprintLabs.Tests/Compass.Tests.csproj --no-restore --filter FullyQualifiedName~MatchHistoryBurstAmqpTests
```

In the data worktree, using the same AMQP URI and burst evidence path:

```sh
python -m pytest tests/integration/test_backend_history_burst.py -s -q
```

`SPRINTLAB_BURST_RESULT_PATH` optionally writes measurements to a temporary JSON
file. Successful C# burst tests leave only their unique `history-burst-<uuid>`
topology for Python; the Python test validates those names and owns its cleanup.
Without an evidence path, C# cleans its topology. The temporary backend database
is removed by its owning test. Keep AMQP/evidence variables unset for ordinary
regression runs; tests skip rather than connect implicitly.

## Review disposition

The independent review's important storage finding was fixed with test-first
MySQL enforcement for Compose. The two-consumer startup race was treated as an
important verification issue and fixed with a subscription barrier. A fixed-delay
connection-close check was replaced by observing disappearance/replacement, and
channel-close recovery was added to the existing recovery test. RabbitMQ's abort
timeout now explicitly uses its five-second minimum.

Deferred minor: cancellation **while a publisher confirmation is pending** has
not been separately fault-injected. Pre-send cancellation, broker connection loss,
channel failure, mandatory returns and outbox confirmed-but-unrecorded retries are
covered. This gap does not claim exactly-once delivery; ambiguous sends always
retain at-least-once semantics and receiver deduplication.

Ruling: use independently scaled processes and shared MySQL for Compose rather
than shared Pika channels or container-local SQLite. This preserves manual-ACK
ownership and cross-replica deduplication; container deployment requires MySQL
configuration. Live MySQL/staging and maximum-payload capacity were outside this
local verification; treating them as certified would risk rollout failures, so
they remain explicit acceptance checks before production promotion.
