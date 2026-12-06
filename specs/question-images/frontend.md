# Game integration: optional question images

Detailed current handoff: [game-integration.md](game-integration.md), including real staging question IDs, response examples, existing Unity hooks and the custom image UI integration point. The IG Grade 7 test package is published to the game bank as of 2026-12-02.

Read the existing question API, types, answer IDs and timer contract unchanged. Each wrapper can now contain ImageId and ImageUrl. Existing text-only questions have no attachment. All six supported types share the same prompt attachment; ImageMCQ is not revived.

Player flow: server sends the image identity/address during bounded preparation; local client downloads over HTTPS with a per-question decoded texture and a bounded disk PNG cache. Readiness is flow control, not client authority over answers or rewards. Ready players wait for the round's other image loads or the bounded deadline. The server starts answering only after preparation. Missing/unavailable images skip that player's question without wrong-answer history or question rewards. Do not retry indefinitely or count image-download time as answer time.

Display: diagram beside the existing prompt/answer panel; preserve aspect ratio, tap to enlarge and tap the enlarged view to close. Text-only panels retain existing layout. Dedicated servers transmit references and do not download/decode textures. No database connection or upload credentials belong in Unity.

Test: use updated local server/client; verify all six types, text-only question after an image, shared image reuse, wide chart/tall flowchart, stale/slow/failed download, disconnect/stage expiry, and unchanged correct/incorrect history/rewards. Use the LaTeX lab in Play Mode with published ImageId/ImageUrl JSON for combined formula/image inspection. Native Editor/Mirror weaving and multiplayer/device checks are required; managed C# compilation alone is not a play test.
