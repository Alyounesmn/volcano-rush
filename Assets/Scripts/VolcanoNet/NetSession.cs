// Volcano Rush online: connection to the relay server, room (lobby) state, reconnection and game start.
// One NetSession object lives for the whole program (DontDestroyOnLoad).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

public class NetSession : MonoBehaviour
{
    public static NetSession I;

    // Add 1 whenever the question bank (or anything picked by the shared random numbers) changes:
    // the relay refuses a player whose content is not the one of the room. 1 = v4.1 and older, 2 = v4.2.
    const int ContentVersion = 2;

    public enum Phase { Offline, Connecting, Lobby, InGame }

    public Phase phase = Phase.Offline;
    public string ServerUrl = "";
    public string Code = "";
    public string Token = "";
    public int MyId;
    public int HostId;
    public int Mode;
    public bool Started;
    public int LastSeq;                 // last action received from the server
    public int PingMs = -1;
    public string Error = "";           // last error, shown by the lobby
    public readonly List<NetMember> Members = new List<NetMember>();

    // Local player (chosen in the lobby).
    public string MyName = "Player";
    public string MyChar = "Knight";
    public long MyElo = 1000;
    public string ProfileKey;           // name in Players.json, or null for a guest (Elo not saved)

    public bool Connected => sock != null && sock.State == NetSocket.Status.Open && welcomed;
    public bool Reconnecting => phase != Phase.Offline && !Connected && !leaving;
    public bool IsHost => MyId != 0 && MyId == HostId;

    NetSocket sock;
    bool welcomed, helloSent, leaving, create;
    string wantedCode;
    float nextPing, reconnectAt, lostSince = -1f;
    int pingSentAt;

    static string toast = "";
    static float toastUntil;

    public static string ToastText => Time.realtimeSinceStartup < toastUntil ? toast : null;

    public static void Toast(string text)
    {
        toast = text;
        toastUntil = Time.realtimeSinceStartup + 4f;
        Debug.Log("NetSession: " + text);
    }

    // -netprofile <tag>: several game windows on the same PC keep separate saved sessions (tests).
    public static string InstanceTag
    {
        get
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-netprofile");
            return i >= 0 && i + 1 < args.Length ? "." + args[i + 1] : "";
        }
    }

    public static NetSession Ensure()
    {
        if (I == null)
        {
            var go = new GameObject("NetSession");
            DontDestroyOnLoad(go);
            I = go.AddComponent<NetSession>();
            go.AddComponent<NetHud>();
            go.AddComponent<NetChat>();
        }
        return I;
    }

    // ---- server address --------------------------------------------------------------------

    // The free relay deployed on Cloudflare Workers (see ONLINE.md).
    public const string DefaultServer = "wss://volcano-rush-relay.volcano-rush-relay.workers.dev";

    // Order: command line (-netserver), address typed by the player (PlayerPrefs),
    // StreamingAssets/online_server.txt, then the default Cloudflare relay.
    public static string ConfiguredServer()
    {
        string[] args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, "-netserver");
        if (i >= 0 && i + 1 < args.Length) return args[i + 1];
        string saved = PlayerPrefs.GetString("VolcanoNet.UserServer", "");
        if (!string.IsNullOrWhiteSpace(saved)) return saved;
        return FileServer();
    }

    // Address written in StreamingAssets/online_server.txt (or the default relay).
    public static string FileServer()
    {
        try
        {
            string file = Path.Combine(Application.streamingAssetsPath, "online_server.txt");
            if (File.Exists(file))
            {
                string line = File.ReadAllLines(file).Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0 && !l.StartsWith("#"));
                if (!string.IsNullOrEmpty(line)) return line;
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("NetSession: cannot read online_server.txt: " + e.Message);
        }
        return DefaultServer;
    }

    static string NormalizeServer(string url)
    {
        url = (url ?? "").Trim().TrimEnd('/');
        if (url.StartsWith("https://")) url = "wss://" + url.Substring(8);
        else if (url.StartsWith("http://")) url = "ws://" + url.Substring(7);
        else if (!url.StartsWith("ws://") && !url.StartsWith("wss://")) url = (url.StartsWith("127.") || url.StartsWith("localhost") || url.StartsWith("192.168.") ? "ws://" : "wss://") + url;
        return url;
    }

    // ---- lobby actions -----------------------------------------------------------------------

    public void CreateRoom(string server, string wantedRoomCode = null)
    {
        StartConnection(server, true, wantedRoomCode, null);
    }

    public void JoinRoom(string server, string code)
    {
        StartConnection(server, false, code.Trim().ToUpperInvariant(), null);
    }

    public void ResumeSaved()
    {
        SavedSession s = LoadSaved();
        if (s == null) return;
        MyName = s.name;
        MyChar = s.character;
        MyElo = s.elo;
        ProfileKey = s.profile;
        StartConnection(s.server, false, s.code, s.token);
    }

    void StartConnection(string server, bool createRoom, string code, string token)
    {
        CloseSocket();
        ServerUrl = NormalizeServer(server);
        create = createRoom;
        wantedCode = code;
        Code = createRoom ? "" : code;
        Token = token ?? "";
        LastSeq = 0;
        MyId = 0;
        HostId = 0;
        Started = false;
        Members.Clear();
        NetChat.Clear();
        Error = "";
        leaving = false;
        phase = Phase.Connecting;
        Connect();
    }

    void Connect()
    {
        string url = create
            ? ServerUrl + "/create" + (string.IsNullOrEmpty(wantedCode) ? "" : "?code=" + Uri.EscapeDataString(wantedCode))
            : ServerUrl + "/room/" + Uri.EscapeDataString(Code);
        Debug.Log("NetSession: connecting to " + url);
        welcomed = false;
        helloSent = false;
        sock = new NetSocket(url);
    }

    void CloseSocket()
    {
        if (sock != null) sock.Close();
        sock = null;
        welcomed = false;
    }

    public void SetCharacter(string character)
    {
        MyChar = character;
        Send(new JObject { ["t"] = "setchar", ["char"] = character });
    }

    public void SetMode(int mode)
    {
        Send(new JObject { ["t"] = "setmode", ["mode"] = mode });
    }

    public void StartRoomGame()
    {
        Send(new JObject { ["t"] = "start" });
    }

    public void SendStatus(string status)
    {
        Send(new JObject { ["t"] = "status", ["s"] = status });
    }

    public void SendAct(JObject d)
    {
        Send(new JObject { ["t"] = "act", ["d"] = d });
    }

    // Chat of the room. It does not go through the game actions, so it cannot desync a game.
    public void SendChat(string text)
    {
        Send(new JObject { ["t"] = "chat", ["text"] = text });
    }

    // Leaves the room (lobby or game). The saved session is forgotten: this is a real exit.
    public void Leave()
    {
        if (phase == Phase.Offline) return;
        leaving = true;
        CloseGracefully();
        ClearSaved();
        bool wasInGame = phase == Phase.InGame;
        phase = Phase.Offline;
        Members.Clear();
        NetGame.End();
        if (wasInGame)
        {
            GameManager gm = FindObjectsByType<GameManager>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
            if (gm != null) gm.AbortToMenu();
            else SceneManager.LoadScene("Main Menu");
        }
    }

    // The game is over (victory or volcano): leave the room, the profiles are already saved.
    public void GameFinished()
    {
        if (phase == Phase.Offline) return;
        leaving = true;
        CloseGracefully();
        ClearSaved();
        phase = Phase.Offline;
        Members.Clear();
        NetGame.End();
    }

    // Says goodbye to the server, then closes this socket a bit later (a new one may be opened meanwhile).
    void CloseGracefully()
    {
        NetSocket old = sock;
        if (old != null && old.State == NetSocket.Status.Open) old.Send(new JObject { ["t"] = "leave" }.ToString(Formatting.None));
        sock = null;
        welcomed = false;
        if (old != null) StartCoroutine(CloseLater(old));
    }

    System.Collections.IEnumerator CloseLater(NetSocket old)
    {
        yield return new WaitForSecondsRealtime(0.5f);
        old.Close();
    }

    void Send(JObject o)
    {
        if (sock != null && sock.State == NetSocket.Status.Open) sock.Send(o.ToString(Formatting.None));
    }

    public NetMember Member(int id) => Members.FirstOrDefault(m => m.id == id);
    public string MemberName(int id) => Member(id)?.name ?? ("#" + id);

    // ---- main loop ------------------------------------------------------------------------------

    void Update()
    {
        if (sock != null)
        {
            if (sock.State == NetSocket.Status.Open && !helloSent)
            {
                helloSent = true;
                Send(new JObject
                {
                    ["t"] = "hello", ["v"] = 1, ["name"] = MyName, ["char"] = MyChar, ["elo"] = MyElo,
                    ["token"] = Token, ["lastSeq"] = LastSeq, ["content"] = ContentVersion,
                });
            }
            int n = 0;
            while (n++ < 400 && sock != null && sock.Inbox.TryDequeue(out string text))
            {
                try
                {
                    Handle(JObject.Parse(text));
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            }
        }

        if (Connected && Time.realtimeSinceStartup >= nextPing)
        {
            nextPing = Time.realtimeSinceStartup + 4f;
            pingSentAt = Environment.TickCount;
            Send(new JObject { ["t"] = "ping", ["time"] = pingSentAt });
        }

        // Connection lost: try again every 2 s (the game keeps waiting, nothing is lost).
        if (phase != Phase.Offline && !leaving && (sock == null || sock.State == NetSocket.Status.Closed))
        {
            if (lostSince < 0f)
            {
                lostSince = Time.realtimeSinceStartup;
                reconnectAt = Time.realtimeSinceStartup + 1f;
                Debug.LogWarning("NetSession: connection lost: " + (sock != null ? sock.CloseReason : "-"));
            }
            if (phase == Phase.Connecting && !welcomed && string.IsNullOrEmpty(Token))
            {
                // First connection failed: report it to the lobby.
                Error = "Cannot reach the server " + ServerUrl + (sock != null && !string.IsNullOrEmpty(sock.CloseReason) ? " (" + sock.CloseReason + ")" : "");
                phase = Phase.Offline;
                CloseSocket();
                lostSince = -1f;
            }
            else if (Time.realtimeSinceStartup >= reconnectAt)
            {
                reconnectAt = Time.realtimeSinceStartup + 2f;
                create = false;
                Connect();
            }
        }
        else if (Connected)
        {
            lostSince = -1f;
        }

        if (phase == Phase.InGame) NetGame.Tick();
    }

    public float LostFor => lostSince < 0f ? 0f : Time.realtimeSinceStartup - lostSince;

    void Handle(JObject m)
    {
        string t = (string)m["t"];
        switch (t)
        {
        case "welcome":
            {
                bool reconnect = !string.IsNullOrEmpty(Token) && Code == (string)m["code"];
                welcomed = true;
                MyId = (int)m["you"];
                Token = (string)m["token"];
                Code = (string)m["code"];
                ReadRoom((JObject)m["room"]);
                SaveSession();
                bool started = (bool)m["started"];
                Debug.Log($"NetSession: welcome in room {Code} as #{MyId} (started={started}, reconnect={reconnect})");
                if (started)
                {
                    if (phase == Phase.InGame)
                    {
                        // Short connection loss: the missed actions follow this message.
                        NetGame.OnReconnected();
                        if (!NetGame.CatchingUp) SendStatus("live");
                        Toast("Connection back");
                    }
                    else
                    {
                        // The game was restarted: load the game and replay every action quickly.
                        StartGame((int)m["seed"], (int)m["mode"], ((JArray)m["order"]).Select(x => (int)x).ToList(), (int)m["seq"]);
                    }
                }
                else
                {
                    phase = Phase.Lobby;
                }
                break;
            }
        case "room":
            ReadRoom(m);
            break;
        case "start":
            ReadRoom(new JObject { ["players"] = m["players"], ["hostId"] = HostId, ["mode"] = m["mode"], ["started"] = true });
            StartGame((int)m["seed"], (int)m["mode"], ((JArray)m["order"]).Select(x => (int)x).ToList(), 0);
            break;
        case "act":
            {
                int seq = (int)m["seq"];
                if (seq <= LastSeq) break;           // already received before a reconnection
                LastSeq = seq;
                if (phase == Phase.InGame) NetGame.Enqueue(new NetAct { seq = seq, from = (int)m["from"], d = (JObject)m["d"] });
                break;
            }
        case "chat":
            NetChat.Receive(m, true);
            break;
        case "chatlog":
            foreach (JObject line in (JArray)m["items"]) NetChat.Receive(line, false);
            break;
        case "pong":
            PingMs = Environment.TickCount - (int)m["time"];
            break;
        case "error":
            {
                string code = (string)m["code"];
                string text = (string)m["text"] ?? ErrorText(code);
                if (m["fatal"] != null && (bool)m["fatal"])
                {
                    Error = text;
                    Debug.LogWarning("NetSession: refused by the server: " + code);
                    if (code == "notfound" && phase == Phase.InGame) ClearSaved();
                    if (code == "notfound" || code == "started" || code == "full" || code == "version" || code == "exists")
                    {
                        bool inGame = phase == Phase.InGame;
                        leaving = true;
                        if (code != "exists") ClearSaved();
                        CloseSocket();
                        phase = Phase.Offline;
                        if (inGame) { NetGame.End(); FindObjectsByType<GameManager>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault()?.AbortToMenu(); }
                        if (code == "exists" && create) { leaving = false; CreateRoom(ServerUrl); }   // random code collision: try another
                    }
                }
                else
                {
                    Toast(text);
                }
                break;
            }
        }
    }

    static string ErrorText(string code)
    {
        switch (code)
        {
        case "char_taken": return "This character is already taken";
        case "need_two": return "At least 2 players are needed";
        case "chat_fast": return "Chat: not so fast!";
        case "unknown_type": return "This server is too old for the chat";
        default: return "Server: " + code;
        }
    }

    void ReadRoom(JObject r)
    {
        if (r == null) return;
        var old = Members.ToDictionary(x => x.id, x => x.present);
        if (r["hostId"] != null) HostId = (int)r["hostId"];
        if (r["mode"] != null) Mode = (int)r["mode"];
        if (r["started"] != null) Started = (bool)r["started"];
        if (r["players"] is JArray arr)
        {
            Members.Clear();
            foreach (JObject p in arr)
            {
                Members.Add(new NetMember
                {
                    id = (int)p["id"], name = (string)p["name"], character = (string)p["char"], elo = (long)p["elo"],
                    slot = (int)p["slot"], present = (bool)p["present"], status = (string)p["status"],
                });
            }
        }
        foreach (NetMember x in Members)
        {
            if (x.id == MyId) { MyChar = x.character; MyName = x.name; }
            if (old.TryGetValue(x.id, out bool was) && was != x.present && x.id != MyId)
                Toast(x.name + (x.present ? " is back" : " lost the connection"));
        }
        if (phase == Phase.InGame)
        {
            // Keep the roster of the running game up to date (presence / status).
            foreach (NetMember g in NetGame.Roster)
            {
                NetMember x = Member(g.id);
                if (x != null) { g.present = x.present; g.status = x.status; }
            }
        }
    }

    // ---- start of the game -------------------------------------------------------------------

    void StartGame(int seed, int mode, List<int> order, int catchupTarget)
    {
        if (phase == Phase.InGame) return;
        var roster = order.Select(id => Member(id)).Where(x => x != null).ToList();
        if (roster.Count != order.Count)
        {
            Debug.LogError("NetSession: roster incomplete, cannot start");
            return;
        }
        phase = Phase.InGame;
        Started = true;
        Mode = mode;
        SaveSession();
        NetGame.Begin(seed, roster.Select(x => new NetMember
        {
            id = x.id, name = x.name, character = x.character, elo = x.elo, slot = x.slot, present = x.present, status = x.status,
        }).ToList(), catchupTarget);

        GameManager gm = FindObjectsByType<GameManager>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
        if (gm == null)
        {
            Debug.LogError("NetSession: no GameManager (the game must start from the main menu)");
            return;
        }
        gm.resetPlayers();
        for (int i = 0; i < 4; i++) StartGameScenario.ready[i] = false;
        for (int i = 0; i < roster.Count; i++)
        {
            CharacterType c = Enum.TryParse(roster[i].character, out CharacterType ct) ? ct : CharacterType.Knight;
            long elo = roster[i].elo;   // same value on every computer (the quiz level depends on it)
            GameManager.addPlayer(new MenuPlayer(roster[i].name, c, elo), i);
            StartGameScenario.ready[i] = true;
        }
        GameManager.gameMode = (GameMode)Mathf.Clamp(mode, 0, 2);
        OnlineLobbyUI.HideAll();
        Debug.Log($"NetSession: starting online game, mode {GameManager.gameMode}, {roster.Count} players");
        gm.StartGame();
    }

    // ---- saved session (to come back after a crash / restart) ------------------------------------

    public class SavedSession
    {
        public string server, code, token, name, character, profile;
        public long elo;
        public bool started;
    }

    void SaveSession()
    {
        var s = new SavedSession { server = ServerUrl, code = Code, token = Token, name = MyName, character = MyChar, profile = ProfileKey, elo = MyElo, started = Started };
        PlayerPrefs.SetString("VolcanoNet.Session" + InstanceTag, JsonConvert.SerializeObject(s));
        PlayerPrefs.Save();
    }

    public static SavedSession LoadSaved()
    {
        string json = PlayerPrefs.GetString("VolcanoNet.Session" + InstanceTag, "");
        if (string.IsNullOrEmpty(json)) return null;
        try
        {
            SavedSession s = JsonConvert.DeserializeObject<SavedSession>(json);
            return s != null && s.started && !string.IsNullOrEmpty(s.token) ? s : null;
        }
        catch
        {
            return null;
        }
    }

    public static void ClearSaved()
    {
        PlayerPrefs.DeleteKey("VolcanoNet.Session" + InstanceTag);
        PlayerPrefs.Save();
    }

    void OnApplicationQuit()
    {
        if (sock != null) sock.Close();
    }
}
