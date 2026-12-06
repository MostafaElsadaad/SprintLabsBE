# Dashboard completion API

Implementation: 4 December 2026. These changes are additive except that documented placeholder metrics now contain measured completed-community-match aggregates.

## Authentication and scope

All dashboard operations require a bearer JWT. Staff scope is resolved from active persisted membership in one active community. Owners manage that community. Teachers read/host only assigned active classes. Academic coordinators are active Teacher memberships whose closed, owner-controlled `TeacherTitle` value is `ACADEMIC_COORDINATOR`; they read/host all active classes in their own community, without receiving owner-only teacher/enrollment/profile management privileges. This reuses teacher seats and identity lifecycle. Arbitrary display names and client role cookies do not grant permissions.

`POST /api/v1/Account/community-login` keeps the existing identifier/password body and token response; its role is now `Coordinator` for those memberships. Token identity remains staff identity; authorization checks current persisted membership on each request. `GET /api/v1/CommunityDashboard/me` returns `COORDINATOR` as its staff role. Owner PATCH teachers/{id} accepts the additional closed title. Re-login refreshes dashboard navigation after a title change.

## Measured dashboards

Existing GET `/api/v1/CommunityDashboard/dashboard`, GET `/api/v1/Communities/classes/{id}`, and GET `/api/v1/Communities/teachers/activity` keep their response envelopes/fields.

- Accuracy is total correct / (correct + wrong) * 100, zero when no recorded answers.
- Participant hours sum nonnegative persisted match duration for each permitted participant. They are not app presence or measured engagement telemetry.
- Owner gameplay range uses from/to inclusive UTC dates (default current UTC month), compared with the immediately preceding interval of equal length. The legacy response key gameplayHoursChangeVsPreviousMonthPercent is retained for compatibility; its UI label is previous equivalent period.
- Teacher sessionsThisWeek counts player participations in completed matches in the current Monday-based UTC week. Comparison uses the previous UTC week. A zero baseline gives zero percent, not an infinite improvement.
- Teacher activity totalSessions counts distinct completed matches involving students currently in that teacher's assigned classes; it does not imply that teacher hosted/attended those matches. LastPlayedAt is the latest completed student match in that scope.
- Class inactiveStudentsCount counts linked, non-revoked roster students with no completed community match in the last seven days. Pending accounts without a linked player are not counted inactive.
- Class averages cover all recorded completed community activity of the current permitted roster. Reporting follows CURRENT enrollment class records: historical class membership is not snapshotted in MatchPlayers.
- Class cards nextSession is the earliest future ScheduledAt of a class lobby. No scheduled lobby yields null. Term progress still means elapsed school-term calendar time.

## Reports and answers

| Method | Endpoint | Request | Success data |
| --- | --- | --- | --- |
| GET | `/api/v1/CommunityDashboard/matches` | Optional classId/from/to, page=1, pageSize=10 (max100); date span <=366 days | `{items:[{matchId,matchCode,startedAt,completedAt,participantsCount,correctAnswers,wrongAnswers,accuracy,participationHours}],total,page,pageSize}` |
| GET | `/api/v1/CommunityDashboard/matches/{matchId}` | None | Array `{playerId,name,position,correctAnswers,wrongAnswers,isWinner}`; only permitted participants |
| GET | `/api/v1/CommunityDashboard/matches/{matchId}/players/{playerId}/answers` | page=1,pageSize=20 (max100) | `{items:[{question,response}],total,page,pageSize}` |
| GET | `/api/v1/CommunityDashboard/questions` | Existing QuestionBankFilter query fields | Existing paged bank schema for staff builder; includes correct answers, never call as a student |
| POST | `/api/v1/CommunityDashboard/notifications/{id}/read` | No body | `true`; idempotent and restricted to the current recipient/community |

All success responses use existing BaseResponse with data/statusCode/errorCode/message. `question` uses QuestionDataRequest; `response` uses QuestionHistoryResponse, including shared question UUID, typed answer IDs/values, isCorrect and timeTakenSeconds. All six answer types are preserved. Questions are the current immutable bank definitions, not a new historical content snapshot. Custom/legacy game questions may have summary-only match results and no typed bank history; return an empty history rather than inventing answers.

Common errors: 400 invalid dates/IDs/paging or mismatched class grade; 401 missing/expired token; 403 inactive/ambiguous/nonstaff context or owner-only operation; 404 foreign/unassigned/missing class, match, participant or notification. An empty permitted report page is normal. A shared match does not expose unassigned classmates/other schools through its detail/answers endpoint.

## Class-linked Live Games

Legacy paths `/api/v1/admin/live-games`, `/admin/my-questions` and `/admin/live-game-sets` are retained for compatibility. Their host operations now also authorize active school staff. Platform admins retain global games; school staff can see/manage only class-linked games in their permitted class scope. Personal questions/sets remain private to their owner; staff are not granted other authors' personal content. Admin-only bank mutation remains admin-only.

Create body extends the existing request with optional `classId` and `scheduledAt`:

```json
{"title":"QA class game","classId":123,"scheduledAt":"2026-12-05T10:00:00Z","curriculum":"QA Dashboard","grade":7,"maxPlayers":8,"questions":[]}
```

Use real option IDs; 123 is illustrative. Staff MUST provide an active permitted class with the same numeric grade as the game. Admins may omit classId to preserve open-code games. ScheduledAt must be a future UTC timestamp within one year; omission creates a normal lobby. POST start before its scheduled time returns409. Scheduling reserves a lobby; the host starts it when due. It is not an unattended scheduler, calendar notification or automatic game start.

Responses include classId/scheduledAt. The trusted server active-game feed additionally includes CommunityId and AllowedPlayerIds for class-linked lobbies. Null eligibility preserves unrestricted admin games; an empty list means no eligible class players. A matching Unity server must enforce the numeric authenticated-player list and send the server-provided communityId in BOTH match registration and completion. Older game servers ignore these additive fields and must be rebuilt before class-linked gameplay acceptance. Do not ship an admin key to clients.

Admin SignalR retains its existing global-admin restriction. Staff live views use authenticated polling so class scope is rechecked each read. Teacher hosting does not turn school staff into SignalR platform administrators.

## Deployment and seed safety

Migration AddClassHostedLiveGames adds nullable ClassId/ScheduledAt, class FK with restricted delete and composite ClassId/CreatedAt index. Existing global games remain null/unrestricted. No destructive backfill.

QA seeding is an explicit external operator tool with a hard guard for environment Staging and database Noxed_Game_Staging. It creates labelled synthetic schools, staff and player profiles, preserves existing accounts/passwords, and rejects fixture collisions. Passwords are private inputs, not source or API response fields. Sample match facts are submitted through normal trusted registration/completion APIs with stable identities and replay checks. Synthetic student profiles are not Google/Firebase login credentials.
