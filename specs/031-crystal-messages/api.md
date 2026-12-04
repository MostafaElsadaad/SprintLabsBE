# Crystal messages API

The game reads the global bilingual crystal dialogue catalogue. Each row is one message variant for a gameplay event. The first migration imports the 35 variants from Crystal Messages.xlsx, rows 2–24, and the 32 existing HUD and notification messages.

| Method | Route | Access | Success data |
| --- | --- | --- | --- |
| GET | `/api/v1/crystal-messages` | Public | Array of message rows, sorted by event key then ID |
| POST | `/api/v1/admin/crystal-messages` | Active platform admin | Created message row |
| PUT | `/api/v1/admin/crystal-messages/{id}` | Active platform admin | Updated message row, retaining the ID |
| DELETE | `/api/v1/admin/crystal-messages/{id}` | Active platform admin | Removed message ID |

POST and PUT take the complete variant.

```json
{
  "eventKey": "SkipUsed",
  "englishText": "{actor} froze {target}'s turn!",
  "arabicText": "{actor} وقف {target} عن الحركة"
}
```

Successful requests return HTTP 200 with the standard envelope. A GET response looks like this.

```json
{
  "data": [
    {
      "id": 27,
      "eventKey": "SkipUsed",
      "englishText": "{actor} froze {target}'s turn!",
      "arabicText": "{actor} وقف {target} عن الحركة"
    }
  ],
  "message": "Success",
  "statusCode": 200,
  "errorCode": 1
}
```

The event keys are case sensitive. Both languages require 1–500 characters after trimming. Enter Arabic in normal reading order. Templates accept plain text, including line breaks. The following events support optional placeholders. Other events use plain text.

| Event | Placeholders |
| --- | --- |
| `SkipUsed` | `{actor}`, `{target}` |
| `Overtook` | `{rank}` |
| `MissionCompletedText` | `{title}` |
| `PowerUpOnYouText` | `{actor}`, `{powerup}` |
| `PowerUpOnOtherText` | `{actor}`, `{powerup}`, `{target}` |
| `FinishLineText` | `{name}` |

Supported event keys:

- `Activation`, `PowerUpTime`, `WaitingMovement`, `LowRoll`, `HighRoll`
- `CorrectAnswer`, `IncorrectAnswer`, `CorrectStreak`, `IncorrectStreak`
- `MonsterWon`, `SmallCatLost`, `MonsterLost`
- `MineEarned`, `MineUse`, `SkipEarned`, `SkipUse`, `SkipUsed`
- `BecameFirst`, `Overtook`, `Overtaken`
- `LateLastIncorrect`, `LateFirstCorrect`, `LateFirstIncorrect`
- `AnotherPlayerAnsweredText`, `PowerUpTakenText`, `ShieldPlayer Swaping`, `ShieldSkip Turn`
- `ShieldMoving Back`, `ShieldSlow Move`, `ShieldPlayer`, `FogText`
- `SwapPlayerText`, `DoubleXPPowerUpText`, `PlayerSwapPowerUpText`, `LandMinePlantedText`
- `PlayerSkipPowerUpText`, `TimePowerUpText`, `EasyPowerUpText`, `NoMoveText`
- `MoveBackText`, `SlowMoveText`, `DecreaseTimeText`, `StageReadyToMoveText`
- `StagePlayersMovingText`, `StagePlayersTrapText`, `StagePlayersCutSceneText`, `StagePlayersBrawlText`
- `StagePlayersQuestioningText`, `StageWaitRollDiceText`, `StageWaitOthersText`, `StageWaitPlayersQuestioningText`
- `MissionCompletedText`, `PowerUpOnYouText`, `PowerUpOnOtherText`, `FinishLineText`

Invalid fields or placeholders receive HTTP 400. Administration receives HTTP 401 without a bearer identity and HTTP 403 with an authenticated identity whose account is ineligible. Missing edit or delete IDs receive HTTP 404.

`data: []` is a valid catalogue. Deleting the final variant for an event silences that event in a game client that has downloaded this catalogue. The initial import runs once as part of the migration and preserves subsequent deletions.
