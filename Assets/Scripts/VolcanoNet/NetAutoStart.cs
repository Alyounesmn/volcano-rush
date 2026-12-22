// Volcano Rush online: command-line automation, used for the multiplayer tests. Does nothing without its arguments.
//   -netserver ws://127.0.0.1:8787   relay server
//   -nethost CODE -netplayers 3      create room CODE and start the game when 3 players are in it
//   -netjoin CODE                    join room CODE (retries until the room exists)
//   -netresume                       come back in the saved game (after a crash / restart)
//   -netname Bob -netchar Witch -netmode 0|1|2
//   -netbot                          this computer plays its own turns automatically
//   -netprofile tag                  separate saved session for several windows on one PC
//   -netshot C:/dir/prefix           screenshot every 20 s during the game
//   -netchat "hello"                 chat test: sends this text in the lobby and in the game, logs the chat, opens the panel
//   -testtimer 90                    Rush / Nightmare timer of 90 s (end of game test)
using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

public class NetAutoStart : MonoBehaviour
{
    static string Arg(string name)
    {
        string[] a = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(a, name);
        return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
    }

    static bool Has(string name) => Environment.GetCommandLineArgs().Contains(name);

    // -testtimer N: the Rush / Nightmare timer lasts N seconds (to test the end of a game quickly).
    public static float TestTimer => float.TryParse(Arg("-testtimer"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float t) ? t : 0f;

    public static void Init()
    {
        if (Has("-netbot")) NetGame.TestBot = true;
        if (Arg("-nethost") == null && Arg("-netjoin") == null && !Has("-netresume")) return;
        var go = new GameObject("NetAutoStart");
        DontDestroyOnLoad(go);
        go.AddComponent<NetAutoStart>();
    }

    IEnumerator Start()
    {
        yield return new WaitForSecondsRealtime(3f);
        string menuShot = Arg("-netshot");
        if (menuShot != null && Has("-netmenushots") && !Application.isBatchMode)
        {
            // Screenshots of the new menus: Local / Online choice, then the online setup screen.
            OnlineLobbyUI.ShowChoice();
            yield return new WaitForSecondsRealtime(1f);
            ScreenCapture.CaptureScreenshot(menuShot + "_menu_choice.png");
            yield return new WaitForSecondsRealtime(1f);
            OnlineLobbyUI.ShowSetup();
            yield return new WaitForSecondsRealtime(1f);
            ScreenCapture.CaptureScreenshot(menuShot + "_menu_setup.png");
            yield return new WaitForSecondsRealtime(1f);
        }
        NetSession s = NetSession.Ensure();
        string server = NetSession.ConfiguredServer();
        if (Arg("-netchat") != null) StartCoroutine(ChatTest(s, Arg("-netchat")));
        s.MyName = Arg("-netname") ?? "Bot" + UnityEngine.Random.Range(10, 99);
        s.MyChar = Arg("-netchar") ?? "Knight";
        s.MyElo = 1000;
        s.ProfileKey = null;
        string host = Arg("-nethost"), join = Arg("-netjoin");
        Debug.Log($"NetAuto: name={s.MyName} char={s.MyChar} host={host} join={join} resume={Has("-netresume")} bot={NetGame.TestBot} server={server}");

        if (Has("-netresume"))
        {
            s.ResumeSaved();
        }
        else if (host != null)
        {
            s.CreateRoom(server, host);
            int wanted = int.TryParse(Arg("-netplayers"), out int n) ? n : 2;
            float t0 = Time.realtimeSinceStartup;
            bool lobbyShot = false;
            while (!(s.phase == NetSession.Phase.Lobby && s.Members.Count >= wanted))
            {
                if (!lobbyShot && menuShot != null && !Application.isBatchMode && s.phase == NetSession.Phase.Lobby && s.Members.Count >= Mathf.Max(2, wanted - 1))
                {
                    lobbyShot = true;
                    yield return new WaitForSecondsRealtime(2f);   // time for the first chat messages
                    ScreenCapture.CaptureScreenshot(menuShot + "_lobby.png");
                }
                if (Time.realtimeSinceStartup - t0 > 180f) { Debug.LogError("NetAuto: players did not come"); yield break; }
                yield return new WaitForSecondsRealtime(0.5f);
            }
            if (int.TryParse(Arg("-netmode"), out int mode)) s.SetMode(mode);
            yield return new WaitForSecondsRealtime(1.5f);
            Debug.Log("NetAuto: room full, starting: " + string.Join(", ", s.Members.Select(m => m.name + ":" + m.character)));
            s.StartRoomGame();
        }
        else
        {
            float t0 = Time.realtimeSinceStartup;
            while (s.phase != NetSession.Phase.Lobby && s.phase != NetSession.Phase.InGame)
            {
                if (s.phase == NetSession.Phase.Offline)
                {
                    if (Time.realtimeSinceStartup - t0 > 120f) { Debug.LogError("NetAuto: cannot join " + join + ": " + s.Error); yield break; }
                    s.JoinRoom(server, join);
                }
                yield return new WaitForSecondsRealtime(2f);
            }
            Debug.Log("NetAuto: joined room " + s.Code);
        }
        StartCoroutine(Report());
    }

    // One message in the lobby and two in the game. The panel is closed at first (preview), then open.
    IEnumerator ChatTest(NetSession s, string text)
    {
        NetChat.LogMessages = true;
        while (s.phase != NetSession.Phase.Lobby) yield return null;
        s.SendChat(text + " (lobby)");
        while (!NetGame.Online || SceneManager.GetActiveScene().name != "Game Scene") yield return null;
        yield return new WaitForSecondsRealtime(8f);
        s.SendChat(text + " (game 1) <color=red><size=90>tag</size></color>");
        yield return new WaitForSecondsRealtime(12f);
        NetChat.Open = true;
        s.SendChat(text + " (game 2)");
    }

    IEnumerator Report()
    {
        string shot = Arg("-netshot");
        int shots = 0;
        float nextShot = 0f;
        while (true)
        {
            yield return new WaitForSecondsRealtime(1f);
            if (!NetGame.Online || SceneManager.GetActiveScene().name != "Game Scene") continue;
            if (Time.realtimeSinceStartup >= nextShot)
            {
                bool first = nextShot == 0f;
                nextShot = Time.realtimeSinceStartup + (first ? 12f : 20f);
                if (first) continue;
                NetSession s = NetSession.I;
                Debug.Log($"NetAuto: turn={NetGame.TurnNo} player={NetGame.PlayerName(NetGame.TurnPlayer)} point={NetGame.CurrentPoint} ip={NetGame.Ip} " +
                          $"seq={NetGame.ProcessedSeq}/{s.LastSeq} acts={NetGame.ActsApplied} dropped={NetGame.ActsDropped} desyncs={NetGame.Desyncs} " +
                          $"connected={s.Connected} host={s.IsHost} ping={s.PingMs}" +
                          (NetGame.Players != null ? " | " + string.Join(" | ", NetGame.Players.Select(p => $"{p.Name} hp={p.Health} elo={p.Elo} tile={p.currentKnot.Spline}:{p.currentKnot.Knot}")) : ""));
                if (shot != null && !Application.isBatchMode)
                {
                    ScreenCapture.CaptureScreenshot($"{shot}_{shots++:00}.png");
                }
            }
        }
    }
}
