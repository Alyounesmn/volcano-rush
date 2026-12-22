<div align="center">

[![Volcano Rush title screen: the volcano erupting above the forest](docs/images/hero-title.jpg)](https://alyounesmn.github.io/volcano-rush/)

# Volcano Rush

**A 3D multiplayer board game made with Unity. Roll the dice, answer the quiz, survive the side quests, and reach the crater before the island is lost.**

[Project page](https://alyounesmn.github.io/volcano-rush/) &nbsp;|&nbsp; [Download for Windows](https://github.com/Alyounesmn/volcano-rush/releases/latest) &nbsp;|&nbsp; [Technical notes](docs/ENGINEERING.md) &nbsp;|&nbsp; [Tests](docs/TESTS.md) &nbsp;|&nbsp; [Credits](CONTRIBUTORS.md)

![Unity 6000.0.38f1](https://img.shields.io/badge/Unity-6000.0.38f1-4A100B)
![C#](https://img.shields.io/badge/C%23-game%20and%20tools-F2541B)
![Node.js and Cloudflare Workers](https://img.shields.io/badge/relay-Node.js%20%2F%20Cloudflare%20Workers-2E6F9E)
![Windows 64-bit](https://img.shields.io/badge/platform-Windows%2064--bit-3E7A2E)

</div>

## The game

Four heroes race from the shores of an island to the top of its volcano. Each turn you roll the dice, choose a path at the junctions, and face whatever the tile holds: a quiz, a bonus, a trap or a side quest. Lose all your hearts and the volcano erupts.

- **1 to 4 players** on one PC, or **2 to 4 players online** with a room code and a text chat
- **3 modes**: Classic, Rush (against the clock) and Nightmare (against the clock, without hero powers)
- **1,700 written questions** plus generated maths, with a difficulty that follows each player's Elo rating
- **7 side quests**, a narrated 3D intro, and victory and defeat cinematics

| | |
|---|---|
| ![Main menu with the Volcano Rush logo over a waterfall](docs/images/main-menu.jpg) | ![Mode selection: three illustrated cards for the three game modes](docs/images/game-modes.jpg) |
| ![The Witch climbing a rope bridge](docs/images/play-bridge.jpg) | ![The Jester on a tile by the harbour, the volcano smoking behind](docs/images/play-harbour.jpg) |

The project began as a team game by **Event Horizon**, six students at ESI Algiers. **Ali Younes Mouhoun**, a member of that team, then continued it. [Who did what](#two-chapters) is explained below.

## The island

| | |
|---|---|
| ![The volcano seen across the river, with villages and forest at its foot](docs/images/map-volcano.jpg) | ![The river and its bridges running along the pine forest](docs/images/map-river.jpg) |
| ![The village: timber houses, fields and villagers](docs/images/map-village.jpg) | ![Forest, houses and a ship anchored off the beach](docs/images/map-forest-ship.jpg) |

The board is the landscape itself. Routes start on four small islands, cross villages, bridges and forest, and meet on the slopes of the crater. The [project page](https://alyounesmn.github.io/volcano-rush/#island) draws the real routes over the map.

## Questions

Landing on a quiz tile opens three questions in the tile's domain: **general knowledge, maths, science or sports**.

| | |
|---|---|
| ![A riddle: what has hands but cannot clap? The right answer, a clock, is shown in green](docs/images/quiz-riddle.jpg) | ![A number sequence with one missing number and a countdown](docs/images/quiz-math.jpg) |
| ![A general question about the Tomb of the Christian Woman near Tipasa, Algeria](docs/images/quiz-algeria.jpg) | ![A science question corrected: the wrong answer in red, the right one in green](docs/images/quiz-science.jpg) |

- The first question matches the player's Elo. A right answer raises the level, a wrong one lowers it.
- Harder questions give more time (20, 25 or 30 s) and more points (10, 20 or 30), plus a speed bonus.
- Fewer than two right answers out of three costs a heart.
- A question does not come back until every question of its level has been asked.

## Online rooms and chat

One player creates a room and shares its code, and up to three others join. Everybody can talk, in the lobby and during the match.

| | |
|---|---|
| ![Online lobby: room code, three players, hero and mode choice, and the chat on the right](docs/images/chat-lobby.jpg) | ![Room chat open at the bottom left while the Werewolf reaches a bridge](docs/images/chat-panel.jpg) |
| **Lobby**: room code, heroes, mode and chat | **In play**: **T** opens the chat, **Enter** sends, **Escape** closes |
| ![A new message shown above the chat button, with three unread messages](docs/images/chat-preview.jpg) | ![A spectator watches another player's quiz with the chat still open](docs/images/chat-quiz-spectator.jpg) |
| **Chat closed**: new messages appear for 7 seconds, with an unread counter | **Watching a quiz**: spectators see the question live and keep chatting |

These captures come from an automated match with four copies of the game on one PC, connected through the public Cloudflare relay. The players are bots and their messages are scripted. [Test results](docs/TESTS.md).

## Side quests

| Lava Timing | Rune Memory | Lightning Quiz |
|---|---|---|
| ![Lava Timing: stop the moving rune inside the golden zone](docs/images/quest-lava-timing.jpg) | ![Rune Memory: four runes to repeat in order](docs/images/quest-rune-memory.jpg) | ![Lightning Quiz: a question with four answers and a short timer](docs/images/quest-lightning-quiz.jpg) |
| Stop the rune in the gold, 2 times out of 3. Reward: 2 extra tiles. | Repeat a sequence of 4 runes, then 5. Reward: your power back, or a heart. | 3 questions, 8 seconds each. Reward: a heart. |

| Picture puzzle | Potion store | Treasure maze |
|---|---|---|
| ![Picture puzzle: a shuffled portrait of the Witch next to its model](docs/images/quest-puzzle.jpg) | ![Potion store: sort coloured potions onto three shelves](docs/images/quest-potions.jpg) | ![Treasure maze: a dark maze lit only around the cursor](docs/images/quest-maze.jpg) |
| Rebuild the picture before time runs out. Reward: a heart. | Arrange the potions to match the recipe. Reward: a shortcut. | Find the treasure with a small circle of light. Reward: a shortcut. |

The seventh is the **cave**, where the player picks the left or the right passage. Bonus and trap tiles add short effects:

| | |
|---|---|
| ![Bonus tile: the Witch gains a heart beside a windmill](docs/images/play-windmill.jpg) | ![Trap tile: a red card says the Knight is dizzy and loses turns](docs/images/tile-trap.jpg) |

## Heroes

| Knight | Witch | Jester | Werewolf |
|---|---|---|---|
| ![The Knight with sword and shield](docs/images/hero-knight.jpg) | ![The Witch in a purple dress and hat](docs/images/hero-witch.jpg) | ![The Jester in a red and yellow costume](docs/images/hero-jester.jpg) | ![The Werewolf, crouched](docs/images/hero-werewolf.jpg) |
| Can block a trap or a lost heart | Reveals one wrong answer | Can roll the dice again | Can sprint extra tiles |

## Two endings

| Victory | Defeat |
|---|---|
| ![Victory: the four heroes standing on the rim of the crater](docs/images/victory-heroes.jpg) | ![Defeat: lava covers the volcano and the village burns](docs/images/defeat-village.jpg) |
| ![Results table: hearts, side quests and Elo of each hero](docs/images/victory-results.jpg) | ![Defeat title over the erupting volcano](docs/images/defeat-title.jpg) |

Both are played in real time on the game's own map, with the heroes of the current match.

## Engineering

| Measured on Intel Iris Xe | Before | After |
|---|---|---|
| Game size | 3.7 GB | **1.1 GB** |
| Map triangles | 11.4 M | **4.7 M** |
| Exceptions logged during a match | about 916 | **0** |
| Quiz layouts without overlap (12 window sizes, 3 question lengths) | 6 of 36 | **36 of 36** |

**Online play is a deterministic action stream.** Every PC runs the whole game. Only the active player's inputs are sent, a small relay numbers them, and all PCs apply them in the same order with the same random seed. State is compared after each turn. This gives reconnection, resume after a crash and host migration without rewriting the game's objects for a networking framework.

```mermaid
flowchart TD
  A[Active player's PC] -- "dice, path, answers" --> R[Relay: orders and stores actions]
  R -- same ordered actions --> A
  R -- same ordered actions --> B[Other PCs]
  B -- "state check each turn" --> C{Same state?}
```

Also in this repository: a mesh simplifier written for the project, a director that shares side quests fairly between players, five custom shaders, and a test harness that plays the built game by itself. [docs/ENGINEERING.md](docs/ENGINEERING.md) explains each one, with test results and known limits.

| Area | Technology |
|---|---|
| Game | Unity 6000.0.38f1, Built-in Render Pipeline, C#, Cinemachine, TextMeshPro, Alembic (lava) |
| Online | C# WebSocket client, JavaScript relay on Cloudflare Workers with Durable Objects, or Node.js on a local network |
| Tools | Unity editor scripts, Python, Bash |

```
Assets/Scripts/Assembly-CSharp/   game logic: turns, board, quiz, side quests, profiles
Assets/Scripts/VolcanoNet/        online play: socket, session, action stream, lobby
Assets/Scripts/VolcanoRuntime/    cinematics, hero rendering, quality levels, effect cards
Assets/Scripts/VolcanoTest/       automated runs of the built game
Assets/Editor/VolcanoTools/       optimiser, build, question import and question bank
Server/                           online relay and its protocol tests
Tools/                            narrator voice, release zip, FPS benchmark
docs/                             project page, images, technical notes
```

## Play it

1. Download `Volcano_Rush_v4.2_Windows.zip` (602 MB) from the [latest release](https://github.com/Alyounesmn/volcano-rush/releases/latest) and unzip it.
2. Run `Volcano.exe`. Windows may warn about an unknown publisher: choose **More info**, then **Run anyway**.
3. Choose **Play**, then Local or Online. Online, one player creates a room and shares its code. No setup is needed, but every player must have the same game version. Press **T** to chat.

**F10** changes the graphics quality. [docs/ONLINE.md](docs/ONLINE.md) covers online play and hosting your own relay (in French).

> [!NOTE]
> This repository holds the code only. Models, textures, sounds, scenes and third-party packages are left out because of their size (about 1.7 GB) and their licences, so the game cannot be rebuilt from this repository alone.

## Two chapters

### 1. The original game, by Event Horizon (2025)

The team imagined Volcano Rush and built its first version together for the ESI second-year team project (2CP): the concept and story, the island and its board, the four heroes and their powers, the three modes, the dice and turn system, the quiz, the first side quests (maze, potions, puzzle, cave), bonus and trap tiles, and player profiles. The team's repository is [Mehdi-h-m/Projet_2CP](https://github.com/Mehdi-h-m/Projet_2CP).

| Event Horizon | GitHub |
|---|---|
| MOUHOUN Ali Younes | [@Alyounesmn](https://github.com/Alyounesmn) |
| BACHI Adam | [@Adam-BACHI](https://github.com/Adam-BACHI) |
| HAMAI Mehdi | [@Mehdi-h-m](https://github.com/Mehdi-h-m) |
| DJOUIDER Mokhtar Anes | [@djouider](https://github.com/djouider) |
| DJEDDOU Moncef | [@D-Moncef](https://github.com/D-Moncef) |
| OUARET Ahmed Yacine | [@yacineouaret](https://github.com/yacineouaret) |

Individual tasks were not recorded, so this chapter is credited to the whole team.

### 2. The continuation, by Ali Younes Mouhoun (December 2026)

Starting from the team's final build, this phase recovered the Unity project, repaired it and extended it:

- **Online multiplayer** with a room chat, and its relay server
- **Performance**: 3.7 GB down to 1.1 GB, four quality levels
- **Quiz**: from 225 to 1,700 questions, adaptive difficulty, Elo saved to profiles, responsive layout
- **Side quests**: three new ones, repairs to the maze, puzzle and cave, fair distribution between players
- **Presentation**: 3D intro, victory and defeat cinematics, narrator, refined heroes, effect cards
- **Reliability**: crash and blocking bugs fixed, automated tests, release packaging

This phase was developed with an AI coding assistant (Claude Code), directed and reviewed by Ali Younes. The narrator is a synthetic voice.

## Roadmap

Not done yet:

- [ ] French menus
- [ ] Fewer draw calls in wide views of the island (about 1,800 today)

## Rights

© 2025-2026 Event Horizon and Ali Younes Mouhoun. No open-source licence has been chosen, so please ask before reusing the code. Third-party assets seen in the game and its screenshots belong to their authors.
