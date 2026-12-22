# Online tests, version 4.2

Run on 22 December 2026, with the released game and the public Cloudflare relay.

## Four players and the chat

Four copies of the game ran on one PC: one visible at Ultra quality, three without graphics. All were connected through the Internet relay. Bots played the turns and scripted messages were sent for each player.

| Check | Result |
|---|---|
| Turns whose end state is identical on all four copies | 8 of 8 |
| Desyncs | 0 |
| Exceptions in the four logs | 0 |
| Ping seen by the host | 47 to 188 ms |

| | |
|---|---|
| ![Lobby with three players and their messages](images/chat-lobby.jpg) | ![Chat open during another player's turn](images/chat-panel.jpg) |
| ![Preview of a new message and unread counter](images/chat-preview.jpg) | ![Spectator view of a quiz with the chat open](images/chat-quiz-spectator.jpg) |

State recorded at the end of each turn:

```
NetGame: turn 1 end ok: Ali hp=3 elo=1049 tile=0:32 | Maya hp=3 elo=1000 tile=3:0 | Sami hp=3 elo=1000 tile=2:0 | Lina hp=3 elo=1000 tile=1:0
NetGame: turn 2 end ok: Ali hp=3 elo=1049 tile=0:32 | Maya hp=4 elo=1000 tile=3:32 | Sami hp=3 elo=1000 tile=2:0 | Lina hp=3 elo=1000 tile=1:0
NetGame: turn 3 end ok: Ali hp=3 elo=1049 tile=0:32 | Maya hp=4 elo=1000 tile=3:32 | Sami hp=2 elo=988 tile=2:14 | Lina hp=3 elo=1000 tile=1:0
NetGame: turn 4 end ok: Ali hp=3 elo=1049 tile=0:32 | Maya hp=4 elo=1000 tile=3:32 | Sami hp=2 elo=988 tile=2:14 | Lina hp=2 elo=987 tile=1:35
NetGame: turn 5 end ok: Ali hp=3 elo=1049 tile=0:48 | Maya hp=4 elo=1000 tile=3:32 | Sami hp=2 elo=988 tile=2:14 | Lina hp=2 elo=987 tile=1:35
NetGame: turn 6 end ok: Ali hp=3 elo=1049 tile=0:48 | Maya hp=4 elo=1049 tile=3:67 | Sami hp=2 elo=988 tile=2:14 | Lina hp=2 elo=987 tile=1:35
NetGame: turn 7 end ok: Ali hp=3 elo=1049 tile=0:48 | Maya hp=4 elo=1049 tile=3:67 | Sami hp=2 elo=988 tile=2:52 | Lina hp=2 elo=987 tile=1:35
NetGame: turn 8 end ok: Ali hp=3 elo=1049 tile=0:48 | Maya hp=4 elo=1049 tile=3:67 | Sami hp=2 elo=988 tile=2:52 | Lina hp=2 elo=987 tile=1:65
```

## Relay protocol

`node Server/test-relay.js wss://volcano-rush-relay.volcano-rush-relay.workers.dev`

```
Relay tests on wss://volcano-rush-relay.volcano-rush-relay.workers.dev
  ok   create room TUYM1K
  ok   join room
  ok   same character refused, Bob got Witch
  ok   duplicate name renamed
  ok   player with another game content refused
  ok   unknown room refused
  ok   create on a used code refused
  ok   lobby chat relayed and cleaned (salut les amis 🌋)
  ok   empty chat ignored, long chat cut to 200 characters
  ok   chat limited to 5 messages per 5 s
  ok   chat history sent to a newcomer
  ok   only the host can start
  ok   game started (mode, order, seed)
  ok   new player refused after start
  ok   every player gets the same ordered actions, sender included (1:x 2:x 3:x 4:x 5:x 6:y)
  ok   disconnection seen by the others
  ok   reconnection with token accepted
  ok   missed actions replayed (4,5,6,7)
  ok   chat missed during the disconnection received, no effect on the action numbers
  ok   player shown as connected again
  ok   host migration when the host leaves
  ok   ping / pong
All relay tests passed
```

## Not covered

- Version 4.2 has not been recorded on separate PCs. Earlier versions were played by hand on two PCs.
- The bots did not finish this match. Endings were tested separately with version 4.

## Run them again

The relay tests need Node.js 22 or later. For a local match, use the released game:

```
cd Server
npm install
node server-node.js
Volcano.exe -netserver ws://127.0.0.1:8787 -nethost TEST01 -netplayers 2 -netname Alice -netbot -netprofile a -netchat "hello" -logFile a.log
Volcano.exe -batchmode -nographics -netserver ws://127.0.0.1:8787 -netjoin TEST01 -netname Bob -netchar Witch -netbot -netprofile b -logFile b.log
```

Run each `Volcano.exe` line in its own terminal, from the game folder. The `NetGame: turn N end ok` lines must be the same in both logs, with `desyncs=0`.
