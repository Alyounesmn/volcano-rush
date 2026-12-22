// Volcano Rush - intro cinematic, shown before the main menu.
//
// Story: a peaceful village at the foot of a sleeping volcano. The volcano wakes up and erupts,
// the villagers flee. Four heroes appear one by one (Knight, Witch, Jester, Werewolf), gather
// and set off for the summit. Then the title VOLCANO RUSH, and the main menu.
//
// How it is made: it is played live in the real game map ("Game Scene") with the real character
// models and animations, the real eruption effects of the map (LoseCinematic: fireballs and lava)
// and the game's own sounds and music. This script drives the camera (Cinemachine is switched off
// while it plays), the subtitles, the letterbox bars, the hero cards and the title.
//
// - Played once, at the first launch (PlayerPrefs "VolcanoRush.IntroSeen"). The "WATCH INTRO"
//   button of the main menu plays it again.
// - Skip at any time: SKIP button, Escape, Space or Enter.
// - Never played in batch mode, in the automatic tests (-testplay, -loadscene) or by the online
//   test arguments (-netserver, -nethost, -netjoin), nor with -nointro.
// - Tests: -intro forces it, -introshots C:/dir/prefix saves a screenshot in every shot,
//   -introquit closes the game when it ends, -introskipat 12 presses "skip" after 12 seconds.
// - The narrator (NarratorVoice, deep "anime narrator" voice) reads the subtitles; the music is
//   lowered while he speaks. -nonarrator keeps only the subtitles.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class IntroCinematic : MonoBehaviour
{
	private const string SeenKey = "VolcanoRush.IntroSeen";

	public static bool Playing { get; private set; }

	private static string shotPrefix;

	private static bool quitAfter;

	private static float skipAt = -1f;

	// ---------- UI ----------
	private Image black, tint, barTop, barBottom;

	private TextMeshProUGUI subtitle, heroName, heroLine;

	private CanvasGroup subtitleGroup, heroGroup, logoGroup, skipGroup;

	private RectTransform logoRt;

	private TMP_FontAsset titleFont, textFont;

	// ---------- audio ----------
	private readonly Dictionary<string, AudioSource> tracks = new Dictionary<string, AudioSource>();

	private AudioSource sfx;

	private NarratorVoice narrator;

	// Volume asked for each music / ambience track; the narrator's duck multiplies it.
	private readonly Dictionary<AudioSource, float> levels = new Dictionary<AudioSource, float>();

	private static readonly string[] Lines = { "open1", "open2", "open3", "village1", "village2", "wake", "erupt", "flee1", "flee2", "hero_knight", "hero_witch", "hero_jester", "hero_werewolf", "together1", "together2", "title" };

	// ---------- scene ----------
	private Camera cam;

	private float shake;

	private Vector3 camPos;

	private Quaternion camRot;

	private Vector3 crater, village, stage, toCrater, side;

	private float heroHeight = 1f;

	private GameObject lose;

	private readonly List<Transform> heroes = new List<Transform>();

	private readonly List<Animator> heroAnims = new List<Animator>();

	private bool fleeing, walking, skipping;

	private float t0;

	private bool started;

	private Coroutine story;

	private Scene menuScene;

	// ======================================================================
	// Start-up
	// ======================================================================

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Boot()
	{
		string[] args = System.Environment.GetCommandLineArgs();
		bool force = false;
		for (int i = 0; i < args.Length; i++)
		{
			if (args[i] == "-intro")
			{
				force = true;
			}
			if (args[i] == "-introquit")
			{
				quitAfter = true;
			}
			if (args[i] == "-introshots" && i + 1 < args.Length)
			{
				shotPrefix = args[i + 1];
			}
			if (args[i] == "-introskipat" && i + 1 < args.Length)
			{
				float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out skipAt);
			}
		}
		SceneManager.sceneLoaded += (s, m) => { if (s.name == "Main Menu") IntroButton.Add(); };
		if (SceneManager.GetActiveScene().name != "Main Menu")
		{
			return;
		}
		IntroButton.Add();
		if (!force)
		{
			string[] noIntro = { "-testplay", "-loadscene", "-netserver", "-nethost", "-netjoin", "-nointro", "-testshot" };
			if (Application.isBatchMode || args.Any((string a) => noIntro.Contains(a)))
			{
				return;
			}
			if (PlayerPrefs.GetInt(SeenKey, 0) == 1)
			{
				Debug.Log("Intro: already seen, straight to the menu (WATCH INTRO replays it)");
				return;
			}
		}
		Play();
	}

	public static void Play()
	{
		if (Playing)
		{
			return;
		}
		Playing = true;
		GameObject go = new GameObject("IntroCinematic");
		DontDestroyOnLoad(go);
		go.AddComponent<IntroCinematic>();
	}

	private void Start()
	{
		Debug.Log("Intro: start");
		menuScene = SceneManager.GetActiveScene();
		AudioListener.pause = true;     // silences the menu and the map; our own sources ignore the pause
		Time.timeScale = 1f;
		BuildUI();
		sfx = NewSource("sfx", 1f, false);
		narrator = new NarratorVoice(gameObject);
		narrator.Preload(Lines);   // before the map loads (a Resources.Load would wait for it)
		story = StartCoroutine(Story());
	}

	private void Update()
	{
		if (skipping)
		{
			return;
		}
		bool key = Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return);
		if (key || (skipAt > 0f && started && Time.time - t0 > skipAt))
		{
			Skip();
		}
		if (fleeing)
		{
			foreach (Runner r in runners)
			{
				if (r.t != null)
				{
					r.t.position += r.dir * r.speed * Time.deltaTime;
				}
			}
		}
		if (walking)
		{
			foreach (Transform h in heroes)
			{
				h.position += h.forward * heroHeight * 0.9f * Time.deltaTime;
			}
		}
	}

	private void LateUpdate()
	{
		if (narrator != null)
		{
			float duck = narrator.Duck();
			foreach (KeyValuePair<AudioSource, float> kv in levels)
			{
				if (kv.Key != null)
				{
					kv.Key.volume = kv.Value * duck;
				}
			}
		}
		if (cam == null)
		{
			return;
		}
		Vector3 p = camPos;
		Quaternion r = camRot;
		if (shake > 0f)
		{
			float tt = Time.time * 18f;
			Vector3 n = new Vector3(Mathf.PerlinNoise(tt, 0.1f) - 0.5f, Mathf.PerlinNoise(0.3f, tt) - 0.5f, Mathf.PerlinNoise(tt, 0.7f) - 0.5f);
			p += n * shake * heroHeight * 0.35f;
			r *= Quaternion.Euler(n.y * shake * 2.2f, n.x * shake * 2.2f, n.z * shake * 1.2f);
		}
		cam.transform.SetPositionAndRotation(p, r);
	}

	private void Skip()
	{
		if (skipping)
		{
			return;
		}
		Debug.Log("Intro: skipped at " + (Time.time - t0).ToString("0.0") + " s");
		skipping = true;
		narrator?.Stop();
		if (story != null)
		{
			StopCoroutine(story);
		}
		StartCoroutine(Finish());
	}

	// ======================================================================
	// The story
	// ======================================================================

	private IEnumerator Story()
	{
		t0 = Time.time;
		started = true;
		// 0. Black screen while the island loads (a few seconds on a small PC): the opening lines.
		string[] opening = { "Far away... in the middle of a burning sea...", "...lies an island, where a giant sleeps.", "Nobody remembers the last time it woke up..." };
		AsyncOperation load = SceneManager.LoadSceneAsync("Game Scene", LoadSceneMode.Single);
		float waitStart = Time.time;
		int line = 0;
		float nextLine = 0f;
		bool prepared = false;
		// The narrator tells the 3 lines even when the map loads fast; the map is prepared as soon as it is there.
		while (!load.isDone || line < opening.Length)
		{
			if (Time.time - waitStart >= nextLine && line < opening.Length)
			{
				AudioClip v = narrator.Clip("open" + (line + 1));
				StartCoroutine(Say(opening[line], 2.6f, 0f, "open" + (line + 1)));
				line++;
				nextLine += v != null ? Mathf.Max(3.6f, v.length - 0.8f + 0.7f) : 3.6f;
			}
			if (load.isDone && !prepared)
			{
				yield return null;
				prepared = true;
				if (!Prepare())
				{
					Debug.LogError("Intro: the map is missing something, going to the menu");
					StartCoroutine(Finish());
					yield break;
				}
			}
			yield return null;
		}
		if (!prepared)
		{
			yield return null;
			if (!Prepare())
			{
				Debug.LogError("Intro: the map is missing something, going to the menu");
				StartCoroutine(Finish());
				yield break;
			}
		}
		float left = Mathf.Max(3.4f, nextLine - 0.4f) - (Time.time - waitStart);
		if (left > 0f)
		{
			yield return new WaitForSeconds(left);
		}
		Vector3 up = Vector3.up;
		float h = heroHeight;

		// 1. The peaceful village seen from the sea, the volcano behind it.
		Play("village", "intro_village", 0.85f, loop: true, fade: 2f);
		CameraAt(P(-58f, 8.5f, -22f), village + up * 0.5f, 45f);
		StartCoroutine(Fade(black, 1f, 0f, 2.2f));
		StartCoroutine(Bars(true));
		StartCoroutine(Say("There once was a peaceful little village.", 3f, 0.8f, "village1"));
		StartCoroutine(Say("Its people lived happily, at the foot of the sleeping giant.", 3.6f, 4.1f, "village2"));
		yield return Move(P(-50f, 4.5f, -17f), village + up * 0.4f, 45f, 8.5f, "1_village");

		// 2. Village life, then the camera looks up at the volcano and the ground starts to shake.
		CameraAt(P(-41.5f, 2.3f, -14f), P(-38f, 1.9f, -9.5f), 42f);
		Play("drone", "intro_drone", 0.75f, loop: true, fade: 3f);
		StartCoroutine(Say("But one morning... the mountain woke up!", 4f, 1.6f, "wake"));
		yield return Move(P(-41f, 2.2f, -13.3f), P(-37.6f, 1.95f, -9.7f), 42f, 2.4f, "2a_life");
		StartCoroutine(RampShake(0f, 0.3f, 4f));
		StartCoroutine(PlayLater("intro_rumble", 0.9f, 0.2f));
		yield return Move(P(-40.6f, 2.1f, -12.6f), crater + up * 0.6f, 30f, 4.4f, "2b_volcano");

		// 3. The eruption, seen from the north-west.
		Erupt();
		Fade("village", 0f, 2f);
		sfx.PlayOneShot(Clip("intro_boom"), 1f);
		Play("erupt", "intro_erupt", 1f, loop: false, fade: 0f);
		StartCoroutine(Flash(new Color(1f, 0.55f, 0.15f), 0.55f, 1.2f));
		CameraAt(P(-30f, 6.5f, 4.5f), crater + up * 1.5f, 46f);
		shake = 1f;
		StartCoroutine(Say("Fire and lava poured out of the volcano!", 3.6f, 0.6f, "erupt"));
		yield return Move(P(-27.5f, 7f, 2f), crater + up * 2f, 42f, 7f, "3_eruption");

		// 4. Panic in the village: animals and villagers run away from the fire.
		shake = 0.45f;
		tint.color = new Color(1f, 0.3f, 0.05f, 0f);
		StartCoroutine(Fade(tint, 0f, 0.2f, 1.5f));
		Flee();
		CameraAt(P(-47.5f, 2.35f, -11f), P(-38f, 2.7f, -9.5f), 50f);
		StartCoroutine(Say("The villagers ran for their lives. The village was doomed...", 3.6f, 0.4f, "flee1"));
		StartCoroutine(Say("...unless someone dared to climb the volcano!", 3f, 4.3f, "flee2"));
		yield return Move(P(-49.5f, 2.6f, -11.6f), P(-38f, 3.2f, -9.5f), 50f, 7.6f, "4_panic");

		// 5. The heroes, one by one, the volcano behind them.
		fleeing = false;
		foreach (Runner rn in runners)
		{
			if (rn.t != null)
			{
				rn.t.gameObject.SetActive(false);
			}
		}
		StartCoroutine(Fade(tint, 0.2f, 0.06f, 1f));
		shake = 0.08f;
		Fade("drone", 0.25f, 2f);
		Play("music", "intro_music", 0.9f, loop: false, fade: 1.5f);
		string[] names = { "THE KNIGHT", "THE WITCH", "THE JESTER", "THE WEREWOLF" };
		string[] lines = { "Brave and unbreakable. His Iron Guard shield blocks the traps.", "Wise and mysterious. Her spells reveal a false answer.", "Clever and unpredictable. He can roll the dice again.", "Wild and fast. When he howls, he dashes ahead." };
		string[] poses = { "PLAYER_ABILITY", "PLAYER_BUFF", "PLAYER_ABILITY", "PLAYER_ABILITY" };
		string[] voices = { "voice_knight", "voice_witch", "voice_jester", "voice_werewolf" };
		string[] callouts = { "hero_knight", "hero_witch", "hero_jester", "hero_werewolf" };
		Color[] colors = { new Color(0.55f, 0.78f, 1f), new Color(0.78f, 0.55f, 1f), new Color(1f, 0.82f, 0.3f), new Color(1f, 0.45f, 0.3f) };
		for (int i = 0; i < 4; i++)
		{
			foreach (Animator a in heroAnims)
			{
				SetState(a, "PLAYER_IDLE");
			}
			Transform hero = heroes[i];
			Vector3 f = hero.forward;
			Vector3 r = hero.right;
			// The hero stands on the right third of the picture (his card is on the left), the volcano behind.
			Vector3 focus = hero.position + up * h * 0.85f + r * h * 0.5f;
			float dir = i % 2 == 0 ? 1f : -1f;
			CameraAt(hero.position + f * h * 3.1f + r * dir * h * 0.9f + up * h * 0.35f, focus, 42f);
			SetState(heroAnims[i], poses[i]);
			sfx.PlayOneShot(Clip(voices[i]), NarratorVoice.Off ? 1f : 0.85f);
			sfx.PlayOneShot(Clip("intro_charge"), 0.35f);
			StartCoroutine(HeroCard(names[i], lines[i], colors[i], 4.2f));
			StartCoroutine(Speak(callouts[i], 0.9f));   // after the hero's own cry
			yield return Move(hero.position + f * h * 2.6f - r * dir * h * 0.4f + up * h * 0.3f, focus, 40f, 4.6f, "5_hero" + i);
		}

		// 6. Together: they gather, then turn to the volcano and set off.
		foreach (Animator a in heroAnims)
		{
			SetState(a, "PLAYER_WIN");
		}
		Vector3 groupCam = stage - toCrater * h * 6.5f + side * h * 1.2f + up * h * 0.45f;
		Vector3 groupLook = stage + up * h * 1.6f;
		CameraAt(groupCam, groupLook, 50f);
		StartCoroutine(Say("Four heroes joined forces...", 2.6f, 0.3f, "together1"));
		yield return Move(stage - toCrater * h * 5.2f - side * h * 0.6f + up * h * 0.4f, groupLook, 48f, 3.2f, "6_together");
		StartCoroutine(TurnHeroes(0.8f));
		StartCoroutine(Say("...and set off to stop the volcano!", 3f, 0.6f, "together2"));
		yield return new WaitForSeconds(0.8f);
		foreach (Animator a in heroAnims)
		{
			SetState(a, "PLAYER_MOVE");
		}
		walking = true;
		// The camera swings behind them and follows them toward the volcano.
		CameraAt(stage - toCrater * h * 5f + side * h * 2.5f + up * h * 1.2f, stage + toCrater * h * 4f + up * h * 2f, 48f);
		Vector3 rise = stage + toCrater * h * 0.5f - toCrater * h * 4f + up * h * 2.2f;
		yield return Move(rise, stage + toCrater * h * 12f + up * h * 4f, 46f, 3.4f, "6b_setoff");

		// 7. The title.
		sfx.PlayOneShot(Clip("intro_stinger"), NarratorVoice.Off ? 1f : 0.75f);
		sfx.PlayOneShot(Clip("intro_boom"), 0.6f);
		StartCoroutine(Bars(false));
		StartCoroutine(Title());
		StartCoroutine(Speak("title", 0.35f));   // "VOLCANO... RUSH!"
		yield return Move(rise + toCrater * h * 3f + up * h * 14f, crater + up * 3f, 52f, 5.2f, "7_title");
		yield return Finish();
	}

	private static Vector3 P(float x, float y, float z)
	{
		return new Vector3(x, y, z);
	}

	// Takes the camera, hides the game UI, finds the crater and places the heroes.
	// The shots are made for the island of "Game Scene": the farm village is on the west side
	// (around -36, -10), the volcano in the middle (crater around -16, 8.7, -8).
	private bool Prepare()
	{
		Scene map = SceneManager.GetActiveScene();
		// The menu's GameManager follows us (DontDestroyOnLoad): it would duplicate when the menu comes back.
		foreach (GameManager gm in FindObjectsByType<GameManager>(FindObjectsInactive.Include, FindObjectsSortMode.None))
		{
			Destroy(gm.gameObject);
		}
		foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
		{
			if (c.gameObject.scene == map && c.isRootCanvas && c.renderMode != RenderMode.WorldSpace)
			{
				c.enabled = false;
			}
		}
		if (FindAnyObjectByType<EventSystem>() == null)
		{
			new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
		}
		cam = Camera.main;
		if (cam == null)
		{
			return false;
		}
		foreach (Behaviour b in cam.GetComponents<Behaviour>())
		{
			if (b.GetType().Name.Contains("Cinemachine"))
			{
				b.enabled = false;
			}
		}
		cam.nearClipPlane = 0.02f;
		cam.farClipPlane = Mathf.Max(cam.farClipPlane, 600f);

		SceneData sd = FindAnyObjectByType<SceneData>();
		lose = sd != null ? sd.LoseGameobject : null;
		Transform emitter = lose != null ? lose.transform.Find("Emitter") : null;
		crater = emitter != null ? emitter.position : P(-16.27f, 8.75f, -8.24f);
		village = P(-36f, 1.8f, -10f);
		stage = P(-30.5f, 1.85f, -9.5f);
		// Ground height under the heroes: the closest path tile, or the ground collider.
		PathSystem ps = FindAnyObjectByType<PathSystem>();
		float best = float.MaxValue;
		if (ps != null)
		{
			foreach (var path in ps.Paths)
			{
				foreach (var tl in path.Tiles)
				{
					if (tl != null)
					{
						float d = Flat(tl.transform.position - stage).magnitude;
						if (d < best)
						{
							best = d;
							stage.y = tl.transform.position.y;
						}
					}
				}
			}
		}
		if (Physics.Raycast(stage + Vector3.up * 20f, Vector3.down, out RaycastHit hit, 40f, ~0, QueryTriggerInteraction.Ignore) && Mathf.Abs(hit.point.y - stage.y) < 1f)
		{
			stage.y = hit.point.y;
		}
		toCrater = Flat(crater - stage).normalized;
		side = Vector3.Cross(Vector3.up, toCrater).normalized;
		SpawnHeroes(sd);
		// Villagers or animals standing exactly where the heroes are introduced would hide them.
		foreach (Animator a in FindObjectsByType<Animator>(FindObjectsSortMode.None))
		{
			if (!heroAnims.Contains(a) && Flat(a.transform.position - stage).magnitude < heroHeight * 7f)
			{
				a.gameObject.SetActive(false);
			}
		}
		FindRunners();
		Debug.Log($"Intro: crater {crater} village {village} stage {stage} heroH={heroHeight:0.00} runners={runners.Count}");
		return heroes.Count == 4;
	}

	private void SpawnHeroes(SceneData sd)
	{
		if (sd == null)
		{
			return;
		}
		GameObject[] prefabs = { sd.Knight_Prefab, sd.Witch_Prefab, sd.Jester_Prefab, sd.Werewolf_Prefab };
		GameObject hidden = new GameObject("IntroHeroesHidden");
		hidden.SetActive(false);
		List<GameObject> made = new List<GameObject>();
		foreach (GameObject prefab in prefabs)
		{
			if (prefab == null)
			{
				continue;
			}
			// Instantiated under an inactive parent: no game script wakes up, then only the model stays.
			GameObject m = Instantiate(prefab, hidden.transform);
			foreach (MonoBehaviour mb in m.GetComponentsInChildren<MonoBehaviour>(true))
			{
				DestroyImmediate(mb);
			}
			foreach (Collider c in m.GetComponentsInChildren<Collider>(true))
			{
				DestroyImmediate(c);
			}
			foreach (Rigidbody rb in m.GetComponentsInChildren<Rigidbody>(true))
			{
				DestroyImmediate(rb);
			}
			made.Add(m);
		}
		Vector3 facing = -toCrater;   // they look at the camera, the volcano behind them
		for (int i = 0; i < made.Count; i++)
		{
			GameObject holder = new GameObject("IntroHero" + i);
			holder.transform.rotation = Quaternion.LookRotation(facing, Vector3.up);
			made[i].transform.SetParent(holder.transform, worldPositionStays: false);
			// ULTRA look (High/Ultra quality) on the model, after its game scripts were stripped.
			CharacterLook.Apply(made[i]);
			heroes.Add(holder.transform);
			Animator a = made[i].GetComponentInChildren<Animator>(true);
			if (a != null)
			{
				a.applyRootMotion = false;
				a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
			}
			heroAnims.Add(a);
		}
		Destroy(hidden);
		if (heroes.Count > 0)
		{
			heroes[0].position = stage;
			heroHeight = Mathf.Clamp(Bounds(heroes[0].gameObject).size.y, 0.05f, 10f);
		}
		for (int i = 0; i < heroes.Count; i++)
		{
			heroes[i].position = stage + side * (i - 1.5f) * heroHeight * 2.2f;
			SetState(heroAnims[i], "PLAYER_IDLE");
		}
	}

	private class Runner
	{
		public Transform t;

		public Animator a;

		public RuntimeAnimatorController run;

		public Vector3 dir;

		public float speed, animSpeed;
	}

	private readonly List<Runner> runners = new List<Runner>();

	// Animals and villagers of the farm village that have a walk or run animation on the same rig.
	private void FindRunners()
	{
		List<Animator> near = FindObjectsByType<Animator>(FindObjectsSortMode.None).Where((Animator a) => a.runtimeAnimatorController != null && a.avatar != null && !heroAnims.Contains(a) && Flat(a.transform.position - village).magnitude < 17f && Mathf.Abs(a.transform.position.y - village.y) < 2f).ToList();
		Dictionary<Avatar, RuntimeAnimatorController> moving = new Dictionary<Avatar, RuntimeAnimatorController>();
		foreach (Animator a in near)
		{
			string n = a.runtimeAnimatorController.name.ToLowerInvariant();
			if ((n.Contains("run") || n.Contains("walk")) && (!moving.ContainsKey(a.avatar) || n.Contains("run")))
			{
				moving[a.avatar] = a.runtimeAnimatorController;
			}
		}
		int k = 0;
		foreach (Animator a in near)
		{
			if (!moving.TryGetValue(a.avatar, out RuntimeAnimatorController mc))
			{
				continue;
			}
			bool run = mc.name.ToLowerInvariant().Contains("run");
			Vector3 d = Flat(a.transform.position - crater).normalized;
			d = Quaternion.Euler(0f, ((k++ * 37) % 50) - 25f, 0f) * d;
			runners.Add(new Runner { t = a.transform, a = a, run = mc, dir = d, speed = run ? 1.2f : 0.5f, animSpeed = run ? 1.1f : 1.8f });
		}
		Debug.Log("Intro: runners " + string.Join(", ", runners.GroupBy((Runner r) => r.run.name).Select((IGrouping<string, Runner> g) => g.Key + " x" + g.Count())));
	}

	private void Erupt()
	{
		if (lose == null)
		{
			return;
		}
		Transform text = lose.transform.Find("LostText");
		if (text != null)
		{
			text.gameObject.SetActive(false);
		}
		lose.SetActive(true);
		foreach (Canvas c in lose.GetComponentsInChildren<Canvas>(true))
		{
			c.gameObject.SetActive(false);
		}
		foreach (VolcanoController vc in lose.GetComponentsInChildren<VolcanoController>(true))
		{
			vc.startSequence = true;
		}
	}

	private void Flee()
	{
		foreach (Runner r in runners)
		{
			if (r.t == null)
			{
				continue;
			}
			r.t.rotation = Quaternion.LookRotation(r.dir, Vector3.up);
			r.a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
			r.a.applyRootMotion = false;
			r.a.runtimeAnimatorController = r.run;
			r.a.speed = r.animSpeed;
		}
		fleeing = true;
	}

	private IEnumerator TurnHeroes(float dur)
	{
		Quaternion[] from = heroes.Select((Transform h) => h.rotation).ToArray();
		Quaternion to = Quaternion.LookRotation(toCrater, Vector3.up);
		for (float t = 0f; t < 1f; t += Time.deltaTime / dur)
		{
			for (int i = 0; i < heroes.Count; i++)
			{
				heroes[i].rotation = Quaternion.Slerp(from[i], to, Mathf.SmoothStep(0f, 1f, t));
			}
			yield return null;
		}
		foreach (Transform h in heroes)
		{
			h.rotation = to;
		}
	}

	// ======================================================================
	// End
	// ======================================================================

	private IEnumerator Finish()
	{
		skipping = true;
		yield return Fade(black, black.color.a, 1f, 0.6f);
		foreach (AudioSource s in tracks.Values)
		{
			s.Stop();
		}
		PlayerPrefs.SetInt(SeenKey, 1);
		PlayerPrefs.Save();
		Debug.Log("Intro: end after " + (Time.time - t0).ToString("0.0") + " s");
		if (quitAfter)
		{
			Application.Quit();
			yield break;
		}
		subtitleGroup.alpha = 0f;
		heroGroup.alpha = 0f;
		logoGroup.alpha = 0f;
		skipGroup.alpha = 0f;
		tint.color = Color.clear;
		AudioListener.pause = false;
		cam = null;
		Playing = false;   // lets the menu add its "WATCH INTRO" button again
		AsyncOperation load = SceneManager.LoadSceneAsync("Main Menu", LoadSceneMode.Single);
		while (!load.isDone)
		{
			yield return null;
		}
		yield return new WaitForSeconds(0.2f);
		yield return Fade(black, 1f, 0f, 0.8f);
		Playing = false;
		Destroy(gameObject);
	}

	private void OnDestroy()
	{
		Playing = false;
		AudioListener.pause = false;
	}

	// ======================================================================
	// Camera
	// ======================================================================

	private void CameraAt(Vector3 pos, Vector3 look, float fov)
	{
		camPos = pos;
		camRot = Quaternion.LookRotation(look - pos, Vector3.up);
		if (cam != null)
		{
			cam.fieldOfView = fov;
		}
	}

	private IEnumerator Move(Vector3 toPos, Vector3 toLook, float toFov, float dur, string shotName)
	{
		Vector3 fromPos = camPos;
		Quaternion fromRot = camRot;
		float fromFov = cam != null ? cam.fieldOfView : toFov;
		Quaternion toRot = Quaternion.LookRotation(toLook - toPos, Vector3.up);
		bool shot = false;
		for (float t = 0f; t < 1f; t += Time.deltaTime / dur)
		{
			float e = t * t * (3f - 2f * t);
			camPos = Vector3.Lerp(fromPos, toPos, e);
			camRot = Quaternion.Slerp(fromRot, toRot, e);
			if (cam != null)
			{
				cam.fieldOfView = Mathf.Lerp(fromFov, toFov, e);
			}
			if (!shot && t > 0.55f)
			{
				shot = true;
				Shot(shotName);
			}
			yield return null;
		}
		camPos = toPos;
		camRot = toRot;
	}

	private IEnumerator RampShake(float from, float to, float dur)
	{
		for (float t = 0f; t < 1f; t += Time.deltaTime / dur)
		{
			shake = Mathf.Lerp(from, to, t);
			yield return null;
		}
	}

	private static void Shot(string name)
	{
		if (shotPrefix != null)
		{
			ScreenCapture.CaptureScreenshot(shotPrefix + "_" + name + ".png");
			Debug.Log("Intro: screenshot " + name);
		}
	}

	// ======================================================================
	// Sound
	// ======================================================================

	private AudioSource NewSource(string name, float volume, bool loop)
	{
		AudioSource s = gameObject.AddComponent<AudioSource>();
		s.ignoreListenerPause = true;
		s.playOnAwake = false;
		s.spatialBlend = 0f;
		s.volume = volume;
		s.loop = loop;
		return s;
	}

	private static AudioClip Clip(string name)
	{
		AudioClip c = Resources.Load<AudioClip>("intro/" + name);
		if (c == null)
		{
			Debug.LogWarning("Intro: missing sound " + name);
		}
		return c;
	}

	private void Play(string track, string clip, float volume, bool loop, float fade)
	{
		AudioClip c = Clip(clip);
		if (c == null)
		{
			return;
		}
		if (!tracks.TryGetValue(track, out AudioSource s))
		{
			s = NewSource(track, volume, loop);
			tracks[track] = s;
		}
		s.clip = c;
		s.loop = loop;
		levels[s] = fade > 0f ? 0f : volume;
		s.volume = levels[s];
		s.Play();
		if (fade > 0f)
		{
			StartCoroutine(FadeAudio(s, volume, fade));
		}
	}

	private void Fade(string track, float to, float dur)
	{
		if (tracks.TryGetValue(track, out AudioSource s))
		{
			StartCoroutine(FadeAudio(s, to, dur));
		}
	}

	private IEnumerator PlayLater(string clip, float volume, float delay)
	{
		yield return new WaitForSeconds(delay);
		AudioClip c = Clip(clip);
		if (c != null && !skipping)
		{
			sfx.PlayOneShot(c, volume);
		}
	}

	// Fades the volume asked for a track (LateUpdate applies it, lowered while the narrator speaks).
	private IEnumerator FadeAudio(AudioSource s, float to, float dur)
	{
		float from = levels.TryGetValue(s, out float v) ? v : s.volume;
		for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / dur)
		{
			if (s == null)
			{
				yield break;
			}
			levels[s] = Mathf.Lerp(from, to, t);
			yield return null;
		}
		if (s != null)
		{
			levels[s] = to;
		}
	}

	// A narrator line without a subtitle (hero call-outs, the title).
	private IEnumerator Speak(string key, float delay)
	{
		yield return new WaitForSeconds(delay);
		if (!skipping)
		{
			narrator.Say(key);
		}
	}

	// ======================================================================
	// UI
	// ======================================================================

	private void BuildUI()
	{
		titleFont = Resources.Load<TMP_FontAsset>("fonts & materials/Bangers SDF");
		textFont = Resources.Load<TMP_FontAsset>("fonts & materials/Roboto-Bold SDF");
		FontAtlasFix.Fix();
		Canvas c = gameObject.AddComponent<Canvas>();
		c.renderMode = RenderMode.ScreenSpaceOverlay;
		c.sortingOrder = 32000;
		CanvasScaler cs = gameObject.AddComponent<CanvasScaler>();
		cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		cs.referenceResolution = new Vector2(1920f, 1080f);
		cs.matchWidthOrHeight = 0.5f;
		gameObject.AddComponent<GraphicRaycaster>();
		RectTransform root = (RectTransform)transform;

		tint = Full(root, "Tint", new Color(1f, 0.4f, 0.1f, 0f));
		barTop = Bar(root, "BarTop", top: true);
		barBottom = Bar(root, "BarBottom", top: false);

		// Subtitles, centred above the bottom bar.
		// Subtitles sit in the bottom letterbox bar, like at the cinema (the SKIP button is on its right).
		subtitleGroup = Group(root, "Subtitle", new Vector2(0.5f, 0f), new Vector2(-40f, 59f), new Vector2(1380f, 110f), out RectTransform srt);
		subtitle = Text(srt, textFont, 40f, new Color(1f, 0.95f, 0.85f), TextAlignmentOptions.Center);
		subtitle.fontStyle = FontStyles.Italic;
		subtitle.outlineWidth = 0.18f;
		subtitle.outlineColor = new Color32(0, 0, 0, 200);

		// Hero card, on the left third.
		heroGroup = Group(root, "HeroCard", new Vector2(0f, 0.5f), new Vector2(560f, -40f), new Vector2(900f, 300f), out RectTransform hrt);
		heroName = Text(hrt, titleFont, 120f, Color.white, TextAlignmentOptions.BottomLeft);
		heroName.rectTransform.anchorMin = new Vector2(0f, 0.42f);
		heroName.outlineWidth = 0.2f;
		heroName.outlineColor = new Color32(30, 10, 5, 255);
		heroLine = Text(hrt, textFont, 38f, new Color(1f, 0.94f, 0.85f), TextAlignmentOptions.TopLeft);
		heroLine.rectTransform.anchorMax = new Vector2(1f, 0.4f);
		heroLine.outlineWidth = 0.16f;
		heroLine.outlineColor = new Color32(0, 0, 0, 220);

		// Title logo.
		logoGroup = Group(root, "Logo", new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(980f, 843f), out logoRt);
		Texture2D logoTex = Resources.Load<Texture2D>("ui/game");
		RawImage logo = new GameObject("Image", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
		Stretch(logo.rectTransform, logoRt);
		logo.texture = logoTex;
		logo.raycastTarget = false;

		black = Full(root, "Black", Color.black);

		// Skip button (above the black screen, so it can be used while loading too).
		skipGroup = Group(root, "Skip", new Vector2(1f, 0f), new Vector2(-150f, 60f), new Vector2(230f, 64f), out RectTransform krt);
		skipGroup.interactable = true;
		skipGroup.blocksRaycasts = true;
		Image kb = krt.gameObject.AddComponent<Image>();
		kb.color = new Color(0f, 0f, 0f, 0.45f);
		Button button = krt.gameObject.AddComponent<Button>();
		button.targetGraphic = kb;
		button.onClick.AddListener(Skip);
		TextMeshProUGUI kt = Text(krt, titleFont, 38f, new Color(1f, 0.85f, 0.5f), TextAlignmentOptions.Center);
		kt.text = "SKIP  >>";
		kt.raycastTarget = false;
		skipGroup.alpha = 0.85f;
	}

	private static Image Full(RectTransform root, string name, Color color)
	{
		Image img = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
		Stretch(img.rectTransform, root);
		img.color = color;
		img.raycastTarget = false;
		return img;
	}

	private static Image Bar(RectTransform root, string name, bool top)
	{
		Image img = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
		RectTransform r = img.rectTransform;
		r.SetParent(root, worldPositionStays: false);
		r.anchorMin = new Vector2(0f, top ? 1f : 0f);
		r.anchorMax = new Vector2(1f, top ? 1f : 0f);
		r.pivot = new Vector2(0.5f, top ? 1f : 0f);
		r.sizeDelta = new Vector2(0f, 0f);
		img.color = Color.black;
		img.raycastTarget = false;
		return img;
	}

	private static void Stretch(RectTransform r, RectTransform parent)
	{
		r.SetParent(parent, worldPositionStays: false);
		r.anchorMin = Vector2.zero;
		r.anchorMax = Vector2.one;
		r.offsetMin = Vector2.zero;
		r.offsetMax = Vector2.zero;
	}

	private static CanvasGroup Group(RectTransform root, string name, Vector2 anchor, Vector2 pos, Vector2 size, out RectTransform rt)
	{
		GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup));
		rt = go.GetComponent<RectTransform>();
		rt.SetParent(root, worldPositionStays: false);
		rt.anchorMin = rt.anchorMax = anchor;
		rt.anchoredPosition = pos;
		rt.sizeDelta = size;
		CanvasGroup g = go.GetComponent<CanvasGroup>();
		g.alpha = 0f;
		g.interactable = false;
		g.blocksRaycasts = false;
		return g;
	}

	private static TextMeshProUGUI Text(RectTransform parent, TMP_FontAsset font, float size, Color color, TextAlignmentOptions align)
	{
		TextMeshProUGUI t = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
		Stretch(t.rectTransform, parent);
		if (font != null)
		{
			try
			{
				t.font = font;
			}
			catch (System.Exception e)
			{
				Debug.LogWarning("Intro: font " + font.name + " unusable: " + e.Message);
			}
		}
		t.fontSize = size;
		t.color = color;
		t.alignment = align;
		t.enableWordWrapping = true;
		t.raycastTarget = false;
		return t;
	}

	// Shows a subtitle; with a narrator line, he reads it and the subtitle stays until he is done.
	private IEnumerator Say(string line, float hold, float delay = 0f, string voice = null)
	{
		if (delay > 0f)
		{
			yield return new WaitForSeconds(delay);
		}
		if (voice != null && narrator != null)
		{
			// Never over his own previous line (waits at most 1.5 s).
			for (float w = 0f; narrator.IsTalking && w < 1.5f; w += Time.deltaTime)
			{
				yield return null;
			}
			if (skipping)
			{
				yield break;
			}
			hold = Mathf.Max(hold, narrator.Say(voice) - 0.2f);
		}
		subtitle.text = line;
		yield return FadeGroup(subtitleGroup, 0f, 1f, 0.45f);
		yield return new WaitForSeconds(hold);
		if (subtitle.text == line)
		{
			yield return FadeGroup(subtitleGroup, 1f, 0f, 0.45f);
		}
	}

	private IEnumerator HeroCard(string name, string line, Color color, float hold)
	{
		heroName.text = name;
		heroName.color = color;
		heroLine.text = line;
		RectTransform r = (RectTransform)heroGroup.transform;
		Vector2 basePos = new Vector2(560f, -40f);
		for (float t = 0f; t < 1f; t += Time.deltaTime / 0.45f)
		{
			float e = 1f - Mathf.Pow(1f - t, 3f);
			heroGroup.alpha = t;
			r.anchoredPosition = basePos + new Vector2(-120f * (1f - e), 0f);
			yield return null;
		}
		heroGroup.alpha = 1f;
		r.anchoredPosition = basePos;
		yield return new WaitForSeconds(hold - 0.9f);
		yield return FadeGroup(heroGroup, 1f, 0f, 0.45f);
	}

	private IEnumerator Title()
	{
		Vector3 big = Vector3.one * 1.25f;
		for (float t = 0f; t < 1f; t += Time.deltaTime / 0.9f)
		{
			float e = 1f - Mathf.Pow(1f - t, 3f);
			logoGroup.alpha = Mathf.Clamp01(t * 1.5f);
			logoRt.localScale = Vector3.Lerp(big, Vector3.one, e);
			yield return null;
		}
		logoGroup.alpha = 1f;
		logoRt.localScale = Vector3.one;
		for (float t = 0f; t < 4f; t += Time.deltaTime)
		{
			logoRt.localScale = Vector3.one * (1f + 0.015f * Mathf.Sin(t * 3f));
			yield return null;
		}
	}

	private IEnumerator Bars(bool show)
	{
		float from = show ? 0f : 118f;
		float to = show ? 118f : 0f;
		for (float t = 0f; t < 1f; t += Time.deltaTime / 1.2f)
		{
			float h = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t));
			barTop.rectTransform.sizeDelta = new Vector2(0f, h);
			barBottom.rectTransform.sizeDelta = new Vector2(0f, h);
			yield return null;
		}
		barTop.rectTransform.sizeDelta = new Vector2(0f, to);
		barBottom.rectTransform.sizeDelta = new Vector2(0f, to);
	}

	private IEnumerator Flash(Color color, float peak, float dur)
	{
		Color saved = tint.color;
		for (float t = 0f; t < 1f; t += Time.deltaTime / dur)
		{
			Color c = color;
			c.a = peak * (1f - t) * (1f - t);
			tint.color = c;
			yield return null;
		}
		tint.color = saved;
	}

	private static IEnumerator Fade(Graphic g, float from, float to, float dur)
	{
		for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / dur)
		{
			Color c = g.color;
			c.a = Mathf.Lerp(from, to, t);
			g.color = c;
			yield return null;
		}
		Color e = g.color;
		e.a = to;
		g.color = e;
	}

	private static IEnumerator FadeGroup(CanvasGroup g, float from, float to, float dur)
	{
		for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / dur)
		{
			g.alpha = Mathf.Lerp(from, to, t);
			yield return null;
		}
		g.alpha = to;
	}

	// ======================================================================
	// Helpers
	// ======================================================================

	private static void SetState(Animator a, string state)
	{
		if (a == null)
		{
			return;
		}
		int hash = Animator.StringToHash(state);
		if (a.HasState(0, hash))
		{
			a.CrossFadeInFixedTime(hash, 0.2f, 0);
		}
		else if (a.HasState(0, Animator.StringToHash("PLAYER_WIN")))
		{
			a.CrossFadeInFixedTime("PLAYER_WIN", 0.2f, 0);
		}
	}

	private static Vector3 Flat(Vector3 v)
	{
		v.y = 0f;
		return v;
	}

	private static Bounds Bounds(GameObject go)
	{
		Renderer[] rs = go.GetComponentsInChildren<Renderer>();
		if (rs.Length == 0)
		{
			return new Bounds(go.transform.position, Vector3.one);
		}
		Bounds b = rs[0].bounds;
		foreach (Renderer r in rs)
		{
			b.Encapsulate(r.bounds);
		}
		return b;
	}
}

// Small "WATCH INTRO" button in the corner of the main menu.
public static class IntroButton
{
	public static void Add()
	{
		if (IntroCinematic.Playing || GameObject.Find("IntroButton") != null)
		{
			return;
		}
		GameObject go = new GameObject("IntroButton", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
		Canvas c = go.GetComponent<Canvas>();
		c.renderMode = RenderMode.ScreenSpaceOverlay;
		c.sortingOrder = 50;
		CanvasScaler cs = go.GetComponent<CanvasScaler>();
		cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		cs.referenceResolution = new Vector2(1920f, 1080f);
		cs.matchWidthOrHeight = 0.5f;
		GameObject b = new GameObject("Button", typeof(RectTransform), typeof(Image), typeof(Button));
		RectTransform r = b.GetComponent<RectTransform>();
		r.SetParent(go.transform, worldPositionStays: false);
		r.anchorMin = r.anchorMax = new Vector2(0f, 0f);
		r.pivot = new Vector2(0f, 0f);
		r.anchoredPosition = new Vector2(24f, 24f);
		r.sizeDelta = new Vector2(230f, 56f);
		Image img = b.GetComponent<Image>();
		img.color = new Color(0.12f, 0.05f, 0.03f, 0.7f);
		b.GetComponent<Button>().onClick.AddListener(IntroCinematic.Play);
		TextMeshProUGUI t = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
		RectTransform tr = t.rectTransform;
		tr.SetParent(r, worldPositionStays: false);
		tr.anchorMin = Vector2.zero;
		tr.anchorMax = Vector2.one;
		tr.offsetMin = tr.offsetMax = Vector2.zero;
		TMP_FontAsset f = Resources.Load<TMP_FontAsset>("fonts & materials/Bangers SDF");
		FontAtlasFix.Fix();
		if (f != null)
		{
			try
			{
				t.font = f;
			}
			catch (System.Exception)
			{
			}
		}
		t.text = "WATCH INTRO";
		t.fontSize = 32f;
		t.alignment = TextAlignmentOptions.Center;
		t.color = new Color(1f, 0.82f, 0.45f);
		t.raycastTarget = false;
	}
}
