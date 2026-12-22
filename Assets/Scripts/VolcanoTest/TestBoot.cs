// Test helper for Volcano Rush builds. Does nothing in normal play.
// Usage:
//   Volcano.exe -loadscene "Game Scene"
//       loads that scene directly and writes the average FPS to the player log every 5 s.
//   Volcano.exe -loadscene "Game Scene" -testdisable Enviro,PWater
//       also disables every component whose type name contains one of those words,
//       to measure how much each system costs.
//   -testnoshadows   turns realtime shadows off.
//   -testshot C:/dir/prefix   saves screenshots (8, 20, 35 s, or every 10 s in -testplay).
//   -testplay   starts a real 4-player game (Knight, Witch, Jester, Werewolf) from the menu,
//               like the Start button does, but without clicking (for automatic checks).
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

public class TestBoot : MonoBehaviour
{
    static string[] disable = new string[0];
    static bool noShadows;
    static string shotPrefix;   // -testshot C:/path/prefix  -> screenshots at 8 s, 20 s and 35 s
    static bool play;
    static bool sideQuests;     // -testside -> during -testplay, opens every side quest / special tile once
    static bool autoTurns;      // -testturns -> during -testplay, a bot plays every turn (dice, junctions, quizzes)
    static string quizCategory;  // -testquiz math  -> during -testplay, opens a quiz and answers it
    static bool layoutTest;     // -testlayout -> during -testplay, shows a quiz at many window sizes and checks overlaps
    static bool notifyTest;     // -testnotify -> during -testplay, triggers every kind of notification
    static bool puzzleTest;
    static bool directorTest;
    static bool newQuestTest;    // -testsidequests -> during -testplay, plays the 3 new side quests (won and lost)    // -testdirector -> during -testplay, stresses ChallengeDirector with many puzzle tiles and checks its rules
    static bool charStudio;      // -charstudio -> during -testplay, the 4 heroes in a studio row, shot at Medium then Ultra quality
    static string endTest;       // -testend win|hearts|timer|exit -> during -testplay, ends the game that way and checks the end cinematic
    static bool introButtonTest; // -testintrobutton [-introskipat 8] -> on the menu, presses WATCH INTRO and checks the return to the menu
    static string probePrefix;  // -loadscene "Game Scene" -probemap C:/dir/p -> map points + top view (to place the intro shots)     // -testpuzzle -> during -testplay, opens the puzzle at 8 places of the map and checks its pieces
    float shotBase;             // screenshot times are counted from this moment

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        var args = System.Environment.GetCommandLineArgs();
        string scene = null;
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "-loadscene" && i + 1 < args.Length) scene = args[i + 1];
            if (args[i] == "-testdisable" && i + 1 < args.Length) disable = args[i + 1].Split(',');
            if (args[i] == "-testnoshadows") noShadows = true;
            if (args[i] == "-testshot" && i + 1 < args.Length) shotPrefix = args[i + 1];
            if (args[i] == "-testplay") play = true;
            if (args[i] == "-testturns") autoTurns = true;
            if (args[i] == "-testside") sideQuests = true;
            if (args[i] == "-testpuzzle") puzzleTest = true;
            if (args[i] == "-testnotify") notifyTest = true;
            if (args[i] == "-testintrobutton") introButtonTest = true;
            if (args[i] == "-testdirector") directorTest = true;
            if (args[i] == "-testsidequests") newQuestTest = true;
            if (args[i] == "-testend" && i + 1 < args.Length) endTest = args[i + 1];
            if (args[i] == "-charstudio") charStudio = true;
            if (args[i] == "-probemap" && i + 1 < args.Length) probePrefix = args[i + 1];
            if (args[i] == "-testlayout") layoutTest = true;
            if (args[i] == "-nolayoutfix") QuizLayout.Disabled = true;
            if (args[i] == "-testquiz" && i + 1 < args.Length) quizCategory = args[i + 1];
        }
        if (scene == null && shotPrefix == null && !play && probePrefix == null && !introButtonTest) return;
        var go = new GameObject("TestBoot");
        DontDestroyOnLoad(go);
        go.AddComponent<TestBoot>();
        Debug.Log($"TestBoot: scene={scene}, disable=[{string.Join(",", disable)}] noShadows={noShadows} shots={shotPrefix}");
        if (scene != null) SceneManager.LoadScene(scene);
        if (play) go.GetComponent<TestBoot>().StartCoroutine(go.GetComponent<TestBoot>().PlayGame());
        if (probePrefix != null) go.GetComponent<TestBoot>().StartCoroutine(go.GetComponent<TestBoot>().ProbeMap());
        if (introButtonTest) go.GetComponent<TestBoot>().StartCoroutine(go.GetComponent<TestBoot>().TestIntroButton());
    }

    // Presses the menu's WATCH INTRO button, waits for the end of the intro, then checks the menu is whole again.
    System.Collections.IEnumerator TestIntroButton()
    {
        yield return new WaitForSeconds(3f);
        Debug.Log("INTROBUTTON: intro playing at start = " + IntroCinematic.Playing + " (false expected when already seen)");
        var holder = GameObject.Find("IntroButton");
        var button = holder != null ? holder.GetComponentInChildren<UnityEngine.UI.Button>() : null;
        if (button == null) { Debug.LogError("INTROBUTTON: no WATCH INTRO button on the menu"); yield break; }
        Shot("menu_before");
        int gmBefore = FindObjectsByType<GameManager>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
        button.onClick.Invoke();
        yield return new WaitForSeconds(1f);
        Debug.Log("INTROBUTTON: pressed, playing = " + IntroCinematic.Playing);
        float t = Time.realtimeSinceStartup;
        while (IntroCinematic.Playing && Time.realtimeSinceStartup - t < 120f) yield return null;
        yield return new WaitForSeconds(4f);
        int gmAfter = FindObjectsByType<GameManager>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
        int music = FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Count(a => a.isPlaying);
        bool button2 = GameObject.Find("IntroButton") != null;
        Shot("menu_after");
        Debug.Log($"INTROBUTTON: back in {SceneManager.GetActiveScene().name} after {Time.realtimeSinceStartup - t:0.0} s, GameManagers {gmBefore}->{gmAfter}, audio playing={music}, listener paused={AudioListener.pause}, button again={button2}");
        Application.Quit();
    }

    // Fills the 4 player slots like the character-selection screen does, then presses "Start".
    System.Collections.IEnumerator PlayGame()
    {
        yield return new WaitForSeconds(1f);
        while (IntroCinematic.Playing) yield return null;          // -intro -testplay: the game starts after the intro
        yield return new WaitForSeconds(2f);                       // let the menu finish loading
        var gm = FindObjectsByType<GameManager>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
        if (gm == null) { Debug.LogError("TestBoot: no GameManager in menu"); yield break; }
        var chars = new[] { CharacterType.Knight, CharacterType.Witch, CharacterType.Jester, CharacterType.Werewolf };
        for (int i = 0; i < 4; i++)
        {
            GameManager.addPlayer(new MenuPlayer(chars[i].ToString(), chars[i], 1000), i);
            StartGameScenario.ready[i] = true;
        }
        yield return Click("Play");                                // Main menu -> Play Menu
        yield return new WaitForSeconds(1f);
        if (shotPrefix != null) ScreenCapture.CaptureScreenshot(shotPrefix + "_modes.png");
        yield return null;                                         // the capture happens at the end of the frame
        yield return null;
        yield return Click("Classic Mode");                        // Play Menu -> Character selection
        yield return new WaitForSeconds(2f);
        if (shotPrefix != null) ScreenCapture.CaptureScreenshot(shotPrefix + "_select.png");
        yield return new WaitForSeconds(1f);
        Debug.Log("TestBoot: 4 players added, starting game");
        gm.StartGame();
        while (SceneManager.GetActiveScene().name != "Game Scene") yield return null;
        yield return new WaitForSeconds(1f);
        shotBase = Time.realtimeSinceStartup;
        nextShot = 0;
        playing = true;
        if (quizCategory != null) StartCoroutine(TestQuiz());
        if (autoTurns) StartCoroutine(AutoPlay());
        if (sideQuests) StartCoroutine(TestSideQuests());
        if (puzzleTest) StartCoroutine(TestPuzzleEverywhere());
        if (layoutTest) StartCoroutine(TestQuizLayout());
        if (notifyTest) StartCoroutine(TestNotifications());
        if (directorTest) StartCoroutine(TestDirector());
        if (newQuestTest) StartCoroutine(TestNewSideQuests());
        if (endTest != null) StartCoroutine(TestEnd());
        if (charStudio) StartCoroutine(TestCharStudio());
    }

    // The 4 heroes (clean clones, like the cinematics make them) side by side on the real map, in front of a studio
    // camera. Shots of the row and a 3/4 close-up of each hero at Medium (original look) then at Ultra (ULTRA look and
    // particle auras). Then checks that no hero model got two CharacterLook (double swap, Werewolf scaled twice).
    System.Collections.IEnumerator TestCharStudio()
    {
        yield return new WaitForSeconds(15f);                      // the map fly-over
        var sd = FindAnyObjectByType<SceneData>();
        var players = FindObjectsByType<Player>(FindObjectsSortMode.None).OrderBy(p => p.name).ToList();
        if (sd == null || players.Count == 0) { Debug.LogError("CHARSTUDIO FAILED: no game"); yield break; }
        var main = Camera.main;
        Vector3 center = players[0].transform.position;
        Vector3 camDir = main != null ? main.transform.position - center : Vector3.back;
        camDir.y = 0f;
        camDir = camDir.sqrMagnitude > 0.0001f ? -camDir.normalized : Vector3.forward;   // from the camera towards the row
        Vector3 side = Vector3.Cross(Vector3.up, camDir).normalized;
        foreach (var p in players) foreach (var r in p.GetComponentsInChildren<Renderer>()) r.enabled = false;

        var prefabs = new[] { sd.Knight_Prefab, sd.Witch_Prefab, sd.Jester_Prefab, sd.Werewolf_Prefab };
        var hidden = new GameObject("StudioHidden");
        hidden.SetActive(false);
        var heroes = new List<Transform>();
        var models = new List<GameObject>();
        var prefabScale = new List<Vector3>();
        foreach (var prefab in prefabs)
        {
            if (prefab == null) continue;
            var m = Instantiate(prefab, hidden.transform);
            foreach (var mb in m.GetComponentsInChildren<MonoBehaviour>(true)) DestroyImmediate(mb);
            foreach (var c in m.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);
            foreach (var rb in m.GetComponentsInChildren<Rigidbody>(true)) DestroyImmediate(rb);
            var holder = new GameObject("Studio_" + prefab.name);
            holder.transform.rotation = Quaternion.LookRotation(-camDir, Vector3.up);
            m.transform.SetParent(holder.transform, false);
            CharacterLook.Apply(m);
            heroes.Add(holder.transform);
            models.Add(m);
            prefabScale.Add(prefab.transform.localScale);
        }
        Destroy(hidden);
        if (heroes.Count == 0) { Debug.LogError("CHARSTUDIO FAILED: no hero prefab"); yield break; }
        float h = 0.15f;
        {
            var rs = heroes[0].GetComponentsInChildren<Renderer>();
            if (rs.Length > 0) { var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); h = Mathf.Clamp(b.size.y, 0.05f, 5f); }
        }
        for (int i = 0; i < heroes.Count; i++)
        {
            Vector3 p = center + side * (i - (heroes.Count - 1) * 0.5f) * h * 1.4f;
            float best = float.NegativeInfinity;
            foreach (var hit in Physics.RaycastAll(p + Vector3.up * h * 20f, Vector3.down, h * 40f, ~0, QueryTriggerInteraction.Ignore))
                if (hit.collider.GetComponentInParent<Player>() == null && hit.point.y > best) best = hit.point.y;
            if (best > float.NegativeInfinity) p.y = best;
            heroes[i].position = p;
            var a = models[i].GetComponentInChildren<Animator>(true);
            if (a != null) { a.applyRootMotion = false; a.cullingMode = AnimatorCullingMode.AlwaysAnimate; }
        }
        Vector3 rowCenter = heroes.Aggregate(Vector3.zero, (acc, t) => acc + t.position) / heroes.Count;

        var camGo = new GameObject("StudioCamera");
        var cam = camGo.AddComponent<Camera>();
        if (main != null) cam.CopyFrom(main);
        cam.depth = (main != null ? main.depth : 0f) + 50f;
        cam.nearClipPlane = 0.01f;
        cam.farClipPlane = 1000f;
        cam.fieldOfView = 35f;
        if (main != null && main.GetComponent<VolcanoPostFX>() != null) camGo.AddComponent<VolcanoPostFX>();
        void Look(Vector3 pos, Vector3 at) { camGo.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(at - pos, Vector3.up)); }
        void HideUi()
        {
            foreach (var cv in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (cv.isRootCanvas && cv.renderMode != RenderMode.WorldSpace) cv.enabled = false;
        }

        int startLevel = QualitySettings.GetQualityLevel();
        foreach (int level in new[] { 2, 5 })
        {
            QualitySettings.SetQualityLevel(level, true);
            yield return new WaitForSeconds(2.5f);                 // CharacterLook checks every 0.5 s; the auras fill up
            string q = QualitySettings.names[level].Replace(" ", "");
            HideUi();
            Look(rowCenter - camDir * h * 6.5f + Vector3.up * h * 1.1f, rowCenter + Vector3.up * h * 0.5f);
            yield return new WaitForSeconds(0.4f);
            Shot($"studio_{q}_row");
            yield return new WaitForSeconds(0.4f);
            for (int i = 0; i < heroes.Count; i++)
            {
                Vector3 front = Quaternion.AngleAxis(28f, Vector3.up) * -camDir;
                Vector3 at = heroes[i].position + Vector3.up * h * 0.5f;
                HideUi();
                Look(at + front * h * 2.3f + Vector3.up * h * 0.25f, at);
                yield return new WaitForSeconds(0.4f);
                Shot($"studio_{q}_{models[i].name.Replace("(Clone)", "")}");
                yield return new WaitForSeconds(0.4f);
            }
            // Checks at this level: one CharacterLook per hero model at most, Werewolf scale x1.12 only at Ultra.
            int doubles = 0, looks = FindObjectsByType<CharacterLook>(FindObjectsSortMode.None).Length;
            foreach (var smr in FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None))
                if (smr.GetComponentsInParent<CharacterLook>(true).Length > 1) doubles++;
            var scales = new List<string>();
            for (int i = 0; i < models.Count; i++)
                scales.Add($"{models[i].name.Replace("(Clone)", "")} x{models[i].transform.localScale.x / Mathf.Max(1e-6f, prefabScale[i].x):0.00}");
            Debug.Log($"CHARSTUDIO {(doubles == 0 ? "OK" : "FAILED")}: quality={QualitySettings.names[level]} looks={looks} doubles={doubles} applied={CharacterLook.Applied} scales [{string.Join(", ", scales)}]");
        }
        // A/B: the same Ultra close-ups without the baked ambient occlusion.
        var aoBack = new Dictionary<Material, float>();
        foreach (var m in models)
            foreach (var r in m.GetComponentsInChildren<Renderer>(true))
                foreach (var mat in r.sharedMaterials)
                    if (mat != null && mat.HasProperty("_AOStrength") && !aoBack.ContainsKey(mat)) { aoBack[mat] = mat.GetFloat("_AOStrength"); mat.SetFloat("_AOStrength", 0f); }
        yield return new WaitForSeconds(1f);
        for (int i = 0; i < heroes.Count; i++)
        {
            Vector3 front = Quaternion.AngleAxis(28f, Vector3.up) * -camDir;
            Vector3 at = heroes[i].position + Vector3.up * h * 0.5f;
            HideUi();
            Look(at + front * h * 2.3f + Vector3.up * h * 0.25f, at);
            yield return new WaitForSeconds(0.4f);
            Shot($"studio_UltraNoAO_{models[i].name.Replace("(Clone)", "")}");
            yield return new WaitForSeconds(0.4f);
        }
        foreach (var kv in aoBack) kv.Key.SetFloat("_AOStrength", kv.Value);
        QualitySettings.SetQualityLevel(startLevel, true);
        yield return new WaitForSeconds(1f);
        Application.Quit();
    }

    // Ends the game (victory at the summit, a hero without hearts, the timer, or Exit), tries to end it
    // a second time, then checks: one cinematic, Elo changed by exactly +-30 once, results, back to the menu.
    System.Collections.IEnumerator TestEnd()
    {
        yield return new WaitForSeconds(16f);                      // the map fly-over (12 s) and the first turn
        var logic = FindAnyObjectByType<Game_logic>();
        var list = typeof(Game_logic).GetField("players", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(logic) as List<Player>;
        if (logic == null || list == null) { Debug.LogError("ENDTEST FAILED: no game"); yield break; }
        long[] before = list.Select(p => p.Elo).ToArray();
        var endOfGame = typeof(Game_logic).GetMethod("EndOfGame", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        bool victory = endTest == "win";
        EndCinematic.Reason reason = endTest == "win" ? EndCinematic.Reason.Summit : endTest == "hearts" ? EndCinematic.Reason.Hearts : endTest == "exit" ? EndCinematic.Reason.Exit : EndCinematic.Reason.Timer;
        if (victory)
        {
            // The winner stands on the last tile of the main path (the summit).
            tile top = null;
            foreach (var ps in FindObjectsByType<PathSystem>(FindObjectsSortMode.None))
                foreach (var pa in ps.Paths)
                    foreach (var tl in pa.Tiles)
                        if (tl != null && (top == null || tl.transform.position.y > top.transform.position.y)) top = tl;
            Player w = list[1];
            if (top != null) w.transform.position = top.transform.position;
            w.win = true;
            Debug.Log($"TestBoot: {w.Name} put on the summit {w.transform.position}");
        }
        if (reason == EndCinematic.Reason.Hearts) list[2].Health = 0;
        float t0 = Time.realtimeSinceStartup;
        endOfGame.Invoke(logic, new object[] { victory, reason });
        endOfGame.Invoke(logic, new object[] { false, EndCinematic.Reason.Timer });    // second request: must be ignored
        logic.DeathSceneTry();                                                         // third one (online timer path)
        int cinematics = FindObjectsByType<EndCinematic>(FindObjectsSortMode.None).Length;
        long[] after = list.Select(p => p.Elo).ToArray();
        bool eloOk = true;
        for (int i = 0; i < before.Length; i++) eloOk &= after[i] - before[i] == (victory ? 30 : -30);
        Debug.Log($"TestBoot: end requested 3 times -> cinematics={cinematics} elo {string.Join(",", before)} -> {string.Join(",", after)} ok={eloOk}");
        bool results = false;
        float resultsAt = 0f;
        while (SceneManager.GetActiveScene().name == "Game Scene" && Time.realtimeSinceStartup - t0 < 120f)
        {
            if (!results && FindObjectsByType<RectTransform>(FindObjectsSortMode.None).Any(r => r.name == "Results"))
            {
                results = true;
                resultsAt = Time.realtimeSinceStartup - t0;
                Debug.Log($"TestBoot: results screen after {resultsAt:0.0} s");
                yield return new WaitForSeconds(2.5f);
                Shot("end_results_" + endTest);
                yield return new WaitForSeconds(1f);
                var cont = FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None).FirstOrDefault(b => b.name == "CONTINUE" || b.name == "Button CONTINUE");
                Debug.Log("TestBoot: presses CONTINUE " + (cont != null));
                cont?.onClick.Invoke();
            }
            yield return null;
        }
        yield return new WaitForSeconds(2f);
        bool menu = SceneManager.GetActiveScene().name == "Main Menu";
        bool ok = cinematics == 1 && eloOk && results && menu && !EndCinematic.Running;
        Debug.Log($"ENDTEST {(ok ? "OK" : "FAILED")}: {endTest} cinematics={cinematics} eloOk={eloOk} results={results} ({resultsAt:0.0} s) menu={menu}");
        if (FindObjectsByType<GameManager>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length > 1) Debug.LogWarning("ENDTEST: more than one GameManager in the menu");
        yield return new WaitForSeconds(2f);
        Application.Quit();
    }

    // Teleports the first player to 8 places spread over the map, opens the puzzle there, presses Yes,
    // then checks that the puzzle pieces are really on screen and in front of the panel background.
    System.Collections.IEnumerator TestPuzzleEverywhere()
    {
        yield return new WaitForSeconds(12f);
        var player = FindObjectsByType<Player>(FindObjectsSortMode.None).OrderBy(p => p.name).FirstOrDefault();
        var ps = FindAnyObjectByType<PathSystem>();
        var puzzlePrefab = FindObjectsByType<tile>(FindObjectsSortMode.None).Select(t => t.QuizPrefab)
            .FirstOrDefault(q => q != null && q.GetComponent<PuzzleMiniGame>() != null);
        if (player == null || ps == null || puzzlePrefab == null) { Debug.LogError("TestBoot: puzzle test setup failed"); yield break; }
        var spots = new List<(int, int)>();
        var game = new List<(int, int)>();
        for (int s = 0; s < ps.Paths.Count; s++)
            for (int k = 0; k < ps.Paths[s].Tiles.Count; k++)
                if (ps.Paths[s].Tiles[k] != null && ps.Paths[s].Tiles[k].isGameTile) game.Add((s, k));
        for (int i = 0; i < 8; i++) spots.Add(game[(int)((i + 0.5f) / 8f * game.Count)]);
        int ok = 0;
        for (int i = 0; i < spots.Count; i++)
        {
            player.NetTeleport(spots[i].Item1, spots[i].Item2);
            player.Camera.Set_Follow_Camera();
            yield return new WaitForSeconds(3f);
            var go = Instantiate(puzzlePrefab);
            var quiz = go.GetComponent<Quiz>();
            quiz.player = player;
            quiz.StartQuiz();
            yield return new WaitForSeconds(1f);
            var yes = go.GetComponentsInChildren<UnityEngine.UI.Button>(true).FirstOrDefault(btn => btn.name == "Yes");
            if (yes != null) yes.onClick.Invoke();
            yield return new WaitForSeconds(2f);
            var cam = Camera.main;
            var canvas = go.GetComponentsInChildren<Canvas>(true).FirstOrDefault(c => c.renderMode == RenderMode.ScreenSpaceCamera);
            float plane = canvas != null ? canvas.planeDistance : 0f;
            int total = 0, visible = 0;
            // Old version: 3D quads. They are seen only between the near plane and the panel background.
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(false))
            {
                total++;
                Vector3 v = cam.WorldToViewportPoint(r.bounds.center);
                if (v.x > 0f && v.x < 1f && v.y > 0f && v.y < 1f && v.z > cam.nearClipPlane && v.z < plane) visible++;
            }
            // New version: UI images. They are seen when inside the screen and textured.
            foreach (var img in go.GetComponentsInChildren<UnityEngine.UI.RawImage>(false))
            {
                if (!img.name.StartsWith("Piece")) continue;
                total++;
                Vector3 sp = RectTransformUtility.WorldToScreenPoint(canvas != null ? canvas.worldCamera : null, img.rectTransform.position);
                if (img.texture != null && sp.x > 0 && sp.x < Screen.width && sp.y > 0 && sp.y < Screen.height) visible++;
            }
            bool good = total > 0 && visible == total;
            var pm = go.GetComponentInChildren<PuzzleManager>(true);
            string info = "";
            var modeProp = pm != null ? pm.GetType().GetProperty("Mode") : null;
            if (modeProp != null) info = $" mode={modeProp.GetValue(pm)} picture={pm.GetType().GetProperty("ImageName").GetValue(pm)}";
            if (good) ok++;
            Debug.Log($"TestBoot: PUZZLE-CHECK spot {i} tile={spots[i].Item1}:{spots[i].Item2} cam={cam.transform.position} near={cam.nearClipPlane:F2} plane={plane:F2} pieces visible {visible}/{total}{info} -> {(good ? "OK" : "EMPTY/BROKEN")}");
            Shot($"puzzle_spot{i}");
            yield return new WaitForSeconds(0.5f);
            bool ended = false;
            quiz.EndQuiz.AddListener(() => ended = true);
            int hpBefore = player.Health;
            if (modeProp != null && i % 4 != 3)
            {
                // Solve it by clicking the pieces like a player (checks the win and the heart reward).
                yield return StartCoroutine(SolvePuzzle(pm));
                float t0 = Time.realtimeSinceStartup;
                while (!ended && Time.realtimeSinceStartup - t0 < 8f) yield return null;
                Debug.Log($"TestBoot: PUZZLE-SOLVE spot {i} ended={ended} hp {hpBefore} -> {player.Health} {(ended && player.Health == hpBefore + 1 ? "OK" : "FAIL")}");
            }
            else if (modeProp != null)
            {
                // Time out: the timer runs out (checks the lose path).
                pm.GetType().GetField("gameTime", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(pm, 0.5f);
                float t0 = Time.realtimeSinceStartup;
                while (!ended && Time.realtimeSinceStartup - t0 < 8f) yield return null;
                Debug.Log($"TestBoot: PUZZLE-TIMEOUT spot {i} ended={ended} hp {hpBefore} -> {player.Health} {(ended && player.Health == hpBefore ? "OK" : "FAIL")}");
            }
            else
            {
                var skip = quiz.GetType().GetMethod("Skip");
                if (skip != null) skip.Invoke(quiz, null);
                yield return new WaitForSeconds(1.5f);
            }
            Destroy(go);
            yield return new WaitForSeconds(0.5f);
        }
        Debug.Log($"TestBoot: PUZZLE-CHECK done {ok}/{spots.Count} spots OK");
    }

    // Opens each different side quest / special tile of the map for the first player,
    // takes a screenshot, then finishes it (Skip, or the left cave path).
    System.Collections.IEnumerator TestSideQuests()
    {
        yield return new WaitForSeconds(15f);
        var player = FindObjectsByType<Player>(FindObjectsSortMode.None).OrderBy(p => p.name).FirstOrDefault();
        var prefabs = FindObjectsByType<tile>(FindObjectsSortMode.None)
            .Select(t => t.QuizPrefab).Where(q => q != null && q.GetComponent<Quiz>() != null && !(q.GetComponent<Quiz>() is NormalQuiz))
            .Distinct().ToList();
        Debug.Log("TestBoot: side quests found: " + string.Join(", ", prefabs.Select(q => q.name + "(" + q.GetComponent<Quiz>().GetType().Name + ")")));
        foreach (var prefab in prefabs)
        {
            var go = Instantiate(prefab);
            var quiz = go.GetComponent<Quiz>();
            quiz.player = player;
            bool ended = false;
            quiz.EndQuiz.AddListener(() => ended = true);
            string kind = quiz.GetType().Name;
            Debug.Log("TestBoot: side quest start " + kind);
            quiz.StartQuiz();
            yield return new WaitForSeconds(3f);
            Shot("side_" + kind);
            // Mini-games with a "Yes / No" panel: press Yes and look at the game itself.
            var yes = go.GetComponentsInChildren<UnityEngine.UI.Button>(true).FirstOrDefault(btn => btn.name == "Yes");
            if (yes != null)
            {
                CursorSpotlightController.TestPointer = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
                yes.onClick.Invoke();
                yield return new WaitForSeconds(2.5f);
                Shot("side_" + kind + "_play");
                CursorSpotlightController.TestPointer = null;
            }
            var skip = quiz.GetType().GetMethod("Skip");
            if (skip != null) skip.Invoke(quiz, null);
            else if (quiz is CaveScript)
            {
                var left = (Select_button)typeof(CaveScript).GetField("ButtonLeft", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(quiz);
                left.click_event.Invoke();
            }
            float t0 = Time.realtimeSinceStartup;
            while (!ended && Time.realtimeSinceStartup - t0 < 12f) yield return null;
            Debug.Log($"TestBoot: side quest {kind} ended={ended} hp={player.Health}");
            Destroy(go);
            yield return new WaitForSeconds(1.5f);
        }
        Debug.Log("TestBoot: side quests done");
    }

    // Calls the real game effects on the 4 players (the Knight may block traps with his shield),
    // and shows the events that need a special moment of the game, then takes screenshots.
    System.Collections.IEnumerator TestNotifications()
    {
        yield return new WaitForSeconds(12f);
        var ps = FindObjectsByType<Player>(FindObjectsSortMode.None).OrderBy(p => p.name).ToList();
        int before = GameNotify.Shown;
        var steps = new List<(string, System.Action)>();
        foreach (var p in ps)
        {
            var pl = p;
            steps.Add(("refresh_" + pl.Name, () => pl.RefreshCooldown()));
            steps.Add(("heart_" + pl.Name, () => pl.HealthBuff(1, "Puzzle solved!")));
            steps.Add(("trap_" + pl.Name, () => pl.HealthDebuff(1, "A hidden trap!")));
        }
        steps.Add(("dizzy", () => ps[1].SetDizzy(1)));
        steps.Add(("speed", () => ps[2].SetSpeedBuff(2)));
        steps.Add(("witch", () => GameNotify.Show(NotifyKind.Power, "Mysterious Spell", ps[1].Name + " has cast a mysterious spell! One false answer is now cursed...", "witch", "icon_witch")));
        steps.Add(("help", () => GameNotify.Show(NotifyKind.Event, "Helping Hand", ps[0].Name + " gives one of their hearts to " + ps[3].Name + ".", GameNotify.PortraitOf(ps[0]), "icon_help")));
        steps.Add(("eruption", () => GameNotify.Show(NotifyKind.Event, "ERUPTION!", "Time is up: the volcano erupts and the lava covers the island!", null, "icon_volcano")));
        int k = 0;
        foreach (var (name, act) in steps)
        {
            if (name == "dizzy") yield return new WaitForSeconds(16f);   // let the 12 first cards leave the screen
            try { act(); } catch (System.Exception e) { Debug.LogError("TestBoot: notify step " + name + " failed: " + e); }
            yield return new WaitForSeconds(0.9f);
            if (k++ % 3 == 2) Shot("notify_" + name);
        }
        Shot("notify_end");
        yield return new WaitForSeconds(5f);
        Debug.Log($"TestBoot: NOTIFY done, {GameNotify.Shown - before} cards shown for {steps.Count} effects");
    }

    // Plays many games through the real ChallengeDirector with the real tile mix of a game
    // (6 % puzzle, 4 % bonus, 3 % trap, about 2 % fixed maze/potion/cave tiles, the rest quizzes) and checks:
    //  * puzzles: at most 2 per player, never closer than 4 stops;
    //  * side quests: every player with 8 stops or more has played at least 2, and the quests the
    //    director adds never come less than 3 stops after the previous side quest.
    System.Collections.IEnumerator TestDirector()
    {
        yield return new WaitForSeconds(12f);
        var gm = FindObjectsByType<GameManager>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
        var quizzes = (List<GameObject>)typeof(GameManager).GetField("QuizesPrefabs",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(gm);
        GameObject puzzle = null, maze = null, buff = null, trap = null;
        foreach (var ps in FindObjectsByType<PathSystem>(FindObjectsSortMode.None))
            foreach (var path in ps.Paths)
                foreach (var tile in path.Tiles)
                {
                    var q = tile != null ? tile.QuizPrefab : null;
                    if (q == null) continue;
                    if (puzzle == null && q.GetComponent<PuzzleMiniGame>() != null) puzzle = q;
                    if (maze == null && q.GetComponent<MazeMiniGame>() != null) maze = q;
                    if (buff == null && q.GetComponent<BuffTiles>() != null) buff = q;
                    if (trap == null && q.GetComponent<DebuffTiles>() != null) trap = q;
                }
        if (puzzle == null || maze == null) { Debug.LogError("DIRECTOR: puzzle or maze tile missing on the map"); yield break; }
        ChallengeDirector.Quiet = true;
        int games = 500, worstPuzzles = 0, puzzleCooldownBroken = 0, gapBroken = 0, under2 = 0, checkedPlayers = 0, shortUnder2 = 0, shortPlayers = 0;
        var dist = new int[6];
        var kinds = new Dictionary<string, int>();
        for (int g = 0; g < games; g++)
        {
            int stopsPerPlayer = Random.Range(4, 25);           // short and long games
            ChallengeDirector.Reset(quizzes, 4, puzzle);
            var lastSide = new int[4]; var lastPuzzle = new int[4];
            for (int p = 0; p < 4; p++) { lastSide[p] = -100; lastPuzzle[p] = -100; }
            for (int stop = 1; stop <= stopsPerPlayer; stop++)
                for (int p = 0; p < 4; p++)
                {
                    float roll = Random.value;
                    GameObject tile = roll < 0.06f ? puzzle : roll < 0.10f ? buff : roll < 0.13f ? trap : roll < 0.15f ? maze : quizzes[Random.Range(0, quizzes.Count)];
                    var got = ChallengeDirector.Resolve(p, "P" + p, tile);
                    if (!ChallengeDirector.IsSideQuest(got)) continue;
                    bool added = got != tile;     // the director put it there (not a map tile)
                    if (added && stop - lastSide[p] < ChallengeDirector.MinGap) gapBroken++;
                    lastSide[p] = stop;
                    if (ChallengeDirector.IsPuzzle(got))
                    {
                        if (stop - lastPuzzle[p] <= ChallengeDirector.CooldownStops) puzzleCooldownBroken++;
                        lastPuzzle[p] = stop;
                    }
                    string k = ChallengeDirector.TypeName(got);
                    kinds[k] = (kinds.TryGetValue(k, out int c) ? c : 0) + 1;
                }
            for (int p = 0; p < 4; p++)
            {
                int n = ChallengeDirector.SideQuestsOf(p);
                worstPuzzles = Mathf.Max(worstPuzzles, ChallengeDirector.PuzzlesOf(p));
                dist[Mathf.Min(n, 5)]++;
                if (stopsPerPlayer >= ChallengeDirector.GuaranteeStops) { checkedPlayers++; if (n < ChallengeDirector.MinSideQuests) under2++; }
                else { shortPlayers++; if (n < ChallengeDirector.MinSideQuests) shortUnder2++; }
            }
        }
        ChallengeDirector.Quiet = false;
        Debug.Log($"DIRECTOR: {games} games x 4 players, 4 to 24 stops each, real tile mix");
        Debug.Log($"DIRECTOR: side quests per player 0/1/2/3/4/5+ = {string.Join("/", dist)}; players with >= {ChallengeDirector.GuaranteeStops} stops under 2 side quests: {under2}/{checkedPlayers}; short games (< {ChallengeDirector.GuaranteeStops} stops) under 2: {shortUnder2}/{shortPlayers}");
        Debug.Log($"DIRECTOR: kinds {string.Join(", ", kinds.OrderByDescending(k => k.Value).Select(k => k.Key + "=" + k.Value))}");
        Debug.Log($"DIRECTOR: max puzzles for one player={worstPuzzles} (limit {ChallengeDirector.MaxPuzzlesPerPlayer}), puzzle cooldown broken={puzzleCooldownBroken}, added quests closer than {ChallengeDirector.MinGap} stops={gapBroken}");
        bool ok = worstPuzzles <= ChallengeDirector.MaxPuzzlesPerPlayer && puzzleCooldownBroken == 0 && gapBroken == 0 && under2 == 0;
        Debug.Log(ok ? "DIRECTOR: OK" : "DIRECTOR: FAILED");
        ChallengeDirector.Reset(quizzes, FindObjectsByType<Player>(FindObjectsSortMode.None).Length, puzzle);
    }

    // Opens each new side quest twice for the first player: once played perfectly (must be won and give
    // its reward), once left alone (must end as lost by its own timers), and checks that the turn goes on.
    System.Collections.IEnumerator TestNewSideQuests()
    {
        yield return new WaitForSeconds(14f);
        var player = FindObjectsByType<Player>(FindObjectsSortMode.None).OrderBy(p => p.name).First();
        int ok = 0, total = 0;
        foreach (var template in ChallengeDirector.RuntimeTemplates)
        {
            foreach (bool autoWin in new[] { true, false })
            {
                total++;
                int hp = player.Health, cd = player.abilityCooldown;
                if (!autoWin) player.abilityCooldown = Mathf.Max(1, player.abilityMaxcooldown);
                var go = Instantiate(template);
                var q = go.GetComponent<RuntimeSideQuest>();
                q.AutoWin = autoWin;
                q.player = player;
                bool ended = false;
                q.EndQuiz.AddListener(() => ended = true);
                q.StartQuiz();
                float t = 0f;
                int shot = 0;
                while (!ended && t < 60f)
                {
                    t += Time.deltaTime;
                    if (shot == 0 && t > 3.5f) { Shot("sq_" + q.QuestName.Replace(" ", "") + (autoWin ? "_win" : "_lose")); shot = 1; }
                    yield return null;
                }
                bool good = ended && q.Won == autoWin;
                string reward = $"hp {hp}->{player.Health}, cooldown {cd}->{player.abilityCooldown}";
                Debug.Log($"SIDEQUEST-TEST {q.QuestName} autoWin={autoWin}: ended={ended} won={q.Won} after {t:0.0}s, {reward} -> {(good ? "OK" : "FAILED")}");
                if (good) ok++;
                Destroy(go);
                yield return new WaitForSeconds(2f);
            }
        }
        Debug.Log($"SIDEQUEST-TEST done {ok}/{total} OK");
    }

    // Writes the position of the houses, villagers, path tiles and landmarks, then takes a top view
    // and views of the volcano from 4 sides (used to place the camera shots of the intro).
    System.Collections.IEnumerator ProbeMap()
    {
        yield return new WaitForSeconds(6f);
        var cam = Camera.main;
        foreach (var b in cam.GetComponents<Behaviour>()) if (b.GetType().Name.Contains("Cinemachine")) b.enabled = false;
        foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None)) if (c.isRootCanvas && c.renderMode != RenderMode.WorldSpace) c.enabled = false;
        var sb = new System.Text.StringBuilder();
        void P(string kind, string name, Vector3 p) => sb.AppendLine($"{kind}|{name}|{p.x:F2}|{p.y:F2}|{p.z:F2}");
        foreach (var tr in FindObjectsByType<Transform>(FindObjectsSortMode.None))
        {
            string n = tr.name.ToLowerInvariant();
            if (n.StartsWith("house") || n.Contains("view point") || n.Contains("npc") || n == "volcano" || n == "village" || n == "emitter" || n == "focus" || n.Contains("campfire") || n.Contains("windmill") || n.Contains("well") || n.Contains("market") || n.Contains("castle") || n.Contains("bridge") || n.Contains("tower"))
                P("obj", tr.name, tr.position);
        }
        foreach (var a in FindObjectsByType<Animator>(FindObjectsSortMode.None))
            P("anim", a.name + "/" + (a.runtimeAnimatorController != null ? a.runtimeAnimatorController.name : "-") + "/" + a.isHuman, a.transform.position);
        var ps = FindAnyObjectByType<PathSystem>();
        var all = new Bounds();
        bool first = true;
        if (ps != null)
            for (int s = 0; s < ps.Paths.Count; s++)
                for (int k = 0; k < ps.Paths[s].Tiles.Count; k++)
                {
                    var tl = ps.Paths[s].Tiles[k];
                    if (tl == null) continue;
                    if (first) { all = new Bounds(tl.transform.position, Vector3.one); first = false; } else all.Encapsulate(tl.transform.position);
                    if (k % 3 == 0 || k == ps.Paths[s].Tiles.Count - 1) P("tile", s + ":" + k, tl.transform.position);
                }
        var vol = GameObject.Find("Volcano");
        if (vol != null && vol.TryGetComponent(out Renderer vr)) sb.AppendLine($"bounds|Volcano|{vr.bounds.min.x:F1}|{vr.bounds.min.y:F1}|{vr.bounds.min.z:F1}|{vr.bounds.max.x:F1}|{vr.bounds.max.y:F1}|{vr.bounds.max.z:F1}");
        all.Expand(12f);
        cam.orthographic = true;
        cam.orthographicSize = Mathf.Max(all.extents.z, all.extents.x / cam.aspect) * 1.05f;
        cam.farClipPlane = 2000f;
        cam.transform.SetPositionAndRotation(all.center + Vector3.up * 300f, Quaternion.Euler(90f, 0f, 0f));
        sb.AppendLine($"cam|{all.center.x:F2}|{all.center.z:F2}|{cam.orthographicSize:F2}|{cam.aspect:F4}|{Screen.width}|{Screen.height}");
        System.IO.File.WriteAllText(probePrefix + "_points.txt", sb.ToString());
        yield return null;
        ScreenCapture.CaptureScreenshot(probePrefix + "_top.png");
        yield return new WaitForSeconds(0.5f);
        cam.orthographic = false;
        cam.fieldOfView = 50f;
        var emitter = GameObject.Find("Emitter");
        Vector3 crater = emitter != null ? emitter.transform.position : all.center;
        for (int i = 0; i < 4; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, i * 90f, 0f) * Vector3.forward;
            cam.transform.position = crater + dir * 22f + Vector3.up * 6f;
            cam.transform.LookAt(crater + Vector3.down * 3f);
            yield return null;
            ScreenCapture.CaptureScreenshot($"{probePrefix}_side{i * 90}.png");
            yield return new WaitForSeconds(0.5f);
        }
        Debug.Log("TestBoot: probe done");
        Application.Quit();
    }

    static Rect ScreenRect(RectTransform rt)
    {
        var c = new Vector3[4];
        rt.GetWorldCorners(c);   // overlay canvas: world = screen pixels
        return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
    }

    static float Overlap(Rect a, Rect b)
    {
        float w = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
        float h = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
        return (w > 0 && h > 0) ? w * h : 0f;
    }

    static RectTransform FindRect(GameObject root, string name) =>
        root.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(r => r.name == name);

    // Shows a general quiz with a short, a long and a very long question at many window sizes,
    // and checks: question text fully inside its bubble and the screen, no overlap with the timer
    // or the QUIZ logo, answers on screen and readable, score and Witch button on screen.
    System.Collections.IEnumerator TestQuizLayout()
    {
        yield return new WaitForSeconds(12f);
        var gm = FindObjectsByType<GameManager>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
        var prefabs = (List<GameObject>)typeof(GameManager).GetField("QuizesPrefabs",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(gm);
        var prefab = prefabs.FirstOrDefault(p => p != null && p.name.StartsWith("General", System.StringComparison.OrdinalIgnoreCase));
        var player = FindObjectsByType<Player>(FindObjectsSortMode.None).FirstOrDefault();
        var go = Instantiate(prefab);
        var quiz = go.GetComponent<Quiz>();
        quiz.player = player;
        quiz.StartQuiz();
        yield return new WaitForSeconds(3f);
        // Freeze the question timer so the quiz stays on screen during the whole test.
        var mgr = go.GetComponentInChildren<NormalQuizManager>(true);
        var ie = typeof(NormalQuizManager).GetField("IE_StartTimer", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(mgr) as System.Collections.IEnumerator;
        if (ie != null) mgr.StopCoroutine(ie);
        var ui = go.GetComponentInChildren<UIManager>(true);
        var update = typeof(UIManager).GetMethod("UpdateQuestionUI", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var witch = FindRect(go, "WitchButton");
        if (witch != null) witch.gameObject.SetActive(true);   // shown for the Witch only; checked here too
        var questions = new[]
        {
            ("short", "What is the capital of Algeria?", new[] { "Algiers", "Oran", "Constantine", "Annaba" }),
            ("long", "In March 1962, agreements signed in a French spa town led to the ceasefire that ended the Algerian War. What is the name of these agreements?", new[] { "The Evian Accords", "The Treaty of Versailles", "The Tafna Treaty", "The Soummam Platform" }),
            ("verylong", "A farmer has 17 sheep, all but 9 run away, then he buys twice as many sheep as he has left, sells 5 of them at the market and finally gives one sheep to each of his 3 neighbours. How many sheep does the farmer have at the end of the day?", new[] { "Nineteen sheep remain with the farmer", "Eleven sheep in the farmer's field at night", "Seventeen sheep, exactly as at the very start", "Nine sheep that never ran away from the farm" }),
        };
        var sizes = new[] { (1920, 1080), (1600, 900), (1366, 768), (1280, 720), (1024, 576), (800, 450), (1280, 800), (1440, 900), (1024, 768), (800, 600), (1280, 1024), (1920, 820) };
        int bad = 0, total = 0;
        foreach (var (w, h) in sizes)
        {
            Screen.SetResolution(w, h, FullScreenMode.Windowed);
            yield return new WaitForSeconds(1.2f);
            foreach (var (label, text, answers) in questions)
            {
                var q = Question.FromNet("layout_" + label, text, answers, new[] { 0 }, 5, 25, false);
                update.Invoke(ui, new object[] { q });
                yield return null;
                yield return null;
                Canvas.ForceUpdateCanvases();
                var qt = FindRect(go, "Question_Info").GetComponent<TMPro.TextMeshProUGUI>();
                qt.ForceMeshUpdate();
                var b = qt.textBounds;
                Vector3 p0 = qt.transform.TransformPoint(b.min), p1 = qt.transform.TransformPoint(b.max);
                Rect textR = Rect.MinMaxRect(p0.x, p0.y, p1.x, p1.y);
                Rect area = ScreenRect(FindRect(go, "QuestionContentArea"));
                Rect screen = new Rect(0, 0, Screen.width, Screen.height);
                var timer = FindRect(go, "Timer");
                var logo = FindRect(go, "quiz");
                float timerOv = timer != null && timer.gameObject.activeInHierarchy ? Overlap(textR, ScreenRect(timer)) : 0;
                float logoOv = logo != null && logo.gameObject.activeInHierarchy ? Overlap(textR, ScreenRect(logo)) : 0;
                bool textInside = textR.yMin >= area.yMin - 3 && textR.yMax <= area.yMax + 3 && textR.xMin >= area.xMin - 3 && textR.xMax <= area.xMax + 3;
                bool textOnScreen = textR.xMin >= 0 && textR.xMax <= Screen.width && textR.yMin >= 0 && textR.yMax <= Screen.height;
                var answerObjs = go.GetComponentsInChildren<AnswerData>(false);
                bool answersOk = answerObjs.Length == 4;
                foreach (var a in answerObjs)
                {
                    Rect ar = ScreenRect(a.Rect);
                    var at = a.GetComponentInChildren<TMPro.TextMeshProUGUI>();
                    if (at != null) at.ForceMeshUpdate();
                    if (Overlap(ar, area) > 1 || ar.yMin < 0 || ar.xMax > Screen.width || ar.xMin < 0 || (at != null && at.isTextOverflowing)) answersOk = false;
                }
                var score = FindRect(go, "ScoreCounter");
                Rect table = ScreenRect(FindRect(go, "QuizTableBG"));
                bool scoreOk = score == null || (Overlap(ScreenRect(score), table) < 1 && ScreenRect(score).xMin >= 0 && ScreenRect(score).xMin < Screen.width - 20);
                bool witchOk = witch == null || (Overlap(ScreenRect(witch), table) < 1 && ScreenRect(witch).xMin >= -1);
                bool logoOnScreen = logo == null || !logo.gameObject.activeInHierarchy || ScreenRect(logo).xMin >= -2;
                bool ok = timerOv < 1 && logoOv < 1 && textInside && textOnScreen && !qt.isTextOverflowing && answersOk && scoreOk && witchOk && logoOnScreen;
                total++;
                if (!ok) bad++;
                Debug.Log($"TestBoot: LAYOUT {Screen.width}x{Screen.height} {label}: font={qt.fontSize:F0} timerOverlap={timerOv:F0}px2 logoOverlap={logoOv:F0}px2 textInsideBubble={textInside} textOnScreen={textOnScreen} overflow={qt.isTextOverflowing} answers={answersOk} score={scoreOk} witch={witchOk} logoOnScreen={logoOnScreen} -> {(ok ? "OK" : "PROBLEM")}");
                if (label != "short") Shot($"layout_{Screen.width}x{Screen.height}_{label}");
                yield return new WaitForSeconds(0.4f);
            }
        }
        Debug.Log($"TestBoot: LAYOUT done {total - bad}/{total} OK");
    }

    // Solves the sliding puzzle (shortest solution, breadth-first search) or the swap puzzle
    // (puts each piece in its place), clicking the pieces one by one.
    System.Collections.IEnumerator SolvePuzzle(PuzzleManager pm)
    {
        float t0 = Time.realtimeSinceStartup;
        while (!pm.Ready && Time.realtimeSinceStartup - t0 < 5f) yield return null;
        int[] order = pm.CurrentOrder();
        Shot("puzzle_mixed_" + pm.Mode);
        if (pm.Mode == PuzzleManager.PuzzleMode.Swap)
        {
            for (int slot = 0; slot < order.Length; slot++)
            {
                order = pm.CurrentOrder();
                if (order[slot] == slot) continue;
                int from = System.Array.IndexOf(order, slot);
                pm.ClickSlot(slot);
                yield return new WaitForSeconds(0.15f);
                pm.ClickSlot(from);
                yield return new WaitForSeconds(0.15f);
            }
            yield break;
        }
        string start = string.Join("", order);
        const string goal = "012345678";
        var prev = new Dictionary<string, (string, int)>();   // state -> (previous state, slot clicked)
        var queue = new Queue<string>();
        queue.Enqueue(start);
        prev[start] = (null, -1);
        while (queue.Count > 0 && !prev.ContainsKey(goal))
        {
            string st = queue.Dequeue();
            int e = st.IndexOf('8');
            int er = e / 3, ec = e % 3;
            foreach (int n in new[] { e - 3, e + 3, (ec > 0 ? e - 1 : -1), (ec < 2 ? e + 1 : -1) })
            {
                if (n < 0 || n > 8 || (n == e - 3 && er == 0) || (n == e + 3 && er == 2)) continue;
                char[] c = st.ToCharArray();
                (c[e], c[n]) = (c[n], c[e]);
                string ns = new string(c);
                if (prev.ContainsKey(ns)) continue;
                prev[ns] = (st, n);
                queue.Enqueue(ns);
            }
        }
        if (!prev.ContainsKey(goal)) { Debug.LogError("TestBoot: puzzle has no solution!"); yield break; }
        var clicks = new List<int>();
        for (string st = goal; prev[st].Item1 != null; st = prev[st].Item1) clicks.Add(prev[st].Item2);
        clicks.Reverse();
        Debug.Log($"TestBoot: puzzle {pm.Mode} solved in {clicks.Count} clicks");
        foreach (int slot in clicks)
        {
            pm.ClickSlot(slot);
            yield return new WaitForSeconds(0.12f);
        }
    }

    // Bot: clicks the dice buttons, picks a random path at junctions, answers quizzes at random
    // and closes mini-games after a few seconds. Logs the players every 15 s.
    System.Collections.IEnumerator AutoPlay()
    {
        string[] buttons = { "Roll button", "FullRoll button", "Move Button" };
        float nextLog = 0f, miniGameSince = -1f;
        int shots = 0;
        while (true)
        {
            yield return new WaitForSeconds(1f);
            foreach (var b in FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None))
                if (b.interactable && System.Array.IndexOf(buttons, b.name) >= 0) { Debug.Log("TestBoot: bot clicks " + b.name); b.onClick.Invoke(); }

            var arrows = FindObjectsByType<Select_button>(FindObjectsSortMode.None);
            if (arrows.Length > 0) { Debug.Log("TestBoot: bot picks a path"); arrows[Random.Range(0, arrows.Length)].click_event.Invoke(); }

            var manager = FindObjectsByType<NormalQuizManager>(FindObjectsSortMode.None).FirstOrDefault();
            var answers = FindObjectsByType<AnswerData>(FindObjectsSortMode.None);
            if (manager != null && answers.Length > 0)
            {
                answers[Random.Range(0, answers.Length)].SwitchState();
                yield return new WaitForSeconds(0.4f);
                manager.Accept();
            }

            var other = FindObjectsByType<Quiz>(FindObjectsSortMode.None).FirstOrDefault(q => !(q is NormalQuiz));
            if (other == null) miniGameSince = -1f;
            else if (miniGameSince < 0f) { miniGameSince = Time.realtimeSinceStartup; Shot("minigame_" + other.GetType().Name); }
            else if (Time.realtimeSinceStartup - miniGameSince > 6f)
            {
                Debug.Log("TestBoot: bot ends mini-game " + other.GetType().Name);
                miniGameSince = -1f;
                try { other.EndQuizGame(); } catch (System.Exception e) { Debug.LogWarning("TestBoot: EndQuizGame failed: " + e.Message); }
            }

            if (Time.realtimeSinceStartup >= nextLog)
            {
                nextLog = Time.realtimeSinceStartup + 15f;
                var ps = FindObjectsByType<Player>(FindObjectsSortMode.None).OrderBy(x => x.name);
                Debug.Log("TestBoot: players " + string.Join(" | ", ps.Select(x => $"{x.name}:{x.abilityType} hp={x.Health} elo={x.Elo} win={x.win}")));
                Shot($"turn_{shots++:00}");
            }
        }
    }

    void Shot(string name)
    {
        if (shotPrefix == null) return;
        ScreenCapture.CaptureScreenshot($"{shotPrefix}_{name}.png");
        Debug.Log("TestBoot: screenshot " + name);
    }

    // Opens the quiz of one domain for the first player and answers 3 questions at random.
    System.Collections.IEnumerator TestQuiz()
    {
        yield return new WaitForSeconds(15f);
        var gm = FindObjectsByType<GameManager>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
        var prefabs = (List<GameObject>)typeof(GameManager).GetField("QuizesPrefabs",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(gm);
        var prefab = prefabs.FirstOrDefault(p => p != null && p.name.StartsWith(quizCategory, System.StringComparison.OrdinalIgnoreCase));
        var player = FindObjectsByType<Player>(FindObjectsSortMode.None).FirstOrDefault();
        Debug.Log($"TestBoot: quiz prefab={(prefab != null ? prefab.name : "none")} player={(player != null ? player.name : "none")}");
        if (prefab == null || player == null) yield break;
        var go = Instantiate(prefab);
        var quiz = go.GetComponent<Quiz>();
        quiz.player = player;
        quiz.StartQuiz();
        var manager = go.GetComponentInChildren<NormalQuizManager>(true);
        for (int i = 0; i < 3; i++)
        {
            yield return new WaitForSeconds(2.5f);
            Shot($"quiz{i}_question");
            var answers = FindObjectsByType<AnswerData>(FindObjectsSortMode.None);
            if (answers.Length > 0) answers[Random.Range(0, answers.Length)].SwitchState();
            yield return new WaitForSeconds(0.5f);
            manager.Accept();
            yield return new WaitForSeconds(0.5f);
            Shot($"quiz{i}_colors");
            yield return new WaitForSeconds(0.8f);
            Shot($"quiz{i}_result");
            yield return new WaitForSeconds(1.0f);
        }
        yield return new WaitForSeconds(1.5f);
        Shot("quiz_final");
        Debug.Log($"TestBoot: quiz done, correct={manager.CorrectCount} elo={player.Elo} -> {manager.playerELO:F0}");
    }

    System.Collections.IEnumerator Click(string buttonName)
    {
        var b = FindObjectsByType<UnityEngine.UI.Button>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .FirstOrDefault(x => x.name == buttonName && x.interactable);
        Debug.Log($"TestBoot: click '{buttonName}' -> {(b != null ? "ok" : "not found")}");
        if (b != null) b.onClick.Invoke();
        yield return new WaitForSeconds(1f);
    }

    static readonly float[] ShotTimes = { 8f, 20f, 35f };
    static readonly float[] PlayShotTimes = { 3f, 10f, 20f, 30f, 40f, 55f, 70f };
    int nextShot;
    bool playing;

    void LateUpdate()
    {
        if (shotPrefix == null || (play && !playing)) return;
        var times = play ? PlayShotTimes : ShotTimes;
        if (nextShot >= times.Length) return;
        if (Time.realtimeSinceStartup - shotBase < times[nextShot]) return;
        string path = $"{shotPrefix}_{(int)times[nextShot]}s.png";
        ScreenCapture.CaptureScreenshot(path);
        Debug.Log("TestBoot: screenshot " + path);
        nextShot++;
    }

    float t; int frames; int applied;
    // Profiler counters that are available in release builds.
    Unity.Profiling.ProfilerRecorder mainThread, renderThread, waitGpu, batches, setPass, tris;

    void OnEnable()
    {
        QualitySettings.vSyncCount = 0;      // measure real speed, not the screen refresh steps
        Application.targetFrameRate = -1;
        mainThread = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Internal, "Main Thread", 30);
        renderThread = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Internal, "Render Thread", 30);
        waitGpu = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Gfx.WaitForPresentOnGfxThread", 30);
        batches = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Batches Count");
        setPass = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "SetPass Calls Count");
        tris = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Triangles Count");
    }

    static double AvgMs(Unity.Profiling.ProfilerRecorder r)
    {
        if (!r.Valid || r.Count == 0) return -1;
        double s = 0;
        for (int i = 0; i < r.Count; i++) s += r.GetSample(i).Value;
        return s / r.Count / 1e6; // ns -> ms
    }

    void Update()
    {
        // Re-apply a few times: some systems spawn their objects a bit after scene load.
        if (applied < 5 && Time.frameCount % 30 == 0) { Apply(); applied++; }

        t += Time.unscaledDeltaTime; frames++;
        if (t >= 5f)
        {
            Debug.Log($"TestBoot: FPS {frames / t:F1}  main={AvgMs(mainThread):F1}ms render={AvgMs(renderThread):F1}ms waitGPU={AvgMs(waitGpu):F1}ms " +
                      $"batches={batches.LastValue} setpass={setPass.LastValue} tris={tris.LastValue:N0} scene={SceneManager.GetActiveScene().name}");
            t = 0; frames = 0;
        }
    }

    void Apply()
    {
        if (noShadows) QualitySettings.shadows = ShadowQuality.Disable;
        if (disable.Length == 0) return;
        int n = 0;
        foreach (var b in FindObjectsByType<Behaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (b == this || !b.enabled) continue;
            var name = b.GetType().FullName;
            if (disable.Any(d => name.IndexOf(d, System.StringComparison.OrdinalIgnoreCase) >= 0))
            { b.enabled = false; n++; }
        }
        if (n > 0) Debug.Log($"TestBoot: disabled {n} components");
    }
}
