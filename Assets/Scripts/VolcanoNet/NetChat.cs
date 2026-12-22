// Volcano Rush online: the chat of the room.
//  * In the lobby: a panel on the right of the room panel, always open.
//  * In the game: a "Chat" button (bottom left, key T) with the number of unread messages. New messages are
//    shown for a few seconds above it. Enter sends, Escape or the button closes the panel.
// The chat has its own message type on the relay. It never touches NetGame, so it cannot desync a game.
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

public class NetChat : MonoBehaviour
{
    class Line { public int id, from; public string name, text; public float shownUntil; }

    const int MaxLines = 60, MaxChars = 200;   // MaxChars: same limit as the relay (room.js)
    const float PreviewSeconds = 7f;
    const string FieldName = "VolcanoNetChatField";

    static readonly List<Line> lines = new List<Line>();
    static readonly string[] Colors = { "#ffb04d", "#7fd0ff", "#a6f07a", "#ff9ad5" };
    static int lastId, unread;
    static bool scrollDown;
    static string draft = "";

    public static bool Open;                   // panel open in the game
    public static bool LogMessages;            // tests only: chat messages are private, not written in the log
    public static bool Typing { get; private set; }        // the keyboard is used by the chat: mini-games ignore it
    public static bool PointerOver { get; private set; }   // the mouse is on the chat: NetHud blocks the game behind
    public static Rect LobbyRect;              // set by OnlineLobbyUI while the room screen is shown

    Vector2 scroll;
    bool focusField;
    int openFrame = -1;
    // What is drawn is decided at the Layout event and kept for the events that follow it:
    // GUILayout throws if the panel appears in the middle of a frame.
    bool drawLobby, drawGame, drawOpen, drawNothing, wasCompact;
    Rect panelRect, buttonRect;                // in GUI coordinates; empty when not drawn
    GUIStyle box, text, header, button, field;
    Texture2D bg, bgDark, accent;
    int styledHeight;

    // ---- messages --------------------------------------------------------------------------------

    public static void Clear()
    {
        lines.Clear();
        lastId = unread = 0;
        draft = "";
        Open = false;
    }

    // fresh = false for the history sent when we join or come back (no preview).
    public static void Receive(JObject m, bool fresh)
    {
        int id = (int)m["id"];
        if (id <= lastId) return;              // already received before a reconnection
        lastId = id;
        var line = new Line { id = id, from = (int)m["from"], name = Plain((string)m["name"]), text = Plain((string)m["text"]) };
        bool mine = NetSession.I != null && line.from == NetSession.I.MyId;
        if (fresh && !mine) line.shownUntil = Time.realtimeSinceStartup + PreviewSeconds;
        lines.Add(line);
        if (lines.Count > MaxLines) lines.RemoveAt(0);
        if (!mine && !Open && NetGame.Online) unread++;
        scrollDown = true;
        if (LogMessages) Debug.Log($"NetChat: #{id} [{line.name}] {line.text}");
    }

    // The labels use rich text for the colour of the names: a player must not be able to send tags.
    static string Plain(string s) => (s ?? "").Replace('<', '\u2039').Replace('>', '\u203A');

    static string Format(Line l) => $"<color={Colors[Mathf.Abs(l.from) % Colors.Length]}><b>{l.name}</b></color>  {l.text}";

    void SendDraft()
    {
        string t = draft.Trim();
        NetSession s = NetSession.I;
        if (t.Length == 0 || s == null || !s.Connected) return;   // offline: the text stays in the field
        s.SendChat(t);
        draft = "";
    }

    // ---- state -------------------------------------------------------------------------------------

    static bool InGame => NetGame.Online && SceneManager.GetActiveScene().name == "Game Scene";
    static bool InLobby => NetSession.I != null && NetSession.I.phase == NetSession.Phase.Lobby && LobbyRect.width > 0f;

    void Update()
    {
        bool lobby = InLobby, game = InGame;
        if (!lobby && !game)
        {
            panelRect = buttonRect = Rect.zero;
            Typing = PointerOver = false;
            return;
        }
        Vector2 mouse = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
        PointerOver = panelRect.Contains(mouse) || buttonRect.Contains(mouse);
        // Space and Enter also "press" the selected button of the game: nothing stays selected while typing.
        if (Typing && EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null)
            EventSystem.current.SetSelectedGameObject(null);
    }

    void SetOpen(bool open)
    {
        Open = open;
        focusField = open;
        openFrame = Time.frameCount;
        if (!open) GUIUtility.keyboardControl = 0;
        scrollDown = true;
    }

    // ---- drawing -----------------------------------------------------------------------------------

    static Texture2D Tex(Color c)
    {
        var t = new Texture2D(1, 1);
        t.SetPixel(0, 0, c);
        t.Apply();
        t.hideFlags = HideFlags.HideAndDontSave;
        return t;
    }

    void Styles()
    {
        if (box != null && styledHeight == Screen.height) return;
        styledHeight = Screen.height;
        bg = bg ?? Tex(new Color(0.12f, 0.06f, 0.03f, 0.93f));
        bgDark = bgDark ?? Tex(new Color(0.07f, 0.03f, 0.01f, 1f));
        accent = accent ?? Tex(new Color(0.95f, 0.45f, 0.1f, 1f));
        int fs = Mathf.Max(13, Screen.height / 58);
        box = new GUIStyle(GUI.skin.box) { padding = new RectOffset(12, 12, 10, 10) };
        box.normal.background = bg;
        text = new GUIStyle(GUI.skin.label) { fontSize = fs, richText = true, wordWrap = true };
        text.normal.textColor = Color.white;
        header = new GUIStyle(text) { fontSize = fs + 2, fontStyle = FontStyle.Bold };
        header.normal.textColor = new Color(1f, 0.7f, 0.3f);
        button = new GUIStyle(GUI.skin.button) { fontSize = fs, fontStyle = FontStyle.Bold, richText = true };
        button.normal.background = bgDark;
        button.hover.background = button.active.background = accent;
        button.normal.textColor = button.hover.textColor = button.active.textColor = Color.white;
        field = new GUIStyle(GUI.skin.textField) { fontSize = fs, fixedHeight = fs * 2f, padding = new RectOffset(8, 8, 5, 5) };
        field.normal.background = field.focused.background = field.hover.background = bgDark;
        field.normal.textColor = field.focused.textColor = field.hover.textColor = Color.white;
    }

    void OnGUI()
    {
        if (Event.current.type == EventType.Layout)
        {
            drawLobby = InLobby;
            drawGame = InGame;
            // My quiz or mini-game starts: the panel folds itself (unless I am writing), it could hide an answer.
            if (NetHud.Compact && !wasCompact && Open && draft.Length == 0 && NetGame.IsController) SetOpen(false);
            wasCompact = NetHud.Compact;
            drawOpen = Open;
            drawNothing = NetHud.ConfirmingLeave;
        }
        if (!drawLobby && !drawGame) return;
        Styles();
        GUI.depth = -110;   // in front of the lobby (-50) and of the online HUD (-100)
        if (drawLobby)
        {
            buttonRect = Rect.zero;
            panelRect = LobbyRect;
            DrawPanel(false);
        }
        else
        {
            DrawInGame();
        }
        if (Event.current.type == EventType.Repaint) Typing = GUI.GetNameOfFocusedControl() == FieldName;
    }

    void DrawInGame()
    {
        Event e = Event.current;
        if (e.type == EventType.KeyDown)
        {
            if (!Open && e.keyCode == KeyCode.T) { SetOpen(true); e.Use(); }
            else if (Open && e.keyCode == KeyCode.Escape) { SetOpen(false); e.Use(); }
            else if (openFrame == Time.frameCount) e.Use();   // the "t" character of the shortcut itself
        }

        // Same measures as the "Leave online game" button of NetHud: the chat button is on its right.
        float hudW = Mathf.Max(320f, Screen.width * 0.25f);
        float bh = Mathf.Max(13, Screen.height / 60) * 1.6f * 1.3f;
        if (drawNothing) { panelRect = buttonRect = Rect.zero; return; }

        buttonRect = new Rect(10f + hudW * 0.6f + 8f, Screen.height - bh - 10f, hudW * 0.4f, bh);
        string caption = Open ? "Close chat" : unread > 0 ? $"Chat [T]  <color=#ffcc33>({unread})</color>" : "Chat [T]";
        if (GUI.Button(buttonRect, caption, button)) SetOpen(!Open);

        float bottom = buttonRect.y - 8f;
        if (drawOpen)
        {
            unread = 0;
            float h = Mathf.Min(Screen.height * 0.38f, bottom - 10f);
            // Narrower during a quiz or a mini-game: it must not cover their panel.
            panelRect = new Rect(10f, bottom - h, NetHud.Compact ? Mathf.Max(200f, Screen.width * 0.18f) : hudW + 8f, h);
            DrawPanel(true);
            return;
        }
        panelRect = Rect.zero;

        // Preview of the new messages (the last 3, only 1 during a quiz), it does not catch the mouse.
        float y = bottom;
        int shown = 0;
        for (int i = lines.Count - 1; i >= 0 && shown < (NetHud.Compact ? 1 : 3); i--)
        {
            if (lines[i].shownUntil < Time.realtimeSinceStartup) continue;
            var content = new GUIContent(Format(lines[i]));
            float h = text.CalcHeight(content, hudW - 16f) + 8f;
            y -= h + 4f;
            GUI.DrawTexture(new Rect(10f, y, hudW + 8f, h), bg);
            GUI.Label(new Rect(18f, y + 4f, hudW - 16f, h - 8f), content, text);
            shown++;
        }
    }

    void DrawPanel(bool inGame)
    {
        // Enter is read before the text field, which would keep it.
        Event e = Event.current;
        bool focused = GUI.GetNameOfFocusedControl() == FieldName;
        if (focused && e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter))
        {
            SendDraft();
            e.Use();
        }

        GUILayout.BeginArea(panelRect, box);
        GUILayout.Label(inGame ? "Room chat" : "Chat", header);
        if (scrollDown && e.type == EventType.Layout) { scroll.y = float.MaxValue; scrollDown = false; }
        scroll = GUILayout.BeginScrollView(scroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar);
        if (lines.Count == 0) GUILayout.Label("<color=#b8a08a>No message yet. Say hello!</color>", text);
        foreach (Line l in lines) GUILayout.Label(Format(l), text);
        GUILayout.EndScrollView();
        GUILayout.Space(6f);
        GUILayout.BeginHorizontal();
        GUI.SetNextControlName(FieldName);
        draft = GUILayout.TextField(draft, MaxChars, field, GUILayout.MinWidth(60f), GUILayout.ExpandWidth(true));
        if (GUILayout.Button("Send", button, GUILayout.Width(panelRect.width * 0.2f), GUILayout.Height(field.fixedHeight))) SendDraft();
        GUILayout.EndHorizontal();
        GUILayout.EndArea();

        if (focusField && Time.frameCount > openFrame && e.type == EventType.Repaint)
        {
            GUI.FocusControl(FieldName);
            focusField = false;
        }
    }
}
