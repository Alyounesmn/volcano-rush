// Volcano Rush online: keeps the games of all the players identical.
//
// How it works (deterministic "action stream"):
//  * Every computer runs the whole game (map, dice, quizzes, side quests...).
//  * The game logic only waits for player inputs at a few places ("input points"): start of a turn,
//    dice, Jester choice, junction arrows, quiz question/answers, side-quest result, cave, end of turn.
//  * Only the computer of the player whose turn it is (the "controller") may answer an input point.
//    Its click is NOT applied at once: it is sent to the relay server, which numbers it and sends it
//    back to everybody (sender included). Every computer applies the actions in the same order,
//    at the same input point (input points are numbered the same way everywhere), so all the games
//    take exactly the same decisions.
//  * Random game decisions (dice, abilities, bonus/trap tiles) use NetGame.Rng, a random generator
//    seeded the same way on all computers at the start of each turn. Quiz questions are picked by the
//    controller and sent in full (each computer remembers different "already seen" questions).
//  * At the end of each turn the controller sends a snapshot (hearts, Elo, position...), used to check
//    that nothing drifted and to correct it if needed.
//  * Disconnections: the host (first connected player) skips the turns of absent players, and finishes
//    the current turn for a player who left in the middle of it ("takeover"). A player who comes back
//    receives the missed actions; after a restart the game replays them quickly ("catch-up").
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

public class NetMember
{
    public int id;
    public string name;
    public string character;
    public long elo;
    public int slot;
    public bool present;
    public string status;
    public bool Live => present && status == "live";
}

public class NetAct
{
    public int seq;
    public int from;
    public JObject d;

    public string K => (string)d["k"];
    public int Ip => d["ip"] != null ? (int)d["ip"] : -1;
    public int N => d["n"] != null ? (int)d["n"] : -1;
    public int I(string key, int def = 0) => d[key] != null ? (int)d[key] : def;
    public float F(string key, float def = 0f) => d[key] != null ? (float)d[key] : def;
    public string S(string key) => (string)d[key];
    public int[] Arr(string key) => d[key] is JArray a ? a.Select(x => (int)x).ToArray() : new int[0];
}

public static class NetGame
{
    // ---- game state shared by all computers ---------------------------------------------
    public static bool Online;                       // an online game is loading or running
    public static int Seed;
    public static List<NetMember> Roster = new List<NetMember>();   // in turn order (= game player index)
    public static int TurnNo;                        // number of started turns (same everywhere)
    public static int TurnPlayer = -1;               // index of the player whose turn it is
    public static bool TurnActive;
    public static int ControllerId = -1;             // network id allowed to play the current turn
    public static System.Random Rng = new System.Random(1);
    public static int CatchupTarget;                 // after a restart: replay quickly up to this action
    public static int ProcessedSeq;
    public static bool TestBot;                      // -netbot: this computer plays its own turns automatically
    public static int Desyncs, ActsApplied, ActsDropped;

    public static List<Player> Players;
    public static StatsController Stats;
    public static Game_logic Logic;

    static NetSession S => NetSession.I;
    static readonly LinkedList<NetAct> queue = new LinkedList<NetAct>();
    static bool gameOverDone;
    static int takeoverSentFor = -1;
    static float controllerAwaySince = -1f;
    static float savedVolume = 1f;
    static bool catchingUpStarted;

    // ---- input points -----------------------------------------------------------------
    class Point
    {
        public int ip;
        public string label;
        public string[] kinds;
        public string[] closing;
        public Action<NetAct> apply;
        public Action auto;        // run at once by the controller (e.g. send the picked question)
        public Action bot;         // run by the controller when it plays for a bot / an absent player
        public float botDelay;
        public float afk;          // a human controller that does nothing for this long gets the bot action
        public bool anyone;        // turn start: not yet a controller
        public float since;
        public bool autoDone, botDone, closedByMe;
        public float awaySince = -1f;
        public int turnPlayer;
    }

    static Point cur;
    public static int Ip;                                    // number of the last opened input point
    public static string CurrentPoint => cur != null ? cur.label : "-";

    public static bool CatchingUp => Online && ProcessedSeq < CatchupTarget;
    public static bool IsController => Online && S != null && ControllerId == S.MyId && ControllerId > 0 && !CatchingUp;
    public static int OwnerId(int playerIndex) => playerIndex >= 0 && playerIndex < Roster.Count ? Roster[playerIndex].id : -1;
    public static string PlayerName(int playerIndex) => playerIndex >= 0 && playerIndex < Roster.Count ? Roster[playerIndex].name : "?";
    public static int MyPlayerIndex => S == null ? -1 : Roster.FindIndex(m => m.id == S.MyId);

    // ---- lifetime ------------------------------------------------------------------------

    public static void Begin(int seed, List<NetMember> roster, int catchupTarget)
    {
        Online = true;
        Seed = seed;
        Roster = roster;
        TurnNo = 0;
        TurnPlayer = -1;
        TurnActive = false;
        ControllerId = -1;
        Rng = new System.Random(seed);
        CatchupTarget = catchupTarget;
        ProcessedSeq = 0;
        Desyncs = ActsApplied = ActsDropped = 0;
        queue.Clear();
        cur = null;
        Ip = 0;
        gameOverDone = false;
        takeoverSentFor = -1;
        controllerAwaySince = -1f;
        Players = null;
        Stats = null;
        Logic = null;
        catchingUpStarted = false;
        if (catchupTarget > 0) StartCatchUp();
        Debug.Log($"NetGame: begin seed={seed} players={string.Join(",", roster.Select(r => r.name + ":" + r.character))} catchup={catchupTarget}");
    }

    public static void End()
    {
        if (!Online) return;
        Debug.Log($"NetGame: end. turns={TurnNo} acts={ActsApplied} dropped={ActsDropped} desyncs={Desyncs}");
        Online = false;
        queue.Clear();
        cur = null;
        if (catchingUpStarted) StopCatchUp();
        Time.timeScale = 1f;
    }

    public static void AttachGame(List<Player> players, StatsController stats, Game_logic logic)
    {
        Players = players;
        Stats = stats;
        Logic = logic;
    }

    public static void Enqueue(NetAct act)
    {
        queue.AddLast(act);
    }

    // Game decisions that must be the same on every computer.
    public static int Range(int min, int max)
    {
        return Online ? Rng.Next(min, max) : UnityEngine.Random.Range(min, max);
    }

    // ---- input points API used by the game scripts -------------------------------------------

    public static void Open(string label, string[] kinds, string[] closing, Action<NetAct> apply,
        Action auto = null, Action bot = null, float botDelay = 2f, float afk = 0f, bool anyone = false)
    {
        if (gameOverDone) return;
        if (cur != null) Debug.LogWarning($"NetGame: point '{label}' opened while '{cur.label}' (ip {cur.ip}) is still open");
        Ip++;
        cur = new Point
        {
            ip = Ip, label = label, kinds = kinds, closing = closing, apply = apply, auto = auto, bot = bot,
            botDelay = botDelay, afk = afk, anyone = anyone, since = Time.realtimeSinceStartup,
        };
    }

    // Sends an input of the local player for the current input point. Returns false if refused.
    public static bool Offer(string kind, JObject data = null)
    {
        if (!Online || cur == null || Array.IndexOf(cur.kinds, kind) < 0) return false;
        if (!cur.anyone && !IsController) return false;
        if (CatchingUp || S == null || !S.Connected) return false;
        bool closing = Array.IndexOf(cur.closing, kind) >= 0;
        if (closing && cur.closedByMe) return false;
        data = data ?? new JObject();
        data["k"] = kind;
        data["ip"] = cur.ip;
        data["n"] = TurnNo;
        S.SendAct(data);
        if (closing) cur.closedByMe = true;
        return true;
    }

    public static JObject Data(string key, int value) => new JObject { [key] = value };

    // Side quests (maze, potions, puzzle): their result ("sq", r = 1 win, 0 lose, 2 skip) is decided by the
    // player whose turn it is and applied on every computer. The others watch the panel.
    public static void OpenSideQuest(string name, Action<int> apply)
    {
        if (!Online) return;
        Open("sidequest:" + name, new[] { "sq" }, new[] { "sq" }, a => apply(a.I("r")),
            bot: () => Offer("sq", Data("r", UnityEngine.Random.Range(0, 2))), botDelay: 5f, afk: 240f);
    }

    // Called by Win / Lose / Skip of a side quest. Online: sends the result and returns true (wait for the echo).
    public static bool SideQuestResult(int r)
    {
        if (!Online) return false;
        Offer("sq", Data("r", r));
        return true;
    }

    // Called at the beginning of each turn by Game_logic (online only).
    public class Wait : CustomYieldInstruction
    {
        public bool Done;
        public bool Skipped;
        public override bool keepWaiting => !Done;
    }

    public static Wait BeginTurn(int playerIndex)
    {
        var w = new Wait();
        Open("turn", new[] { "tb", "ts" }, new[] { "tb", "ts" }, a =>
        {
            TurnNo++;
            TurnPlayer = playerIndex;
            controllerAwaySince = -1f;
            if (a.K == "ts")
            {
                w.Skipped = true;
                TurnActive = false;
                ControllerId = -1;
                NetSession.Toast(PlayerName(playerIndex) + " is away: turn skipped");
            }
            else
            {
                ControllerId = a.from;
                TurnActive = true;
                Rng = new System.Random(unchecked(Seed * 31 + TurnNo * 7919));
            }
            Debug.Log($"NetGame: turn {TurnNo} {(w.Skipped ? "skipped" : "begins")} for {PlayerName(playerIndex)} (controller {ControllerId})");
            w.Done = true;
        }, anyone: true);
        if (cur != null) cur.turnPlayer = playerIndex;
        return w;
    }

    // Called at the end of each turn by Game_logic (online only): snapshot check.
    public static Wait EndTurn()
    {
        var w = new Wait();
        Open("turnend", new[] { "te" }, new[] { "te" }, a =>
        {
            ApplySnapshot(a);
            TurnActive = false;
            ControllerId = -1;
            w.Done = true;
        }, auto: () => Offer("te", Snapshot()));
        return w;
    }

    // The game timer of Rush / Nightmare is over (every computer may ask; the first one counts).
    public static void RequestGameOver()
    {
        if (!Online || gameOverDone || S == null || !S.Connected || CatchingUp) return;
        S.SendAct(new JObject { ["k"] = "go", ["n"] = TurnNo });
    }

    // ---- per-frame work (called by NetSession.Update) -------------------------------------

    public static void Tick()
    {
        if (!Online) return;
        Pump();
        if (!Online || S == null || !S.Connected || CatchingUp) return;
        float now = Time.realtimeSinceStartup;

        // Start of a turn: the owner starts it; the host skips it if the owner is away.
        if (cur != null && cur.anyone && !cur.closedByMe)
        {
            int owner = OwnerId(cur.turnPlayer);
            if (owner == S.MyId)
            {
                Offer("tb", Data("p", cur.turnPlayer));
            }
            else if (S.IsHost)
            {
                NetMember m = S.Member(owner);
                bool away = m == null || !m.Live;
                if (!away) cur.awaySince = -1f;
                else if (cur.awaySince < 0f) cur.awaySince = now;
                else if (now - cur.awaySince > 2f) Offer("ts", Data("p", cur.turnPlayer));
            }
        }

        // Controller: automatic answers, bots and idle players.
        if (cur != null && !cur.anyone && IsController)
        {
            if (cur.auto != null && !cur.autoDone)
            {
                cur.autoDone = true;
                cur.auto();
            }
            if (cur != null && cur.bot != null && !cur.botDone)
            {
                bool botMode = TestBot || OwnerId(TurnPlayer) != S.MyId;
                float wait = botMode ? cur.botDelay : cur.afk;
                if (wait > 0f && now - cur.since > wait)
                {
                    cur.botDone = true;
                    Debug.Log($"NetGame: {(botMode ? "bot" : "idle player")} answers point '{cur.label}'");
                    cur.bot();
                }
            }
        }

        // Host: the controller left in the middle of a turn -> the host finishes it.
        if (TurnActive && S.IsHost && ControllerId != S.MyId && takeoverSentFor != TurnNo)
        {
            NetMember m = S.Member(ControllerId);
            bool away = m == null || !m.Live;
            if (!away) controllerAwaySince = -1f;
            else if (controllerAwaySince < 0f) controllerAwaySince = now;
            else if (now - controllerAwaySince > 3f)
            {
                takeoverSentFor = TurnNo;
                S.SendAct(new JObject { ["k"] = "to", ["n"] = TurnNo });
            }
        }
    }

    // Called when the connection is back: inputs that may have been lost can be sent again.
    public static void OnReconnected()
    {
        if (cur == null) return;
        cur.autoDone = false;
        cur.botDone = false;
        cur.closedByMe = false;
        cur.since = Time.realtimeSinceStartup;
    }

    static void Pump()
    {
        int guard = 0;
        while (Online && queue.Count > 0 && guard++ < 500)
        {
            NetAct a = queue.First.Value;
            string k = a.K;
            if (k == "to")
            {
                queue.RemoveFirst();
                Processed(a);
                if (TurnActive && a.N == TurnNo && a.from != ControllerId)
                {
                    Debug.Log($"NetGame: takeover of turn {TurnNo} by {a.from} (controller {ControllerId} left)");
                    ControllerId = a.from;
                    NetSession.Toast(S.MemberName(a.from) + " finishes the turn of " + PlayerName(TurnPlayer));
                    if (cur != null)
                    {
                        cur.autoDone = cur.botDone = cur.closedByMe = false;
                        cur.since = Time.realtimeSinceStartup;
                    }
                }
                continue;
            }
            if (k == "go")
            {
                queue.RemoveFirst();
                Processed(a);
                if (!gameOverDone && Logic != null)
                {
                    gameOverDone = true;
                    cur = null;                    // the game is over: no more inputs
                    Debug.Log("NetGame: game over (timer)");
                    Logic.DeathSceneTry();
                }
                continue;
            }
            int ip = a.Ip;
            if (gameOverDone)
            {
                Drop(a, "game over");
                continue;
            }
            if (ip < Ip || (ip == Ip && cur == null))
            {
                Drop(a, "old input point");
                continue;
            }
            if (cur == null || ip > Ip) break;            // this computer has not reached that point yet
            if (Array.IndexOf(cur.kinds, k) < 0)
            {
                Drop(a, "not expected at '" + cur.label + "'");
                continue;
            }
            if (!cur.anyone && a.from != ControllerId)
            {
                Drop(a, "not from the controller");
                continue;
            }
            queue.RemoveFirst();
            Processed(a);
            ActsApplied++;
            Point p = cur;
            if (Array.IndexOf(p.closing, k) >= 0) cur = null;
            try
            {
                p.apply(a);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }
    }

    static void Drop(NetAct a, string why)
    {
        queue.RemoveFirst();
        Processed(a);
        ActsDropped++;
        Debug.Log($"NetGame: dropped act {a.seq} '{a.K}' ip={a.Ip} (local ip {Ip}): {why}");
    }

    static void Processed(NetAct a)
    {
        bool wasCatching = CatchingUp;
        ProcessedSeq = Mathf.Max(ProcessedSeq, a.seq);
        if (wasCatching && !CatchingUp) StopCatchUp();
    }

    static void StartCatchUp()
    {
        catchingUpStarted = true;
        savedVolume = AudioListener.volume;
        AudioListener.volume = 0f;
        Time.timeScale = 10f;
        Debug.Log("NetGame: catching up to action " + CatchupTarget);
    }

    static void StopCatchUp()
    {
        if (!catchingUpStarted) return;
        catchingUpStarted = false;
        Time.timeScale = 1f;
        AudioListener.volume = savedVolume;
        Debug.Log("NetGame: caught up at action " + ProcessedSeq);
        NetSession.Toast("You are back in the game");
        if (S != null) S.SendStatus("live");
    }

    // ---- end-of-turn snapshot -----------------------------------------------------------

    static JObject Snapshot()
    {
        var arr = new JArray();
        if (Players != null)
        {
            foreach (Player p in Players)
            {
                arr.Add(new JArray(p.Health, p.Elo, p.currentKnot.Spline, p.currentKnot.Knot, p.abilityCooldown, p.win ? 1 : 0));
            }
        }
        return new JObject { ["s"] = arr };
    }

    static void ApplySnapshot(NetAct a)
    {
        if (Players == null || !(a.d["s"] is JArray arr)) return;
        for (int i = 0; i < Players.Count && i < arr.Count; i++)
        {
            Player p = Players[i];
            var s = (JArray)arr[i];
            int health = (int)s[0];
            long elo = (long)s[1];
            int spline = (int)s[2], knot = (int)s[3], cooldown = (int)s[4];
            bool win = (int)s[5] == 1;
            var diffs = new List<string>();
            if (p.Health != health)
            {
                diffs.Add($"hp {p.Health}->{health}");
                int guard = 10;
                while (p.Health < health && guard-- > 0) Stats.AddHeart(i);
                while (p.Health > health && guard-- > 0) Stats.RemoveHeart(i);
            }
            if (p.Elo != elo) { diffs.Add($"elo {p.Elo}->{elo}"); p.Elo = elo; }
            if (p.currentKnot.Spline != spline || p.currentKnot.Knot != knot)
            {
                diffs.Add($"tile {p.currentKnot.Spline}:{p.currentKnot.Knot}->{spline}:{knot}");
                p.NetTeleport(spline, knot);
            }
            if (p.abilityCooldown != cooldown)
            {
                diffs.Add($"cooldown {p.abilityCooldown}->{cooldown}");
                p.abilityCooldown = cooldown;
            }
            if (p.win != win) { diffs.Add("win"); p.win = win; }
            if (diffs.Count > 0)
            {
                Desyncs++;
                Debug.LogWarning($"NetGame: DESYNC corrected for {p.Name}: {string.Join(", ", diffs)}");
            }
        }
        Debug.Log($"NetGame: turn {TurnNo} end ok: " + string.Join(" | ", Players.Select(p => $"{p.Name} hp={p.Health} elo={p.Elo} tile={p.currentKnot.Spline}:{p.currentKnot.Knot}")));
    }

    // ---- quiz questions ---------------------------------------------------------------------

    public static JObject QuestionToJson(Question q)
    {
        return new JObject
        {
            ["nm"] = q.name,
            ["s"] = q.Info,
            ["a"] = new JArray(q.Answers.Select(x => x.Info)),
            ["c"] = new JArray(q.GetCorrectAnswers()),
            ["df"] = q.Difficulty,
            ["tm"] = q.UseTimer ? q.Timer : 0,
            ["mt"] = q.GetAnswerType == Question.AnswerType.Multi ? 1 : 0,
        };
    }

    public static Question QuestionFromAct(NetAct a)
    {
        string[] answers = a.d["a"] is JArray arr ? arr.Select(x => (string)x).ToArray() : new string[0];
        return Question.FromNet(a.S("nm") ?? "net", a.S("s") ?? "", answers, a.Arr("c"), a.I("df"), a.I("tm"), a.I("mt") == 1);
    }
}
