// Volcano Rush online: the menus.
//  * "PLAY" on the main menu now asks: Local multiplayer (same PC, unchanged) or Online multiplayer.
//  * Online: choose a name (or a local profile with its password, then the Elo is saved), a character,
//    then create a room (you get a code to share) or join one with a code.
//  * Room: code, players and their characters, game mode (host), "Start" (host, 2 to 4 players).
//  * If the game was closed during an online game, "Resume game XXXX" brings you back in it.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class OnlineLobbyUI : MonoBehaviour
{
    enum Screen_ { Hidden, Choice, Setup, Room }

    static OnlineLobbyUI instance;
    Screen_ screen = Screen_.Hidden;
    Button.ButtonClickedEvent originalPlay;

    string server, playerName, password = "", joinCode = "", character = "Knight";
    Dictionary<string, PlayerAccount> profiles = new Dictionary<string, PlayerAccount>();
    string profileMessage = "";

    static readonly string[] Characters = { "Knight", "Witch", "Jester", "Werewolf" };
    static readonly string[] ModeNames = { "Classic", "Rush", "Nightmare" };
    static readonly string[] ModeHelp = { "no time limit", "timer: 13.5 min per player", "timer, no abilities" };

    GUIStyle panel, label, small, title, big, button, selected, field, error;
    Texture2D bg, bgDark, accent, accentDark;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        NetSession.Ensure();
        SceneManager.sceneLoaded += (scene, mode) => OnScene(scene);
        OnScene(SceneManager.GetActiveScene());
        NetAutoStart.Init();
    }

    static void OnScene(Scene scene)
    {
        if (scene.name != "Main Menu") return;
        if (instance == null)
        {
            var go = new GameObject("OnlineLobbyUI");
            instance = go.AddComponent<OnlineLobbyUI>();   // lives in the menu scene only
        }
        instance.HookPlayButton();
    }

    public static void HideAll()
    {
        if (instance != null) instance.screen = Screen_.Hidden;
    }

    public static void ShowChoice()
    {
        if (instance != null) instance.screen = Screen_.Choice;
    }

    public static void ShowSetup()
    {
        if (instance != null) instance.OpenSetup();
    }

    // The PLAY button keeps its old behaviour for local games, behind a small choice.
    void HookPlayButton()
    {
        if (Environment.GetCommandLineArgs().Contains("-testplay")) return;   // automatic local tests click PLAY directly
        Button play = FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(b => b.name == "Play");
        if (play == null)
        {
            Debug.LogWarning("OnlineLobbyUI: no Play button found");
            return;
        }
        originalPlay = play.onClick;
        play.onClick = new Button.ButtonClickedEvent();
        play.onClick.AddListener(() => screen = Screen_.Choice);
        Debug.Log("OnlineLobbyUI: Play button hooked (Local / Online choice)");
    }

    void OpenSetup()
    {
        server = NetSession.ConfiguredServer();
        playerName = PlayerPrefs.GetString("VolcanoNet.Name", "");
        character = PlayerPrefs.GetString("VolcanoNet.Char", "Knight");
        LoadProfiles();
        screen = Screen_.Setup;
    }

    void LoadProfiles()
    {
        profiles = new Dictionary<string, PlayerAccount>();
        try
        {
            string path = Path.Combine(Directory.GetCurrentDirectory(), "Players.json");
            if (File.Exists(path))
                profiles = JsonConvert.DeserializeObject<Dictionary<string, PlayerAccount>>(File.ReadAllText(path)) ?? profiles;
        }
        catch (Exception e)
        {
            Debug.LogWarning("OnlineLobbyUI: cannot read Players.json: " + e.Message);
        }
    }

    // Fills NetSession with the local player. Returns false (and a message) if something is missing.
    bool PrepareLocalPlayer()
    {
        NetSession s = NetSession.I;
        string n = (playerName ?? "").Trim();
        if (n.Length == 0) { profileMessage = "Type your name first."; return false; }
        if (profiles.TryGetValue(n, out PlayerAccount acc))
        {
            if (acc.password != password) { profileMessage = "Wrong password for the profile \"" + n + "\"."; return false; }
            s.ProfileKey = n;
            s.MyElo = acc.elo;
        }
        else
        {
            s.ProfileKey = null;
            s.MyElo = 1000;
        }
        s.MyName = n;
        s.MyChar = character;
        // Remember the server only if the player typed another one than the default.
        if (string.IsNullOrWhiteSpace(server) || server.Trim() == NetSession.FileServer())
        {
            PlayerPrefs.DeleteKey("VolcanoNet.UserServer");
            server = NetSession.FileServer();
        }
        else
        {
            PlayerPrefs.SetString("VolcanoNet.UserServer", server.Trim());
        }
        PlayerPrefs.SetString("VolcanoNet.Name", n);
        PlayerPrefs.SetString("VolcanoNet.Char", character);
        PlayerPrefs.Save();
        profileMessage = "";
        return true;
    }

    void Update()
    {
        NetSession s = NetSession.I;
        if (s == null) return;
        if (s.phase == NetSession.Phase.Lobby && screen != Screen_.Room) screen = Screen_.Room;
        if (s.phase == NetSession.Phase.Offline && screen == Screen_.Room) screen = Screen_.Setup;
        if (screen != Screen_.Hidden && Input.GetKeyDown(KeyCode.Escape) && s.phase == NetSession.Phase.Offline) screen = Screen_.Hidden;
    }

    // ---- drawing ---------------------------------------------------------------------------------

    static Texture2D Tex(Color c)
    {
        var t = new Texture2D(1, 1);
        t.SetPixel(0, 0, c);
        t.Apply();
        t.hideFlags = HideFlags.HideAndDontSave;
        return t;
    }

    int styledHeight;

    void Styles()
    {
        if (panel != null && styledHeight == Screen.height) return;
        styledHeight = Screen.height;
        bg = bg ?? Tex(new Color(0.16f, 0.08f, 0.04f, 0.96f));
        bgDark = bgDark ?? Tex(new Color(0.09f, 0.04f, 0.02f, 1f));
        accent = accent ?? Tex(new Color(0.96f, 0.47f, 0.08f, 1f));
        accentDark = accentDark ?? Tex(new Color(0.55f, 0.22f, 0.05f, 1f));
        int fs = Mathf.Max(14, Screen.height / 48);
        panel = new GUIStyle(GUI.skin.box) { padding = new RectOffset(28, 28, 22, 22) };
        panel.normal.background = bg;
        label = new GUIStyle(GUI.skin.label) { fontSize = fs, richText = true, wordWrap = true };
        label.normal.textColor = Color.white;
        small = new GUIStyle(label) { fontSize = Mathf.Max(12, fs - 4) };
        small.normal.textColor = new Color(1f, 0.85f, 0.72f);
        title = new GUIStyle(label) { fontSize = fs + 10, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        title.normal.textColor = new Color(1f, 0.68f, 0.2f);
        big = new GUIStyle(label) { fontSize = fs + 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        big.normal.textColor = Color.white;
        error = new GUIStyle(small);
        error.normal.textColor = new Color(1f, 0.45f, 0.4f);
        button = new GUIStyle(GUI.skin.button) { fontSize = fs, fontStyle = FontStyle.Bold, fixedHeight = fs * 2.4f, richText = true };
        button.normal.background = bgDark;
        button.hover.background = accentDark;
        button.active.background = accent;
        button.normal.textColor = button.hover.textColor = button.active.textColor = Color.white;
        selected = new GUIStyle(button);
        selected.normal.background = selected.hover.background = accent;
        field = new GUIStyle(GUI.skin.textField) { fontSize = fs, fixedHeight = fs * 2f, padding = new RectOffset(8, 8, 6, 6) };
        field.normal.background = field.focused.background = field.hover.background = bgDark;
        field.normal.textColor = field.focused.textColor = field.hover.textColor = Color.white;
    }

    void OnGUI()
    {
        if (screen == Screen_.Hidden) return;
        Styles();
        GUI.depth = -50;
        GUI.color = new Color(0f, 0f, 0f, 0.55f);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = Color.white;
        float w = Mathf.Min(Screen.width * 0.9f, Mathf.Max(560f, Screen.width * 0.42f));
        float h = Mathf.Min(Screen.height * 0.92f, screen == Screen_.Choice ? Screen.height * 0.5f : Screen.height * 0.88f);
        // In a room, the chat is drawn on the right: both panels are centred together.
        float chatW = screen == Screen_.Room ? Mathf.Min(Screen.width * 0.3f, Screen.width - w - 20f) : 0f;
        float x = (Screen.width - w - chatW) * 0.5f, y = (Screen.height - h) * 0.5f;
        NetChat.LobbyRect = screen == Screen_.Room ? new Rect(x + w + 8f, y, chatW - 8f, h) : Rect.zero;
        GUILayout.BeginArea(new Rect(x, y, w, h), panel);
        switch (screen)
        {
        case Screen_.Choice: DrawChoice(); break;
        case Screen_.Setup: DrawSetup(); break;
        case Screen_.Room: DrawRoom(); break;
        }
        GUILayout.EndArea();
    }

    void DrawChoice()
    {
        GUILayout.Label("How do you want to play?", title);
        GUILayout.Space(16);
        if (GUILayout.Button("LOCAL MULTIPLAYER\n<size=70%>1 to 4 players on this computer</size>", button, GUILayout.Height(button.fixedHeight * 1.6f)))
        {
            screen = Screen_.Hidden;
            originalPlay?.Invoke();
        }
        GUILayout.Space(8);
        if (GUILayout.Button("ONLINE MULTIPLAYER\n<size=70%>2 to 4 players on different computers (Internet)</size>", button, GUILayout.Height(button.fixedHeight * 1.6f)))
            OpenSetup();
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("Back", button)) screen = Screen_.Hidden;
    }

    void DrawSetup()
    {
        NetSession s = NetSession.I;
        GUILayout.Label("Online multiplayer", title);
        GUILayout.Space(8);

        GUILayout.Label("Your name", small);
        playerName = GUILayout.TextField(playerName ?? "", 16, field);
        bool isProfile = profiles.ContainsKey((playerName ?? "").Trim());
        if (isProfile)
        {
            GUILayout.Label("Password of this profile (the Elo will be saved)", small);
            password = GUILayout.PasswordField(password, '*', 32, field);
        }
        else
        {
            GUILayout.Label(profiles.Count > 0 ? "Guest (Elo not saved). Local profiles: " + string.Join(", ", profiles.Keys) : "Guest (Elo not saved)", small);
        }

        GUILayout.Space(6);
        GUILayout.Label("Your character", small);
        GUILayout.BeginHorizontal();
        foreach (string c in Characters)
            if (GUILayout.Button(c, c == character ? selected : button)) character = c;
        GUILayout.EndHorizontal();

        GUILayout.Space(14);
        bool busy = s.phase == NetSession.Phase.Connecting;
        GUI.enabled = !busy;
        if (GUILayout.Button("CREATE A ROOM", button) && PrepareLocalPlayer()) s.CreateRoom(server);
        GUILayout.Space(6);
        GUILayout.BeginHorizontal();
        GUILayout.Label("Room code", label, GUILayout.Width(w(0.22f)));
        joinCode = GUILayout.TextField(joinCode.ToUpperInvariant(), 8, field, GUILayout.Width(w(0.3f)));
        if (GUILayout.Button("JOIN", button) && PrepareLocalPlayer())
        {
            if (joinCode.Trim().Length < 4) profileMessage = "Type the room code given by the host.";
            else s.JoinRoom(server, joinCode);
        }
        GUILayout.EndHorizontal();

        NetSession.SavedSession saved = NetSession.LoadSaved();
        if (saved != null)
        {
            GUILayout.Space(6);
            if (GUILayout.Button($"RESUME GAME {saved.code} ({saved.name})", button)) s.ResumeSaved();
        }
        GUI.enabled = true;

        if (busy)
        {
            GUILayout.Label(s.LostFor > 0 ? $"Connecting... ({s.LostFor:F0} s)" : "Connecting...", label);
            if (GUILayout.Button("Cancel", button)) s.Leave();
        }
        if (!string.IsNullOrEmpty(profileMessage)) GUILayout.Label(profileMessage, error);
        if (!string.IsNullOrEmpty(s.Error)) GUILayout.Label(s.Error, error);

        GUILayout.FlexibleSpace();
        GUILayout.Label("Server", small);
        server = GUILayout.TextField(server ?? "", 200, field);
        GUILayout.BeginHorizontal();
        GUILayout.Label("Default: StreamingAssets/online_server.txt (free Cloudflare relay). See ONLINE.md.", small);
        if (GUILayout.Button("Reset", button, GUILayout.Width(w(0.16f)))) server = NetSession.FileServer();
        GUILayout.EndHorizontal();
        GUILayout.Space(6);
        if (GUILayout.Button("Back", button)) screen = Screen_.Choice;
    }

    float w(float part) => Mathf.Min(Screen.width * 0.9f, Mathf.Max(560f, Screen.width * 0.42f)) * part;

    void DrawRoom()
    {
        NetSession s = NetSession.I;
        GUILayout.Label("Room code", title);
        GUILayout.BeginHorizontal();
        GUILayout.FlexibleSpace();
        GUILayout.Label(s.Code, big);
        if (GUILayout.Button("Copy", button, GUILayout.Width(w(0.18f)))) { GUIUtility.systemCopyBuffer = s.Code; NetSession.Toast("Code copied"); }
        GUILayout.FlexibleSpace();
        GUILayout.EndHorizontal();
        GUILayout.Label("Give this code to your friends: Online multiplayer > Room code > JOIN.", small);
        GUILayout.Space(10);

        GUILayout.Label($"Players ({s.Members.Count}/4)", label);
        foreach (NetMember m in s.Members)
        {
            string tags = (m.id == s.MyId ? "  <color=#88ccff>(you)</color>" : "") + (m.id == s.HostId ? "  <color=#ffaa33>(host)</color>" : "")
                + (m.present ? "" : "  <color=#ff7777>away</color>");
            GUILayout.Label($"<color=#55ff66>●</color>  <b>{m.name}</b>  —  {m.character}  <color=#ccbbaa>Elo {m.elo}</color>{tags}", label);
        }
        for (int i = s.Members.Count; i < 4; i++) GUILayout.Label("<color=#b8a08a>○  waiting for a player...</color>", label);

        GUILayout.Space(8);
        GUILayout.Label("Your character", small);
        GUILayout.BeginHorizontal();
        foreach (string c in Characters)
        {
            bool taken = s.Members.Any(m => m.character == c && m.id != s.MyId);
            GUI.enabled = !taken;
            if (GUILayout.Button(taken ? "<color=#888888>" + c + "</color>" : c, c == s.MyChar ? selected : button) && c != s.MyChar)
            {
                character = c;
                s.SetCharacter(c);
            }
        }
        GUI.enabled = true;
        GUILayout.EndHorizontal();

        GUILayout.Space(8);
        GUILayout.Label("Game mode" + (s.IsHost ? "" : " (chosen by the host)"), small);
        GUILayout.BeginHorizontal();
        for (int i = 0; i < 3; i++)
        {
            GUI.enabled = s.IsHost;
            if (GUILayout.Button(ModeNames[i] + "\n<size=65%>" + ModeHelp[i] + "</size>", i == s.Mode ? selected : button, GUILayout.Height(button.fixedHeight * 1.4f)) && s.IsHost)
                s.SetMode(i);
        }
        GUI.enabled = true;
        GUILayout.EndHorizontal();

        if (!string.IsNullOrEmpty(NetSession.ToastText)) GUILayout.Label(NetSession.ToastText, small);
        if (!s.Connected) GUILayout.Label("Connection lost, reconnecting...", error);

        GUILayout.FlexibleSpace();
        GUILayout.BeginHorizontal();
        if (s.IsHost)
        {
            GUI.enabled = s.Members.Count >= 2 && s.Connected;
            if (GUILayout.Button(s.Members.Count >= 2 ? "START THE GAME" : "Waiting for a 2nd player...", selected)) s.StartRoomGame();
            GUI.enabled = true;
        }
        else
        {
            GUILayout.Label("The host will start the game.", label);
        }
        if (GUILayout.Button("Leave the room", button, GUILayout.Width(w(0.3f)))) { s.Leave(); screen = Screen_.Setup; }
        GUILayout.EndHorizontal();
    }
}
