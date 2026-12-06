# Optional prompt images for game questions

For the current Unity handoff and a real published payload, see [game-integration.md](game-integration.md). On 2026-12-02 the Atlas IG Grade 7 acids/bases package was explicitly published to staging: 28 questions, 9 with images, 7 PNGs; all question/answer/image IDs were preserved and canonical/game reads plus PNG delivery verified. The rollout note below describes the earlier deployment, before that content publication.

Backend deployed to staging on 2026-12-01 through PR #56 / CI run 46688802937. The live nullable ImageId column and publish-request schema were verified. Atlas/media deployment is tracked separately in Noxed.EducationAuthoring PRs #13/#14; Unity native validation is still pending. No supplied question content was published by this rollout.

Existing routes/auth remain unchanged:
- PUT /api/v1/Question/bank: platform-admin JWT; QuestionDataRequest adds optional `imageId` (nonempty UUID or null). All existing metadata/typed answers remain required. Existing BaseResponse success returns the shared question UUID. Invalid IDs/body: 400; non-admin: 403; changed content under an existing UUID: 409.
- GET /api/v1/Question: anonymous, existing curriculum/grade/unit/count selection and BaseResponse wrapper `data.payloadJson.Questions`. Optional `ImageId` and `ImageUrl` are added to each image-bearing QuestionWrapper, alongside existing Type/typed data. Text-only wrappers omit these fields. Example excerpt: `{ "QuestionId": "...", "Type": 0, "ImageId": "554ad25e-a836-4529-a03e-0e73c87d6c3a", "ImageUrl": "https://atlas.noxed.tech/media/questions/554ad25e-a836-4529-a03e-0e73c87d6c3a.png", "MCQ": { "Prompt": "Use the diagram", "Timer": 30, "Choices": ["A", "B"], "CorrectIndex": 0 } }`.
- Existing paged bank export returns optional imageId. Existing live-game projection also includes ImageId/ImageUrl.

Migration AddQuestionPromptImages adds nullable binary(16) Questions.ImageId only. It is an external shared identifier, not a cross-database FK. The Atlas asset registry owns file validation and immutable bytes. Publishing admins must ensure referenced assets have been imported and are reachable; the game backend does not fetch external images during publication or ordinary question queries. ImageId participates in immutable question comparisons, so changing/removing it requires a new question UUID. Shared question/answer IDs and seconds stay unchanged. History needs no image columns.

Delivery URL is derived at response time from `QuestionImages:BaseUrl` / `QuestionImages__BaseUrl`, default `https://atlas.noxed.tech/media/questions/`, plus canonical image UUID and `.png`. Use an absolute HTTPS base URL without credentials. Persist neither image bytes/Base64, VM paths nor transient preview/signed URLs in Questions. The same resolver is used for normal and live-game projection.

Atlas owns anonymous read-only `/media/questions/{UUID}.png` consistent with anonymous question access. Atlas upload remains team-session/CSRF protected. No new upload endpoint is added to the game backend. Existing B2B/B2C selection and match/history authorization are unchanged.

Roll out backend migration/API and Atlas image delivery before releasing a client that requires images. Old clients ignore added fields but cannot answer image-dependent questions: do not add these questions to their selected banks until clients/servers are updated. Import/export/publication are separate steps.
