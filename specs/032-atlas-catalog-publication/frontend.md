# Frontend integration

Atlas owns review and publish actions. The backend adds no human approval page or manual per-question owner confirmation. Browser clients must never receive Catalog keys, private Data URLs or answer-bearing snapshots. Atlas server calls the private endpoints; player/dashboard clients continue existing question/live-game APIs.

Atlas publisher UI should show configured target environment, selected context(s), preview missing/identical/adoptable/conflict counts per target, explicit Publish confirmation, and per-release progress/status/safe errors. Saving a draft does not publish. Publish first completes Data import, then stages backend and requests activation. All-context publishing creates independent releases per context. Backend staging alone must never be described as playable.

Actions: preview calls server-owned backend inventory and context GET, without writes; publish submits immutable manifest/chunks through Atlas server; status reads release receipt; retry reuses identical IDs/bodies; stale generation/conflict requires fresh preview. Forms contain no arbitrary backend/Data target URL or secret. The environment chooser contains only server-configured safe target names. Exact public Atlas page routing is owned by the Atlas implementation.

Suggested table fields are context, environment, publication ID, Data state, backend state, received/expected questions/assets and safe error. Loading: disable duplicate submission while server action is pending but preserve stable retry identity. Empty: show no selected questions/context. Error: show a safe actionable conflict/readiness failure without SQL, raw source or credentials. Permissions follow existing Atlas publishing authorization; normal learners/teachers cannot call private publication endpoints.

Managed staged or retired bank rows are excluded on the backend, including journey/lesson counts and library auto-selection. New live-game library selection validates eligibility again; existing frozen games and history retain old versions. Teacher-authored private game questions are outside this shared publication gate.

Deployment readiness must clearly record `EnforcePublishedQuestions=false` until reviewed reconciliation/cutover. While false, unmanaged legacy bank content remains selectable. Setting true hides all unmanaged bank content; it is an operational cutover after inventory/backfill approval, not an implicit consequence of saving or publishing a draft. Refer to [rollout.md](rollout.md).
