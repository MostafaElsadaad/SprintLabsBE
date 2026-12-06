# Image questions — Unity integration guide

> Environment update — 2026-12-03: `api.noxed.tech` and `atlas.noxed.tech` are now production. For development testing use `staging-api.noxed.tech` and the image URLs it returns at `staging-atlas.noxed.tech`. The original verified payload examples below retain their production URLs. Both banks initially contain the same published questions. See the newer Environments-and-Deployment.md handoff for the current setup.

Verified after the ID rotation: **2026-12-03**. Production: `https://api.noxed.tech`; staging: `https://staging-api.noxed.tech`.

## What is ready

The Atlas acids/bases package has been published through the game backend's admin API: **28 questions, including 9 image-bearing questions using 7 PNGs**. The Grade 7 test copies now use fresh question UUIDs, typed answer IDs and image UUIDs, shared consistently across production and staging. The original Atlas question copies remain deleted; their original upload IDs can be used again. See the dated ID mapping in the adjacent identity-rotation-20261203 artifact folder. Canonical read-back and anonymous game responses were checked for every published question; all seven public PNG URLs returned valid PNG bytes.

| Filter | Published package questions | With an image |
|---|---:|---:|
| IG / Grade 7 / en / Science / Term 1 / Unit 2 | 1 | 0 |
| IG / Grade 7 / en / Science / Term 1 / Unit 5 | 12 | 5 |
| IG / Grade 7 / en / Science / Term 1 / Unit 8 | 15 | 4 |

The complete package contains 11 MCQ, 4 MatchingPairs, 2 Ordering, 2 FillBlank, 5 DragAndDrop and 4 TrueOrFalse questions. Timers are 25–55 **seconds**. The mapping and proposed times still warrant educational review.

## Storage and IDs

Atlas owns the image registry and PNG files on its VM's persistent image storage. The game backend owns its question rows and stores an optional `ImageId`; it does not duplicate the PNG bytes. `ImageId` is a shared external UUID, not a cross-database foreign key.

The game API returns `ImageId` plus an absolute `ImageUrl`. Unity downloads that URL over HTTPS without an authorization header. Use the returned URL rather than a hardcoded VM path, hostname or URL assembled in UI code. An image UUID identifies immutable bytes and can be reused by multiple questions.

These are prompt images alongside text. **Keep the existing answer type**: an image plus MCQ is still `Type: 0`. Do not use the legacy `ImageMCQ` type or put image URLs in the answer choices.

Atlas import and game publication are currently separate operations. This package has completed both. Future imports do not automatically appear in the game, and diagnostic-service publication is not implemented by this change.

## Fetch questions

**GET `/api/v1/Question`**, no authentication. For example:

```bash
curl "https://api.noxed.tech/api/v1/Question?curriculum=IG&grade=7&unit=5&language=en&subject=Science&term=1&count=10"
```

Use `unit=8` for the other image-bearing scope. For content inspection, omit `count` to fetch the scope; `count=10` selects up to ten questions and is not an image-only filter. Do not send `assignment`; assignment requests are rejected.

The HTTP response remains a BaseResponse envelope. Read its **`data.payloadJson.Questions`** array. `payloadJson` is a JSON object, not an escaped JSON string.

The existing Unity `QuestionAPI.GetDataOnly(QuestionSelection, ...)` already unwraps the response and passes a serialized `{"Questions":[...]}` object to its callback. Do not unwrap `data.payloadJson` again in that callback. Use the existing `QuestionAPI`, `BackendSettings` and route builder instead of adding another HTTP client to the UI.

## Real returned question

This exact question is published in Unit 5. The following is one element of `data.payloadJson.Questions`:

```json
{
  "Type": 0,
  "MCQ": {
    "Prompt": "Using the pH paper colour chart shown, milk turns pH paper yellow (pH 6) and egg white turns pH paper blue (pH 8 to 10). If equal amounts of egg white and milk are mixed together, which of these is the closest estimate of the pH of the mixture?",
    "Timer": 40,
    "Choices": [
      "pH 2",
      "pH 7",
      "pH 14",
      "pH 6"
    ],
    "CorrectIndex": 1,
    "ChoiceIds": [
      "c0adbb68-0e4e-4dfc-8cf2-556962dfe58c",
      "de8621f7-b373-418c-b4a6-aaec769c495e",
      "fe862d88-b62f-4c17-8089-ea55bb46fed8",
      "febe026a-86eb-45a3-863e-3f2bda2a22e1"
    ]
  },
  "QuestionId": "2e8edbc0-9a1d-40a4-b882-7b7fd9c5d943",
  "ImageId": "7d8ca9f5-b938-4ca1-8bff-1a314fcdc4cd",
  "ImageUrl": "https://atlas.noxed.tech/media/questions/7d8ca9f5-b938-4ca1-8bff-1a314fcdc4cd.png"
}
```

Text-only wrappers omit `ImageId` and `ImageUrl`. Treat absent/null image fields as no attachment. A question that has an image ID but an invalid/missing URL is an image error, not a text-only question. Preserve the prompt's UTF-8 Arabic/LaTeX source through the existing text renderer; image support does not add LaTeX support to every answer widget.

| `Type` | Nested body | Main answer data |
|---:|---|---|
| 0 | `MCQ` | `Choices`, parallel `ChoiceIds`, `CorrectIndex` |
| 1 | `Ordering` | `Items`, `ItemIds`, `CorrectOrder`, `CorrectItemIds` |
| 2 | `MatchingPairs` | `LeftItems`, `RightItems`, `PairIds` |
| 3 | `FillBlank` | `CorrectAnswers` |
| 5 | `DragAndDrop` | `Spaces`, `Answers`, `OptionIds`, `CorrectAnswers` |
| 6 | `TrueOrFalse` | `CorrectAnswer` |

Each body has `Prompt` and `Timer` in seconds. `Hint` may be absent. All six can have an image on their outer wrapper. Correct-answer fields are part of the existing game contract; the client must preserve server authority for grading and rewards.

## Connect the developer's new UI

The current Unity main already contains the image model, downloading and multiplayer preparation flow. Integrate the new view with those hooks:

| Existing file, relative to Unity repository | Responsibility |
|---|---|
| `Assets/_Project/Code/Core/Questioning/QuestionBank.cs` | `QuestionWrapper.QuestionId`, `ImageId`, `ImageUrl`, type and nested data |
| `Assets/_Project/Code/Core/Questioning/QuestionData.cs` | Typed question bodies and stable answer IDs |
| `Assets/_Project/Code/Backend/Questions/QuestionAPI.cs` | Fetches and unwraps the game API |
| `Assets/_Project/Code/UI/RemoteImages/QuestionImageLoader.cs` | HTTPS PNG loading, cancellation, bounded cache; exposes `Texture` |
| `Assets/_Project/Code/Gameplay/PlayerScripts/PlayerControl.cs` | Image preparation TargetRpc and owner readiness Command |
| `Assets/_Project/Code/Gameplay/PlayerScripts/PlayerQuestion.cs` | Preparation deadline, `PromptImageTexture`, authoritative answer start |
| `Assets/_Project/Code/Gameplay/QuestionUIManager.cs` | Creates each question view and attaches the loaded image |
| `Assets/_Project/Code/UI/RemoteImages/QuestionPromptImage.cs` | Current generic diagram layout and tap-to-enlarge view |

1. Keep the wrapper and typed answer data together while building the question UI.
2. In multiplayer, reuse `PrepareQuestionImageRPC` → `QuestionImageLoader.Load(...)` → `QuestionImageReadyCommand`. The server begins the answer phase after image preparation. The new view should receive the already-loaded `player.PromptImageTexture`.
3. Bind that texture to the new UI's `RawImage`, preserving aspect ratio. Show the prompt and existing answer controls alongside it, with an enlarge action for small labels/charts.
4. `QuestionUIManager.AttachQuestionAudioTracker` currently calls `QuestionPromptImage.Attach(...)`. If the new prefab owns its image layout, replace that image attachment with the new view's binding at the same integration point. Keep the audio tracker and all six question flows. Avoid displaying both the generic attachment and the custom image panel.
5. Clear the previous texture/view when moving to another question, including image → text transitions. Cancel stale loads; late callbacks must not update a newer question. The loader owns its texture lifetime, so do not separately destroy its texture from the view.

For an isolated preview, the loader API is `Load(string imageId, string imageUrl, Action<bool> done)`; after success, use `loader.Texture`. `Cancel()` stops the load and destroys its texture. Do not add a second download in production multiplayer just to bind the new panel.

Current loader limits: HTTPS URL with matching UUID `.png` filename, no credentials/query/fragment; 10-second HTTP timeout; files up to 5 MiB; dimensions up to 4096 × 4096 and 16 million pixels. Cache: `Application.persistentDataPath/QuestionImages`, 128 MiB budget, one decoded texture per loader. Dedicated servers pass references and do not decode images.

## Timing, answer IDs and history

The multiplayer image preparation deadline is 12 seconds. Download/preparation time is outside the authoritative answer duration. Preserve readiness and stage-generation guards when replacing the UI. Client readiness is a flow-control signal; answers remain client intent validated by the server.

If the diagram cannot load, the current server flow skips that player's question without wrong-answer history or question rewards. Show a useful failure state and let that flow continue. Do not start answering a diagram-dependent question with an empty image panel, or retry forever.

Keep the existing gameplay → trusted game server → backend history/post-match path. A new image UI does not need a new result endpoint. Do not send history or claim XP/gold directly from the student UI. Preserve shared `QuestionId` and typed answer IDs when shuffling choices; never regenerate IDs or use the displayed text/index as permanent identity. For the example, selecting `pH 7` maps to `de8621f7-b373-418c-b4a6-aaec769c495e` regardless of its shuffled screen position.

History continues to use player ID, match ID, shared question ID, the type-specific selected answer and `timeTakenSeconds`. It needs no duplicate image data or image columns. Backend contracts: `specs/026-question-data-scheme/api.md` and `specs/027-game-postmatch-integration/api.md`.

## Test with the published content

1. Open **SprintLab → Testing → Open Database Question Lab**, then Play. Select **IG / Grade 7 / Science / en / Term 1 / Unit 5**. This scene reads the game backend and writes no history/rewards. Browse rather than relying on a random ten-question subset.
2. Locate `2e8edbc0-9a1d-40a4-b882-7b7fd9c5d943` for image + MCQ; locate `4f951841-e9d4-4337-908e-8d6110eb17b8` for image + MatchingPairs. Both are in Unit 5.
3. Check Unit 8 as well. Test wide charts, enlargement, text wrapping, image → text transitions and consecutive questions sharing an image.
4. Integrate the custom view into the same prefab/creation path used by gameplay. Verify it in the lab and a rebuilt local server/client match, using real backend development accounts when checking persisted history/rewards. An offline DEV identity is not a persisted player.
5. Test first download and cached download, failed/slow media, rapidly switching questions, disconnects and stale callbacks. Answer timers must start after preparation; missing diagrams must not produce wrong answers/rewards.
6. Check target mobile screen sizes. This task verified backend data and PNG delivery, not the developer's new UI, multiplayer behavior or a device build.

For Atlas authoring previews use **Open Atlas Question Lab** and its in-scene sign-in. For game integration use the database lab: Atlas preview alone does not establish that a question is published into the game bank.

## Future content uploads

Upload the complete questions-and-images ZIP to Atlas first, then export service JSON and publish questions through the game backend's platform-admin `PUT /api/v1/Question/bank`. Preserve all IDs. Keep administration credentials outside Unity. A changed published question under the same UUID is rejected with 409; create a new question version/UUID for changed content. Changing an image's bytes likewise requires a new image UUID.

No backend code deployment or schema migration was needed for this publication. Existing image-capable server/client builds are required to play this content correctly.
