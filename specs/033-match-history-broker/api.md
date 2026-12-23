# Public API impact

No endpoints or request/response DTOs are added or changed.

- `POST /api/v1/Matches`: existing GameServer-only registration, unchanged.
- `POST /api/v1/Matches/{matchId}/complete`: existing GameServer-only completion;
  first successful completion additionally commits one outgoing history event per
  registered human. Existing rewards, `BaseResponse`, replay behavior, validation
  and authorization remain in place. No broker call occurs inside the request.
- Existing history-read endpoints remain subject to their existing user/community
  authorization. No raw inbox/outbox admin endpoint is exposed.

See [NOOR-HANDOFF.md](NOOR-HANDOFF.md) for the event contract, schema and current
AMQP configuration and verification status. No dashboard/client sends events directly.
