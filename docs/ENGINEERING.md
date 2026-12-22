# Technical notes

These notes cover the second phase of the project (December 2026, versions 2 to 4.2). Measurements were made on one laptop with an Intel Iris Xe graphics chip.

## Starting point

The only complete copy of the team's game was its final build, because the team repository was missing scripts and the map. The Unity project was rebuilt from that build with AssetRipper, then repaired: lost shaders were rewritten, fonts and sprites fixed, and the sky replaced.

## Size and performance

| | Before | After |
|---|---|---|
| Size on disk | 3.7 GB | 1.1 GB |
| Map triangles | 11.4 M | 4.7 M |
| Exceptions during a match | about 916 | 0 |

- `QuadricSimplifier.cs` simplifies meshes by quadric error and protects borders and UV seams.
- `VolcanoOptimizer.cs` compresses textures and audio, adds levels of detail and removes shadows from small objects.
- `AutoQuality.cs` switches between Low, Medium, High and Ultra during play (F10).

In play at 1600 x 900, frame rate is usually 57 to 62 FPS in Ultra (range 38 to 105) and 50 to 180 FPS in Low. Wide views of the island stay at 11 to 22 FPS in Ultra. They are limited by about 1,800 draw calls.

## Online multiplayer

Unity Relay with Netcode for GameObjects was considered. It would have meant rewriting prefabs of a recovered project, and a match would end when its host left. The game uses a deterministic action stream instead.

1. Every PC runs the complete game.
2. The game accepts player input only at numbered input points: start of turn, dice, junction, answers, side quest result, end of turn.
3. Only the active player's PC may answer. Its action goes to the relay, which numbers it, stores it and sends it to everyone.
4. All game randomness goes through `NetGame.Range`, a shared generator seeded again each turn.
5. At the end of each turn, hearts, Elo and positions are compared between PCs.

The relay does not know the rules. The same `Server/room.js` runs on Cloudflare Workers with Durable Objects and on Node.js. Because it keeps the action list, a player who crashes can replay the match at high speed and take their place again.

### Room chat

Chat messages do not go through the action stream, so they cannot desynchronise a match. The relay removes control characters, cuts messages to 200 characters, allows 5 messages per 5 seconds per player and keeps the last 30 for players who join or come back. The game shows `<` and `>` as other characters, so a message cannot inject text formatting. Keyboard shortcuts of the game are ignored while a player types. Messages are not saved to disk and disappear with the room.

### Same questions for everyone

Questions are chosen with shared random numbers, so every PC needs the same question bank. The client sends a content version when it connects, and the relay refuses a player whose version differs from the room's.

## Fair side quests

Side quests first came only from tile positions, so luck decided who got them. `ChallengeDirector.cs` now applies these rules:

- at most 2 puzzles per player, at least 4 stops apart;
- a first side quest by the 4th stop and a second by the 8th;
- the quest given is the one this player has played least.

Over 500 simulated matches, none of the 1,568 players with 8 stops or more had fewer than 2 side quests.

## Quiz

- 1,700 questions in three text files: 874 general, 347 sports, 306 science, 173 maths and logic. `QuizImporter` turns them into Unity assets and rejects empty or repeated answers. More maths questions are generated during play.
- Elo with K = 24. Each question has a rating based on its difficulty.
- `QuizLayout.cs` recomputes the layout for each window size.

## Rendering and cinematics

- `IntroCinematic.cs` and `EndCinematic.cs` play in real time on the game's own map, not as video.
- `CharacterUpgrader.cs` prepares refined hero meshes (bevels, smoothing, baked ambient occlusion). `CharacterLook.cs` swaps them in at High quality and above.
- Shaders written for the project: hero surface, two particle shaders, colour grading and the maze light.

## Tests

`TestBoot.cs` and `NetAutoStart.cs` run the built game from command-line arguments. They do nothing in a normal launch.

| Test | Result |
|---|---|
| Relay protocol, `node Server/test-relay.js` | 22 of 22, on Node.js and on the deployed Cloudflare relay |
| Quiz layout, 12 window sizes x 3 question lengths | 36 of 36 |
| New side quests, each won and lost | 6 of 6 |
| Puzzle opened in 8 places on the map | 8 of 8 |
| End of match: summit, no hearts, timer, exit | one cinematic, Elo changed once, back to the menu |
| 4 players online (instances on one PC) | 19 identical turns, 0 desyncs |
| 2 players through the Internet relay (one PC) | 0 desyncs |
| v4.2: 4 players with chat through the Internet relay (one PC) | 8 identical turns, 0 desyncs, 0 exceptions |
| Online on two separate PCs, played by hand | works, reported by Ali Younes Mouhoun |
| Complete online match won at the summit, played by hand | works, reported by Ali Younes Mouhoun |

[TESTS.md](TESTS.md) shows the output of the v4.2 online tests and how to run them.

## Known limits

- Player profiles store passwords in plain text in a local file (`Players.json`). They only separate local profiles: do not reuse a real password.
- The original dynamic sky could not be recovered. The game uses a fixed procedural sky.
- Villagers do not run during the eruption, because their models have no skeleton. The animals do.
