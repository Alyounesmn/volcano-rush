// Volcano Rush - graphics quality selection and the on-screen quality badge.
//
// Order of priority at startup:
//   1. Command line:      Volcano.exe -quality Low    (Very Low, Low, Medium, High, Very High, Ultra)
//   2. Last choice saved with F10 (PlayerPrefs).
//   3. Default: Ultra (best image). On a weak PC, press F10 to go down to High, Medium or Low.
// In game, press F10 to cycle Low -> Medium -> High -> Ultra; the choice is remembered.
// A small badge at the bottom of the screen always shows the current level and the screen resolution.
// Also puts the colour grading (VolcanoPostFX) on the main camera from Medium up
// (command line -nopostfx turns it off, to compare).
using System;
using UnityEngine;

public class AutoQuality : MonoBehaviour
{
    // ".v2": choices saved by older versions are forgotten once, so everybody starts at Ultra.
    const string PrefKey = "VolcanoRush.Quality.v2";
    const string DefaultLevel = "Ultra";
    static readonly string[] Cycle = { "Low", "Medium", "High", "Ultra" };
    static readonly Color Accent = new Color(1f, 0.69f, 0.13f);     // same orange as the game's UI borders

    string toast;
    float toastUntil;
    static bool noPostFx;
    float nextCameraCheck;
    Texture2D background;
    GUIStyle badgeStyle, toastStyle;
    int styleHeight;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Init()
    {
        string wanted = null, source = "default";
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i].Equals("-quality", StringComparison.OrdinalIgnoreCase)) { wanted = args[i + 1]; source = "command line"; }
        noPostFx = Array.Exists(args, a => a.Equals("-nopostfx", StringComparison.OrdinalIgnoreCase));

        if (wanted == null && PlayerPrefs.HasKey(PrefKey)) { wanted = PlayerPrefs.GetString(PrefKey); source = "saved (F10)"; }
        if (wanted == null || !SetLevel(wanted)) SetLevel(DefaultLevel);
        Debug.Log($"AutoQuality: GPU='{SystemInfo.graphicsDeviceName}' -> '{CurrentName()}' ({source})");

        var go = new GameObject("AutoQuality");
        DontDestroyOnLoad(go);
        go.hideFlags = HideFlags.HideInHierarchy;
        go.AddComponent<AutoQuality>();
    }

    static bool SetLevel(string name)
    {
        int index = Array.FindIndex(QualitySettings.names, n => n.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (index < 0) return false;
        QualitySettings.SetQualityLevel(index, true);
        return true;
    }

    static string CurrentName() => QualitySettings.names[QualitySettings.GetQualityLevel()];

    // Cameras change with scenes: check the main camera every second (cheap).
    static void ApplyPostFX()
    {
        var cam = Camera.main;
        if (cam == null || cam.targetTexture != null) return;
        bool want = !noPostFx && VolcanoPostFX.WantedForQuality(CurrentName());
        var fx = cam.GetComponent<VolcanoPostFX>();
        if (fx == null && want) fx = cam.gameObject.AddComponent<VolcanoPostFX>();
        if (fx != null && fx.enabled != want) fx.enabled = want;
    }

    void Update()
    {
        if (Time.unscaledTime >= nextCameraCheck) { nextCameraCheck = Time.unscaledTime + 1f; ApplyPostFX(); }
        if (!Input.GetKeyDown(KeyCode.F10)) return;
        int i = Array.IndexOf(Cycle, CurrentName());
        string next = Cycle[(i + 1) % Cycle.Length];
        if (SetLevel(next))
        {
            PlayerPrefs.SetString(PrefKey, next);
            PlayerPrefs.Save();
            ApplyPostFX();
            toast = "Graphics: " + next.ToUpperInvariant();
            toastUntil = Time.unscaledTime + 2f;
        }
    }

    // Styles depend on the screen height, so the badge stays the same size on every screen.
    void MakeStyles()
    {
        if (badgeStyle != null && styleHeight == Screen.height) return;
        styleHeight = Screen.height;
        if (background == null)
        {
            background = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            background.SetPixel(0, 0, new Color(0.08f, 0.03f, 0.02f, 0.72f));    // dark brown, see-through
            background.Apply();
        }
        badgeStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = Mathf.Max(12, Screen.height / 62),
            alignment = TextAnchor.MiddleCenter,
            richText = true,
            normal = { background = background, textColor = new Color(0.85f, 0.85f, 0.85f) },
            padding = new RectOffset(12, 12, 3, 3),
            wordWrap = false,                       // one line, never cut
            clipping = TextClipping.Overflow,
        };
        toastStyle = new GUIStyle(badgeStyle)
        {
            fontSize = Mathf.Max(18, Screen.height / 28),
            fontStyle = FontStyle.Bold,
            normal = { background = background, textColor = Accent },
            padding = new RectOffset(24, 24, 10, 10),
        };
    }

    void OnGUI()
    {
        if (IntroCinematic.Playing || EndCinematic.Running) return;   // the cinematics have their own clean screen
        MakeStyles();

        // Permanent badge, bottom centre:  F10  Low · Medium · High · [ULTRA]   1920x1080
        string current = CurrentName();
        string accent = ColorUtility.ToHtmlStringRGB(Accent);
        var text = new System.Text.StringBuilder("<b>F10</b>   ");
        for (int i = 0; i < Cycle.Length; i++)
        {
            if (i > 0) text.Append("  ·  ");
            if (Cycle[i] == current) text.Append($"<color=#{accent}><b>[{Cycle[i].ToUpperInvariant()}]</b></color>");
            else text.Append($"<color=#8A8A8A>{Cycle[i]}</color>");
        }
        if (Array.IndexOf(Cycle, current) < 0) text.Append($"  ·  <color=#{accent}><b>[{current.ToUpperInvariant()}]</b></color>");
        text.Append($"     {Screen.width}x{Screen.height}");

        var content = new GUIContent(text.ToString());
        // CalcSize under-measures bold rich text a little: add a margin.
        Vector2 size = badgeStyle.CalcSize(content);
        size.x *= 1.08f;
        size.y = badgeStyle.fontSize * 1.6f + badgeStyle.padding.vertical;
        GUI.Label(new Rect((Screen.width - size.x) / 2f, Screen.height - size.y - 4f, size.x, size.y), content, badgeStyle);

        // Big message for 2 s after pressing F10
        if (Time.unscaledTime <= toastUntil)
        {
            var t = new GUIContent(toast);
            Vector2 ts = toastStyle.CalcSize(t);
            ts.x *= 1.08f;
            GUI.Label(new Rect((Screen.width - ts.x) / 2f, Screen.height * 0.08f, ts.x, ts.y), t, toastStyle);
        }
    }
}
