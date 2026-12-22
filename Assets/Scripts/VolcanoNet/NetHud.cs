// Volcano Rush online: what is shown during an online game.
//  * A transparent full-screen blocker stops clicks when it is not your turn (you watch the other player).
//  * A panel with the room code, the ping and the players (connected / away / catching up).
//  * Banners: whose turn it is, connection lost, catching up after a restart; short messages (toasts).
//  * A "Leave" button.
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class NetHud : MonoBehaviour
{
    GameObject blocker;
    bool confirmLeave;
    public static bool Compact { get; private set; }   // a quiz or a mini-game is on screen
    public static bool ConfirmingLeave;   // the chat panel makes room for the confirmation
    GUIStyle box, label, small, title, button, banner;
    Texture2D dark, darker, accent;

    static readonly string[] ModeNames = { "Classic", "Rush", "Nightmare" };

    void Start()
    {
        var canvasGo = new GameObject("NetInputBlocker");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30000;
        canvasGo.AddComponent<GraphicRaycaster>();
        var img = new GameObject("Blocker").AddComponent<Image>();
        img.transform.SetParent(canvasGo.transform, false);
        img.color = new Color(0f, 0f, 0f, 0f);
        img.raycastTarget = true;
        RectTransform rt = img.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        blocker = canvasGo;
        blocker.SetActive(false);
    }

    static bool InGameScene => SceneManager.GetActiveScene().name == "Game Scene";

    bool quizOnScreen;
    float nextQuizCheck;

    void Update()
    {
        if (NetGame.Online && Time.unscaledTime >= nextQuizCheck)
        {
            nextQuizCheck = Time.unscaledTime + 0.5f;
            quizOnScreen = FindAnyObjectByType<Quiz>() != null;   // quiz, side quest or special tile open
        }
        bool block = NetGame.Online && InGameScene && (!NetGame.IsController || confirmLeave);
        block |= NetChat.PointerOver;   // a click on the chat must not reach the game behind it
        ConfirmingLeave = confirmLeave;
        if (blocker != null && blocker.activeSelf != block) blocker.SetActive(block);
    }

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
        if (box != null) return;
        dark = Tex(new Color(0.12f, 0.06f, 0.03f, 0.82f));
        darker = Tex(new Color(0.08f, 0.03f, 0.01f, 0.92f));
        accent = Tex(new Color(0.95f, 0.45f, 0.1f, 0.95f));
        int fs = Mathf.Max(13, Screen.height / 60);
        box = new GUIStyle(GUI.skin.box) { padding = new RectOffset(12, 12, 10, 10) };
        box.normal.background = dark;
        label = new GUIStyle(GUI.skin.label) { fontSize = fs, richText = true, wordWrap = false };
        label.normal.textColor = Color.white;
        small = new GUIStyle(label) { fontSize = Mathf.Max(11, fs - 3) };
        small.normal.textColor = new Color(1f, 0.85f, 0.7f);
        title = new GUIStyle(label) { fontSize = fs + 2, fontStyle = FontStyle.Bold };
        title.normal.textColor = new Color(1f, 0.7f, 0.3f);
        button = new GUIStyle(GUI.skin.button) { fontSize = fs, fontStyle = FontStyle.Bold };
        button.normal.background = darker;
        button.hover.background = accent;
        button.normal.textColor = button.hover.textColor = Color.white;
        banner = new GUIStyle(label) { fontSize = fs + 6, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = true };
        banner.normal.background = darker;
    }

    void OnGUI()
    {
        NetSession s = NetSession.I;
        if (s == null || !NetGame.Online || !InGameScene) return;
        Styles();
        GUI.depth = -100;
        float w = Mathf.Max(320f, Screen.width * 0.25f);
        float lineH = label.fontSize * 1.6f;

        // Players panel (top right). During a quiz or a mini-game it shrinks to one line (it would hide the score).
        string point = NetGame.CurrentPoint;
        bool compact = quizOnScreen || point.StartsWith("quiz") || point.StartsWith("sidequest") || point == "cave";
        Compact = compact;
        float h = lineH * (compact ? 1.6f : 2.3f + NetGame.Roster.Count);
        // Below the options gear of the game (top right corner).
        GUILayout.BeginArea(new Rect(Screen.width - w - 10f, Mathf.Max(80f, Screen.height * 0.11f), w, h), box);
        GUILayout.Label($"ONLINE  ·  Room <b>{s.Code}</b>  ·  {(s.Connected ? (s.PingMs >= 0 ? s.PingMs + " ms" : "...") : "<color=#ff6666>offline</color>")}", title);
        for (int i = 0; i < (compact ? 0 : NetGame.Roster.Count); i++)
        {
            NetMember m = NetGame.Roster[i];
            NetMember live = s.Member(m.id) ?? m;
            string dot = !live.present ? "<color=#ff5555>●</color>" : live.status != "live" ? "<color=#ffcc33>●</color>" : "<color=#55ff66>●</color>";
            string turn = NetGame.TurnActive && NetGame.TurnPlayer == i ? "<color=#ffaa33>▶ </color>" : "   ";
            string tags = (m.id == s.MyId ? " <color=#88ccff>(you)</color>" : "") + (m.id == s.HostId ? " <color=#ffaa33>(host)</color>" : "")
                + (!live.present ? " <color=#ff7777>away</color>" : live.status != "live" ? " <color=#ffcc33>catching up</color>" : "");
            GUILayout.Label($"{turn}{dot} <b>{m.name}</b>  <color=#ccbbaa>{m.character}</color>{tags}", small);
        }
        GUILayout.EndArea();

        // Banner (top centre).
        string text = null;
        if (NetGame.CatchingUp) text = $"Catching up with the game... {NetGame.ProcessedSeq}/{NetGame.CatchupTarget}";
        else if (!s.Connected) text = $"Connection lost, reconnecting... ({s.LostFor:F0} s)";
        else if (NetGame.TurnActive && NetGame.TurnPlayer >= 0)
        {
            bool mine = NetGame.OwnerId(NetGame.TurnPlayer) == s.MyId;
            if (NetGame.IsController && mine) text = NetGame.TestBot ? "Your turn (bot)" : "Your turn!";
            else if (NetGame.IsController) text = $"You play for {NetGame.PlayerName(NetGame.TurnPlayer)} (away)";
            else text = $"{NetGame.PlayerName(NetGame.TurnPlayer)} is playing...";
        }
        if (text != null)
        {
            float bw = Mathf.Min(Screen.width * 0.5f, 720f);
            GUI.Label(new Rect((Screen.width - bw) * 0.5f, 8f, bw, lineH * 1.6f), text, banner);
        }

        string toast = NetSession.ToastText;
        if (toast != null)
        {
            float tw = Mathf.Min(Screen.width * 0.6f, 800f);
            GUI.Label(new Rect((Screen.width - tw) * 0.5f, Screen.height * 0.16f, tw, lineH * 1.6f), toast, banner);
        }

        // Leave button (bottom left) with a confirmation.
        float bh = lineH * 1.3f;
        if (!confirmLeave)
        {
            if (GUI.Button(new Rect(10f, Screen.height - bh - 10f, w * 0.6f, bh), "Leave online game", button)) confirmLeave = true;
        }
        else
        {
            GUILayout.BeginArea(new Rect(10f, Screen.height - bh * 3.6f - 10f, w * 1.2f, bh * 3.6f), box);
            GUILayout.Label("Leave the game? The others continue without you\n(your turns are skipped).", small);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Leave", button)) { confirmLeave = false; s.Leave(); }
            if (GUILayout.Button("Stay", button)) confirmLeave = false;
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }
    }
}
