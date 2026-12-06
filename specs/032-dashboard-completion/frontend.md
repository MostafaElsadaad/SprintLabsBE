# Dashboard completion frontend contract

## Navigation and personas

- PlatformAdmin retains Communities and Live Games. Add the owner-assignment dialog to community rows using existing POST admin/communities/{id}/owner (email/name, validation/errors, invalidate list). Do not invent billing or school impersonation.
- CommunityAdmin retains Dashboard, Grades & Classes, Teachers, Students and Settings; adds Reports and class-linked Live Games.
- Teacher and Coordinator use Dashboard, My Classes, Reports and Live Games. Coordinator is a distinct login role and receives all active school classes from the server. It is not owner management access. The owner explicitly selects the academic-coordinator title in teacher editing; warn/re-login after permission changes.

## Reports

Reports list page: optional permitted-class selection, UTC inclusive from/to dates, Apply, CSV export, pagination. Columns: match, completed time, permitted students, correct/wrong totals, accuracy, participant hours. Defaults are current UTC month. Explain participant-duration and current-roster attribution. Do not call these figures diagnostic mastery or attendance.

Match row opens /reports/{id}. Show only returned participants; selecting one loads paged answers with question text/type, unit/lesson, typed selected answer translated with bank labels, correctness and duration in SECONDS. Empty typed history is explicit, especially for legacy/custom live-game questions. Current bank definitions are shown. Preserve permission errors and do not keep stale participant answers visible after access denial. CSV includes all matching report pages with escaped fields/formula protection and UTF-8 BOM.

Loading/empty/error states must be distinct. 401 follows normal login handling; 403/404 do not expose names/answers. Use account-scoped query keys and cancelable reads. Invalid date order and scheduled time are form errors; backend validation remains authoritative. Class dropdown requests only permitted classes; if there are more than the selector page limit, a user must still be able to access the unfiltered report and the server must never broaden class scope.

## Class gameplay

Play Now opens the existing question builder with classId. Teacher class detail offers Create or schedule game and Class reports, plus the most recent completed class matches. Builder adds a permitted class selector and optional local date/time converted to UTC ISO. Required class/grade authorization is server-side. Upcoming scheduled lobbies appear as nextSession; no date means no scheduled session. Start is disabled while not due or while no human has joined, and backend409 explains early starts.

Reuse library/custom questions/saved sets and existing six-type editors. Staff library reads call CommunityDashboard/questions. Keep personal sets/questions private. Staff live detail polls rather than joining the admin-only SignalR hub. Keep the existing API path prefixes for compatibility; do not infer authorization from /admin in the URL.

## Remaining refinements

- Dashboard gameplay cards consume measured backend values. Label comparison previous equivalent period, not previous calendar month. Teacher activity means student matches in current class scope, not teacher attendance/hosting.
- Student statistic cards forward the same roster filters. Enrollment ACTIVE/PENDING/INACTIVE is different from seven-day gameplay inactivity.
- School term progress remains calendar time. Student and class scores use the disclosed all-recorded-activity period.
- Notification inbox offers recipient-only Mark read, refreshes unread counts and handles failures.
- Owner assignment and teacher coordinator designation need clear validation and confirmation of consequences; no arbitrary client-selected actor/community authority.

## Acceptance scenario

Use separate staging accounts for platform admin, school owner, coordinator, teacher A and teacher B, plus another school. Verify lists, filters, roster imports/exports, owner/teacher management, invitations, notifications and marking read. Compare teacher A's class report with coordinator's all-school view. Directly request teacher B's class and another school's match/answers as teacher A; expect404/403 without content. Create a class game, choose questions, schedule/start, enroll real staging game accounts and join the correct development server. Rebuild the Unity server with the school-reporting/eligibility patch before actual class gameplay testing. Complete a match and verify history/rewards and dashboard metrics. Retry completion without duplicate awards. No model-driven diagnostics or assignment-delivery workflow is implied by these game reports.
