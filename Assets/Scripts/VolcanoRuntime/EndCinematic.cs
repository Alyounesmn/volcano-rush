using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Volcano Rush - end of game cinematic and results screen (v4).
//
// Started by Game_logic when the game is over, after the result is decided and the Elo updated
// (this script never changes a score, it only reads them). Two real-time sequences on the island,
// with the heroes' real models:
//  * VICTORY (a hero reached the summit): golden light over the island, the heroes seal the crater
//    with a burst of magic (the smoke stops), fireworks over the village, the four heroes celebrate at
//    the summit, the winner is presented, "VICTORY!".
//  * DEFEAT (a hero lost all his hearts, or the Rush / Nightmare timer is over): the volcano erupts
//    (the game's own lava and fireballs), the light turns dark red, the farm village burns and the
//    animals flee, the heroes react to their failure, "DEFEAT".
// Then a results screen: every player with his hearts, side quests and Elo (start -> end), and a
// CONTINUE button that goes back to the menu (Game_logic.EndGame, as before).
// SKIP (button, Esc, Space, Enter) jumps to the results. Online, every computer reaches the end of the
// game at the same point of the shared action stream and plays its own copy of the cinematic; the
// room is left at once (nothing more to synchronise), so a player who skips does not disturb others.
// A static flag makes sure it can only start once per game.
// Command line (tests): -endshots C:/dir/prefix (screenshots), -endskipat N (skip after N seconds).
// The narrator (NarratorVoice) reads the story; he names the hero (the Knight...) since the players'
// own names cannot be spoken. The music is lowered while he speaks. -nonarrator: subtitles only.
public class EndCinematic : MonoBehaviour
{
	public enum Outcome { Victory, Defeat }

	public enum Reason { Summit, Hearts, Timer, Exit }

	public static bool Running { get; private set; }

	private static string shotPrefix;

	private static float skipAt = -1f;

	private Outcome outcome;

	private Reason reason;

	private List<Player> players;

	private int focus;              // winner (victory) or the hero who fell (defeat)

	private long[] eloStart;

	private System.Action onDone;

	// UI
	private Image black, tint, barTop, barBottom;

	private TextMeshProUGUI subtitle, cardName, cardLine, bigTitle, bigSub;

	private CanvasGroup subtitleGroup, cardGroup, titleGroup, skipGroup, resultsGroup;

	private RectTransform titleRt, resultsPanel;

	private TMP_FontAsset titleFont, textFont;

	// Sound
	private readonly Dictionary<string, AudioSource> tracks = new Dictionary<string, AudioSource>();

	private AudioSource sfx;

	private NarratorVoice narrator;

	// Volume asked for each music track; the narrator's duck multiplies it.
	private readonly Dictionary<AudioSource, float> levels = new Dictionary<AudioSource, float>();

	// Camera and world
	private Camera cam;

	private Vector3 camPos;

	private Quaternion camRot;

	private float shake;

	private Vector3 crater, village, stage, outward, side;

	private float heroH = 0.15f;

	private readonly List<Transform> heroes = new List<Transform>();

	private readonly List<Animator> heroAnims = new List<Animator>();

	private readonly List<GameObject> spawned = new List<GameObject>();

	private GameObject lose;

	private Light sun;

	private Color sunColor;

	private float sunIntensity;

	private Coroutine story;

	private bool skipping, inResults, finished;

	private float t0;

	private class Runner
	{
		public Transform t;

		public Vector3 dir;

		public float speed;
	}

	private readonly List<Runner> runners = new List<Runner>();

	private bool fleeing;

	public static void Begin(Outcome outcome, Reason reason, List<Player> players, int focus, long[] eloStart, System.Action onDone)
	{
		if (Running)
		{
			Debug.LogWarning("EndCinematic: already running, second start ignored");
			return;
		}
		Running = true;
		string[] args = System.Environment.GetCommandLineArgs();
		for (int i = 0; i < args.Length - 1; i++)
		{
			if (args[i] == "-endshots")
			{
				shotPrefix = args[i + 1];
			}
			if (args[i] == "-endskipat")
			{
				float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out skipAt);
			}
		}
		EndCinematic c = new GameObject("EndCinematic").AddComponent<EndCinematic>();
		c.outcome = outcome;
		c.reason = reason;
		c.players = players.Where((Player p) => p != null).ToList();
		c.focus = Mathf.Clamp(focus, 0, Mathf.Max(0, c.players.Count - 1));
		c.eloStart = eloStart;
		c.onDone = onDone;
	}

	private void Start()
	{
		Debug.Log($"EndCinematic: {outcome} ({reason}), focus {(players.Count > 0 ? players[focus].Name : "-")}");
		t0 = Time.time;
		Time.timeScale = 1f;
		if (Application.isBatchMode && skipAt < 0f)
		{
			skipAt = 0.5f;      // headless test instances: straight to the results, then back to the menu
		}
		AudioListener.pause = true;     // silences the game (music, quiz ticks); our own sources ignore the pause
		BuildUI();
		sfx = NewSource(1f, false);
		narrator = new NarratorVoice(gameObject);
		if (players.Count > 0 && reason != Reason.Exit)
		{
			string h = NarratorVoice.Hero(TypeIndex(players[focus]));
			narrator.Preload(outcome == Outcome.Victory
				? new[] { "reach_" + h, "seal", "saved", "together", "winner_is", "name_" + h, "victory" }
				: new[] { reason == Reason.Hearts ? "fallen_" + h : "timeup", "lava", "lost", "defeat" });
		}
		if (reason == Reason.Exit || NetGame.CatchingUp || players.Count == 0)
		{
			StartCoroutine(ShowResults(instant: true));
			return;
		}
		story = StartCoroutine(outcome == Outcome.Victory ? Victory() : Defeat());
	}

	private void Update()
	{
		if (!inResults && !skipping)
		{
			bool key = !NetChat.Typing && (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return));
			if (key || (skipAt > 0f && Time.time - t0 > skipAt))
			{
				Skip();
			}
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
		if (cam == null || inResults)
		{
			return;
		}
		Vector3 p = camPos;
		Quaternion r = camRot;
		if (shake > 0f)
		{
			float tt = Time.time * 18f;
			Vector3 n = new Vector3(Mathf.PerlinNoise(tt, 0.1f) - 0.5f, Mathf.PerlinNoise(0.3f, tt) - 0.5f, Mathf.PerlinNoise(tt, 0.7f) - 0.5f);
			p += n * shake * 0.08f;
			r *= Quaternion.Euler(n.y * shake * 2f, n.x * shake * 2f, n.z * shake * 1f);
		}
		cam.transform.SetPositionAndRotation(p, r);
	}

	private void Skip()
	{
		if (skipping || inResults)
		{
			return;
		}
		Debug.Log("EndCinematic: skipped at " + (Time.time - t0).ToString("0.0") + " s");
		skipping = true;
		narrator?.Stop();
		if (story != null)
		{
			StopCoroutine(story);
		}
		StartCoroutine(ShowResults(instant: false));
	}

	// ======================================================================
	// Victory
	// ======================================================================

	private IEnumerator Victory()
	{
		if (!Prepare())
		{
			yield return ShowResults(instant: true);
			yield break;
		}
		Player winner = players[focus];
		string hero = NarratorVoice.Hero(TypeIndex(winner));
		Light(new Color(1f, 0.82f, 0.55f), 1.25f, new Color(0.55f, 0.45f, 0.35f));
		StartCoroutine(Fade(black, 1f, 0f, 1.2f));
		StartCoroutine(Bars(true));
		Play("chimes", "end_chimes", 0.7f, false, 1f);

		// 1. The island in a golden light.
		Vector3 c = crater;
		CameraAt(Orbit(c, 200f, 40f, 15f), c + Vector3.up, 45f);
		StartCoroutine(Say(winner.Name + ", " + Kind(winner) + ", has reached the top of the volcano!", 3.2f, 0.5f, "reach_" + hero));
		yield return MoveOrbit(c, 200f, 228f, 40f, 34f, 15f, 12f, 5.5f, "v1_island");

		// 2. The crater is sealed by the heroes' magic.
		CameraAt(c + outward * 7f + side * 2f + Vector3.up * 2.5f, c + Vector3.up * 0.5f, 42f);
		StartCoroutine(Say("United, the heroes sealed the fire inside the mountain!", 3.6f, 0.6f, "seal"));
		yield return new WaitForSeconds(0.9f);
		SealCrater();
		yield return Move(c + outward * 9f - side * 1.5f + Vector3.up * 4f, c + Vector3.up * 1.5f, 46f, 4.6f, "v2_seal");

		// 3. The village is saved: fireworks over the farm village.
		Play("music", "end_victory_music", 0.95f, false, 1.2f);
		Fade("chimes", 0.25f, 2f);
		Vector3 vlook = village + Vector3.up * 2f;
		CameraAt(P(-58f, 6f, -22f), vlook, 48f);
		StartCoroutine(Say("The village was saved! Everyone celebrated!", 3.4f, 0.5f, "saved"));
		StartCoroutine(FireworkShow(village, 9, 0.55f));
		yield return Move(P(-52f, 4.2f, -18f), vlook + Vector3.up, 46f, 6.2f, "v3_village");

		// 4. The heroes at the summit.
		foreach (Animator a in heroAnims)
		{
			SetState(a, "PLAYER_WIN");
		}
		Vector3 g = stage + Vector3.up * heroH * 0.7f;
		CameraAt(stage + outward * heroH * 9f + side * heroH * 4f + Vector3.up * heroH * 1.6f, g, 44f);
		StartCoroutine(Say("Together... one victory!", 2.8f, 0.4f, "together"));
		VolcanoFX.Confetti(stage + Vector3.up * heroH * 3f, heroH * 2.2f);
		yield return Move(stage + outward * heroH * 7f - side * heroH * 4f + Vector3.up * heroH * 2f, g, 42f, 5.5f, "v4_heroes");

		// 5. The winner.
		Transform w = heroes[focus];
		Vector3 wf = ClearView(w);       // no other hero between the camera and the winner
		w.rotation = Quaternion.LookRotation(wf, Vector3.up);
		Vector3 wr = Vector3.Cross(Vector3.up, wf).normalized;
		Vector3 wl = w.position + Vector3.up * heroH * 0.8f + wr * heroH * 0.45f;
		CameraAt(w.position + wf * heroH * 3.2f + wr * heroH * 1.2f + Vector3.up * heroH * 0.4f, wl, 40f);
		StartCoroutine(Reveal(winner, hero, w));
		yield return Move(w.position + wf * heroH * 2.6f - wr * heroH * 0.3f + Vector3.up * heroH * 0.35f, wl, 38f, NarratorVoice.Off ? 5f : 6f, "v5_winner");

		// 6. VICTORY!
		foreach (Animator a in heroAnims)
		{
			SetState(a, "PLAYER_WIN");
		}
		StartCoroutine(Bars(false));
		StartCoroutine(FireworkShow(stage + Vector3.up * 1.5f, 6, 0.45f));
		StartCoroutine(BigTitle("VICTORY!", "The island is safe... for now.", new Color(1f, 0.82f, 0.25f), 4.5f));
		StartCoroutine(Speak("victory", 0.3f));
		yield return Move(stage + outward * heroH * 30f + Vector3.up * heroH * 22f, stage + Vector3.up * heroH * 4f, 50f, 5.5f, "v6_title");
		yield return ShowResults(instant: false);
	}

	// "And the winner is..." then the name, the WINNER card and the confetti at the same moment.
	private IEnumerator Reveal(Player winner, string hero, Transform w)
	{
		float wait = narrator.Say("winner_is", 1f);
		yield return new WaitForSeconds(wait > 0f ? 0.2f + wait : 0f);
		if (skipping)
		{
			yield break;
		}
		narrator.Say("name_" + hero);
		sfx.PlayOneShot(Clip(VoiceOf(winner)), NarratorVoice.Off ? 1f : 0.8f);
		sfx.PlayOneShot(Clip("end_reveal"), 0.8f);
		StartCoroutine(Card("WINNER: " + winner.Name.ToUpperInvariant(), CharacterTitle(winner) + " reached the summit first and saved the island!", ColorOf(winner), wait > 0f ? 3.9f : 4.6f));
		VolcanoFX.Confetti(w.position + Vector3.up * heroH * 2.5f, heroH * 2f);
	}

	private void SealCrater()
	{
		VolcanoFX.MagicBurst(crater + Vector3.up * 0.4f, new Color(0.45f, 0.85f, 1f), 1.6f);
		StartCoroutine(Flash(new Color(0.75f, 0.92f, 1f), 0.8f, 1.4f));
		StartCoroutine(Shake(0.6f, 1.2f));
		sfx.PlayOneShot(Clip("intro_boom"), 0.5f);
		sfx.PlayOneShot(Clip("end_reveal"), 0.9f);
		// The crater stops smoking.
		foreach (ParticleSystem ps in FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
		{
			if (ps != null && Vector3.Distance(ps.transform.position, crater) < 6f && (lose == null || !ps.transform.IsChildOf(lose.transform)) && !ps.name.StartsWith("Magic"))
			{
				ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
			}
		}
	}

	private IEnumerator FireworkShow(Vector3 over, int count, float every)
	{
		Color[] colors = { new Color(1f, 0.35f, 0.3f), new Color(1f, 0.82f, 0.25f), new Color(0.4f, 0.8f, 1f), new Color(0.6f, 1f, 0.45f), new Color(0.85f, 0.5f, 1f) };
		AudioClip boom = Clip("end_firework");
		for (int i = 0; i < count && !skipping; i++)
		{
			Vector3 from = over + new Vector3(Random.Range(-5f, 5f), 0f, Random.Range(-5f, 5f));
			Vector3 to = from + new Vector3(Random.Range(-1f, 1f), Random.Range(6f, 9f), Random.Range(-1f, 1f));
			StartCoroutine(VolcanoFX.Firework(this, from, to, colors[i % colors.Length], 1.3f, sfx, boom));
			yield return new WaitForSeconds(every * Random.Range(0.7f, 1.3f));
		}
	}

	// ======================================================================
	// Defeat
	// ======================================================================

	private IEnumerator Defeat()
	{
		if (!Prepare())
		{
			yield return ShowResults(instant: true);
			yield break;
		}
		Player fallen = players[focus];
		string why = reason == Reason.Hearts ? fallen.Name + ", " + Kind(fallen) + ", has fallen... and the volcano woke up in anger!" : "Time is up! The volcano erupts!";
		string whyVoice = reason == Reason.Hearts ? "fallen_" + NarratorVoice.Hero(TypeIndex(fallen)) : "timeup";

		// 1. The eruption seen from the sea.
		Light(new Color(1f, 0.45f, 0.3f), 0.75f, new Color(0.35f, 0.16f, 0.12f));
		Erupt();
		tint.color = new Color(0.6f, 0.05f, 0f, 0f);
		StartCoroutine(Fade(tint, 0f, 0.22f, 2f));
		StartCoroutine(Fade(black, 1f, 0f, 0.8f));
		StartCoroutine(Bars(true));
		sfx.PlayOneShot(Clip("intro_boom"), 1f);
		Play("erupt", "intro_erupt", 1f, false, 0f);
		Play("music", "end_defeat_music", 0.85f, false, 2.5f);
		StartCoroutine(Flash(new Color(1f, 0.5f, 0.1f), 0.6f, 1.3f));
		StartCoroutine(Shake(1f, 3f));
		CameraAt(P(-30f, 6.5f, 4.5f), crater + Vector3.up * 1.5f, 46f);
		StartCoroutine(Say(why, 3.8f, 0.5f, whyVoice));
		yield return Move(P(-27.5f, 7f, 2f), crater + Vector3.up * 2.5f, 42f, 6f, "d1_eruption");

		// 2. The farm village burns, the animals run away.
		BurnVillage();
		Flee();
		shake = 0.35f;
		CameraAt(P(-47.5f, 2.6f, -11f), P(-38f, 2.9f, -9.5f), 50f);
		StartCoroutine(Say("The lava rushed down the mountain... and reached the village.", 3.8f, 0.4f, "lava"));
		yield return Move(P(-49.5f, 2.9f, -11.6f), P(-38f, 3.4f, -9.5f), 50f, 6.2f, "d2_village");

		// 3. The heroes react, the erupting volcano behind them.
		fleeing = false;
		HideCrowdNearHeroes(heroH * 6f);
		shake = 0.12f;
		for (int i = 0; i < heroAnims.Count; i++)
		{
			SetState(heroAnims[i], i == focus && reason == Reason.Hearts ? "PLAYER_DEATH" : (i % 2 == 0 ? "PLAYER_DEBUFF" : "PLAYER_DIZZY"));
		}
		Vector3 gl = stage + Vector3.up * heroH * 1.6f;
		CameraAt(stage - outward * heroH * 1f + outward * heroH * 8f + side * heroH * 3f + Vector3.up * heroH * 0.8f, gl, 46f);
		StartCoroutine(Say("The heroes could not stop the volcano this time...", 3.2f, 0.3f, "lost"));
		yield return Move(stage + outward * heroH * 6f - side * heroH * 2f + Vector3.up * heroH * 0.6f, gl, 44f, 4.5f, "d3_heroes");
		string[] lines = { "My shield was not enough...", "Even my magic could not hold the fire...", "This is no joke anymore...", "The mountain was stronger than my claws..." };
		for (int i = 0; i < heroes.Count && i < 4; i++)
		{
			Transform h = heroes[i];
			// Standing hero: camera low, looking up a little. Fallen hero: camera higher, looking down at him.
			float s = Mathf.InverseLerp(0.4f, 0.85f, PoseTop(h) / heroH);
			float lookY = Mathf.Lerp(0.12f, 0.75f, s);
			float camY = Mathf.Lerp(0.62f, 0.3f, s);
			float dist = Mathf.Lerp(2.4f, 3f, s);
			Vector3 at = Vector3.Lerp(PoseCenter(h), h.position, s);
			Vector3 look = at + Vector3.up * heroH * lookY + h.right * heroH * 0.4f;
			CameraAt(at + h.forward * heroH * dist + h.right * heroH * 0.9f + Vector3.up * heroH * camY, look, 40f);
			StartCoroutine(Card(players[i].Name.ToUpperInvariant(), "\"" + lines[TypeIndex(players[i])] + "\"", ColorOf(players[i]), 2.1f));
			yield return Move(at + h.forward * heroH * (dist - 0.4f) + h.right * heroH * 0.6f + Vector3.up * heroH * (camY + 0.05f), look, 38f, 2.2f, "d4_hero" + i);
		}

		// 4. DEFEAT.
		StartCoroutine(Bars(false));
		StartCoroutine(BigTitle("DEFEAT", NarratorVoice.Off ? "The volcano won this time... Try again!" : "But true heroes never give up... Try again!", new Color(1f, 0.3f, 0.2f), 4.5f));
		StartCoroutine(Speak("defeat", 0.3f));
		sfx.PlayOneShot(Clip("intro_rumble"), 0.8f);
		yield return Move(P(-44f, 16f, -30f), crater + Vector3.up * 2f, 50f, 5.5f, "d5_title");
		yield return ShowResults(instant: false);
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
		foreach (Canvas cv in lose.GetComponentsInChildren<Canvas>(true))
		{
			cv.gameObject.SetActive(false);
		}
		foreach (VolcanoController vc in lose.GetComponentsInChildren<VolcanoController>(true))
		{
			vc.startSequence = true;
		}
	}

	private void BurnVillage()
	{
		int n = 0;
		foreach (Transform t in FindObjectsByType<Transform>(FindObjectsSortMode.None).OrderBy((Transform t) => Flat(t.position - village).sqrMagnitude))
		{
			if (n >= 7)
			{
				break;
			}
			if (!t.name.ToLowerInvariant().StartsWith("house") || Flat(t.position - village).magnitude > 14f)
			{
				continue;
			}
			Renderer[] rs = t.GetComponentsInChildren<Renderer>();
			if (rs.Length == 0)
			{
				continue;
			}
			Bounds b = rs[0].bounds;
			foreach (Renderer r in rs)
			{
				b.Encapsulate(r.bounds);
			}
			spawned.Add(VolcanoFX.Fire(new Vector3(b.center.x, b.max.y - b.size.y * 0.25f, b.center.z), Mathf.Clamp(b.size.magnitude * 0.35f, 0.6f, 2f)));
			n++;
		}
		Debug.Log("EndCinematic: " + n + " houses on fire");
	}

	private void Flee()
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
			Vector3 d = Quaternion.Euler(0f, ((k++ * 37) % 50) - 25f, 0f) * Flat(a.transform.position - crater).normalized;
			a.transform.rotation = Quaternion.LookRotation(d, Vector3.up);
			a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
			a.applyRootMotion = false;
			a.runtimeAnimatorController = mc;
			a.speed = run ? 1.1f : 1.8f;
			runners.Add(new Runner { t = a.transform, dir = d, speed = run ? 1.2f : 0.5f });
		}
		fleeing = true;
	}

	// ======================================================================
	// Setting the scene
	// ======================================================================

	private bool Prepare()
	{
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
		// Hide the game UI (our own canvas stays).
		foreach (Canvas cv in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
		{
			if (cv.isRootCanvas && cv.renderMode != RenderMode.WorldSpace && cv.gameObject != gameObject && !cv.name.StartsWith("GameNotify"))
			{
				cv.enabled = false;
			}
		}
		SceneData sd = FindAnyObjectByType<SceneData>();
		lose = sd != null ? sd.LoseGameobject : null;
		Transform emitter = lose != null ? lose.transform.Find("Emitter") : null;
		crater = emitter != null ? emitter.position : P(-16.27f, 8.75f, -8.24f);
		village = P(-36f, 1.8f, -10f);
		sun = FindObjectsByType<Light>(FindObjectsSortMode.None).Where((Light l) => l.type == LightType.Directional).OrderByDescending((Light l) => l.intensity).FirstOrDefault();
		if (sun != null)
		{
			sunColor = sun.color;
			sunIntensity = sun.intensity;
		}
		// Where the heroes stand: at the summit around the winner (victory), near the farm village
		// with the volcano behind them (defeat).
		if (outcome == Outcome.Victory)
		{
			stage = players[focus].transform.position;
			outward = Flat(stage - crater).normalized;
			if (outward.sqrMagnitude < 0.01f)
			{
				outward = Vector3.forward;
			}
		}
		else
		{
			stage = Ground(P(-30.5f, 1.88f, -9.5f));
			outward = -Flat(crater - stage).normalized;
		}
		side = Vector3.Cross(Vector3.up, outward).normalized;
		foreach (Player p in players)
		{
			foreach (Renderer r in p.GetComponentsInChildren<Renderer>())
			{
				r.enabled = false;
			}
			foreach (Canvas cv in p.GetComponentsInChildren<Canvas>(true))
			{
				cv.enabled = false;      // the name label floating over the board hero
			}
		}
		SpawnHeroes(sd);
		HideCrowdNearHeroes(heroH * 4f);
		return heroes.Count == players.Count && heroes.Count > 0;
	}

	// Villagers or animals standing (or fleeing) where the heroes are would hide them.
	private void HideCrowdNearHeroes(float radius)
	{
		foreach (Animator a in FindObjectsByType<Animator>(FindObjectsSortMode.None))
		{
			if (!heroAnims.Contains(a) && heroes.Any((Transform h) => Flat(a.transform.position - h.position).magnitude < radius))
			{
				a.gameObject.SetActive(false);
			}
		}
	}

	// Height of the hero's pose right now (highest bone above his feet): a fallen or knocked-down hero is low,
	// and the close-up must look lower, or he would hide behind the black cinema bar.
	// Middle of the hero's body right now, at his feet's height (a fallen hero lies away from his origin).
	private Vector3 PoseCenter(Transform h)
	{
		Vector3 sum = Vector3.zero;
		int n = 0;
		foreach (Transform t in h.GetComponentsInChildren<Transform>())
		{
			if (t != h && t.GetComponent<ParticleSystem>() == null)
			{
				sum += t.position;
				n++;
			}
		}
		Vector3 c = n > 0 ? sum / n : h.position;
		c.y = h.position.y;
		return c;
	}

	private float PoseTop(Transform h)
	{
		float top = 0f;
		foreach (Transform t in h.GetComponentsInChildren<Transform>())
		{
			if (t.GetComponent<ParticleSystem>() == null)
			{
				top = Mathf.Max(top, t.position.y - h.position.y);
			}
		}
		return Mathf.Clamp(top, heroH * 0.2f, heroH * 1.3f);
	}

	// Height of the ground at a point: the closest path tile, or the ground collider below.
	// The highest solid ground under a point (not a player).
	private static bool GroundAt(Vector3 p, float h, out Vector3 g)
	{
		g = p;
		float best = float.NegativeInfinity;
		foreach (RaycastHit hit in Physics.RaycastAll(p + Vector3.up * h * 12f, Vector3.down, h * 24f, ~0, QueryTriggerInteraction.Ignore))
		{
			if (hit.collider.GetComponentInParent<Player>() == null && hit.point.y > best)
			{
				best = hit.point.y;
			}
		}
		if (best == float.NegativeInfinity)
		{
			return false;
		}
		g.y = best;
		return true;
	}

	// True when something solid (not a player) stands between two points.
	private static bool Blocked(Vector3 a, Vector3 b)
	{
		foreach (RaycastHit hit in Physics.RaycastAll(a, b - a, (b - a).magnitude, ~0, QueryTriggerInteraction.Ignore))
		{
			if (hit.collider.GetComponentInParent<Player>() == null)
			{
				return true;
			}
		}
		return false;
	}

	private static Vector3 Ground(Vector3 at)
	{
		float best = float.MaxValue;
		foreach (PathSystem ps in FindObjectsByType<PathSystem>(FindObjectsSortMode.None))
		{
			foreach (path pa in ps.Paths)
			{
				foreach (tile tl in pa.Tiles)
				{
					if (tl != null)
					{
						float d = Flat(tl.transform.position - at).magnitude;
						if (d < best)
						{
							best = d;
							at.y = tl.transform.position.y;
						}
					}
				}
			}
		}
		if (Physics.Raycast(at + Vector3.up * 20f, Vector3.down, out RaycastHit hit, 40f, ~0, QueryTriggerInteraction.Ignore) && Mathf.Abs(hit.point.y - at.y) < 1f)
		{
			at.y = hit.point.y;
		}
		return at;
	}

	private void SpawnHeroes(SceneData sd)
	{
		if (sd == null)
		{
			return;
		}
		GameObject hidden = new GameObject("EndHeroesHidden");
		hidden.SetActive(false);
		List<Vector3> spots = HeroSpots();
		for (int i = 0; i < players.Count; i++)
		{
			GameObject prefab = PrefabOf(sd, players[i]);
			if (prefab == null)
			{
				continue;
			}
			GameObject m = Instantiate(prefab, hidden.transform);
			foreach (MonoBehaviour mb in m.GetComponentsInChildren<MonoBehaviour>(true))
			{
				if (!(mb is CharacterLook))
				{
					DestroyImmediate(mb);
				}
			}
			foreach (Collider c in m.GetComponentsInChildren<Collider>(true))
			{
				DestroyImmediate(c);
			}
			foreach (Rigidbody rb in m.GetComponentsInChildren<Rigidbody>(true))
			{
				DestroyImmediate(rb);
			}
			GameObject holder = new GameObject("EndHero" + i);
			holder.transform.SetPositionAndRotation(spots[i], Quaternion.LookRotation(outward, Vector3.up));
			m.transform.SetParent(holder.transform, false);
			// ULTRA look on the clone's root (the model itself, not the holder): the scanner then sees it and skips it.
			CharacterLook.Apply(m);
			heroes.Add(holder.transform);
			spawned.Add(holder);
			Animator a = m.GetComponentInChildren<Animator>(true);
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
			heroH = Mathf.Clamp(Bounds(heroes[0].gameObject).size.y, 0.05f, 5f);
		}
		foreach (Animator a in heroAnims)
		{
			SetState(a, "PLAYER_IDLE");
		}
	}

	// Victory: the winner on his summit tile, the others on the nearest path tiles around him.
	// Defeat: the four in a row in front of the volcano. Heights come from the path tiles (on the ground).
	private List<Vector3> HeroSpots()
	{
		List<Vector3> spots = new List<Vector3>();
		float h = 0.15f;
		if (outcome == Outcome.Victory)
		{
			List<Vector3> tiles = new List<Vector3>();
			foreach (PathSystem ps in FindObjectsByType<PathSystem>(FindObjectsSortMode.None))
			{
				foreach (path pa in ps.Paths)
				{
					foreach (tile tl in pa.Tiles)
					{
						if (tl != null)
						{
							tiles.Add(tl.transform.position);
						}
					}
				}
			}
			tiles = tiles.OrderBy((Vector3 p) => (p - stage).sqrMagnitude).ToList();
			// First choice: an arc around the winner on the camera side, on solid ground at the summit's height
			// (not down in the crater) and seen from the "four heroes" camera (no rock in between).
			List<Vector3> arc = new List<Vector3>();
			float[] sx = { 1.9f, -1.9f, 3.4f, -3.4f, 1.2f, -1.2f, 4.6f, -4.6f, 2.6f, -2.6f };
			float[] ox = { 0.9f, 0.9f, 0.3f, 0.3f, 2.2f, 2.2f, -0.6f, -0.6f, -1.6f, -1.6f };
			Vector3 eyeCam = stage + outward * h * 8f + Vector3.up * h * 1.8f;
			for (int c = 0; c < sx.Length; c++)
			{
				Vector3 p = stage + side * sx[c] * h + outward * ox[c] * h;
				if (GroundAt(p, h, out Vector3 g) && Mathf.Abs(g.y - stage.y) < h * 1.2f && !Blocked(g + Vector3.up * h * 0.7f, eyeCam))
				{
					arc.Add(g);
				}
			}
			for (int i = 0; i < players.Count; i++)
			{
				if (i == focus)
				{
					spots.Add(stage);
					continue;
				}
				if (arc.Count > 0)
				{
					spots.Add(arc[0]);
					arc.RemoveAt(0);
					continue;
				}
				Vector3 best = stage + side * h * 2f * (spots.Count % 2 == 0 ? 1f : -1f) - outward * h * spots.Count;
				foreach (Vector3 t in tiles)
				{
					float d = Flat(t - stage).magnitude;
					if (d > h * 1.6f && d < h * 9f && spots.All((Vector3 s) => Flat(s - t).magnitude > h * 1.6f) && Mathf.Abs(t.y - stage.y) < h * 6f)
					{
						best = t;
						break;
					}
				}
				spots.Add(best);
			}
		}
		else
		{
			for (int i = 0; i < players.Count; i++)
			{
				spots.Add(Ground(stage + side * (i - (players.Count - 1) * 0.5f) * h * 2.4f));
			}
		}
		return spots;
	}

	private static GameObject PrefabOf(SceneData sd, Player p)
	{
		switch (p.abilityType)
		{
		case AbilityType.KNIGHT_ABILITY:
			return sd.Knight_Prefab;
		case AbilityType.WITCH_ABILITY:
			return sd.Witch_Prefab;
		case AbilityType.JESTER_ABILITY:
			return sd.Jester_Prefab;
		default:
			return sd.Werewolf_Prefab;
		}
	}

	private static int TypeIndex(Player p)
	{
		switch (p.abilityType)
		{
		case AbilityType.KNIGHT_ABILITY:
			return 0;
		case AbilityType.WITCH_ABILITY:
			return 1;
		case AbilityType.JESTER_ABILITY:
			return 2;
		default:
			return 3;
		}
	}

	private static string CharacterTitle(Player p)
	{
		return new[] { "The brave Knight", "The mysterious Witch", "The clever Jester", "The wild Werewolf" }[TypeIndex(p)];
	}

	// "the Knight", "the Witch"... (subtitles next to the player's name).
	private static string Kind(Player p)
	{
		return new[] { "the Knight", "the Witch", "the Jester", "the Werewolf" }[TypeIndex(p)];
	}

	private static string VoiceOf(Player p)
	{
		return new[] { "voice_knight", "voice_witch", "voice_jester", "voice_werewolf" }[TypeIndex(p)];
	}

	private static Color ColorOf(Player p)
	{
		return new[] { new Color(0.55f, 0.78f, 1f), new Color(0.78f, 0.55f, 1f), new Color(1f, 0.82f, 0.3f), new Color(1f, 0.45f, 0.3f) }[TypeIndex(p)];
	}

	private static string PortraitOf(Player p)
	{
		return new[] { "knight", "witch", "jester", "werewolf" }[TypeIndex(p)];
	}

	private void Light(Color color, float intensityFactor, Color ambient)
	{
		if (sun != null)
		{
			StartCoroutine(LerpLight(Color.Lerp(sunColor, color, 0.7f), sunIntensity * intensityFactor, 2.5f));
		}
		RenderSettings.ambientLight = Color.Lerp(RenderSettings.ambientLight, ambient, 0.6f);
	}

	private IEnumerator LerpLight(Color c, float intensity, float dur)
	{
		Color c0 = sun.color;
		float i0 = sun.intensity;
		for (float t = 0f; t < 1f && sun != null; t += Time.deltaTime / dur)
		{
			sun.color = Color.Lerp(c0, c, t);
			sun.intensity = Mathf.Lerp(i0, intensity, t);
			yield return null;
		}
	}

	// ======================================================================
	// Results
	// ======================================================================

	private IEnumerator ShowResults(bool instant)
	{
		if (inResults)
		{
			yield break;
		}
		inResults = true;
		skipping = true;
		Debug.Log("EndCinematic: results after " + (Time.time - t0).ToString("0.0") + " s");
		if (!instant)
		{
			yield return Fade(black, black.color.a, 0.75f, 0.6f);
		}
		else
		{
			black.color = new Color(0f, 0f, 0f, 0.85f);
		}
		fleeing = false;
		subtitleGroup.alpha = 0f;
		cardGroup.alpha = 0f;
		titleGroup.alpha = 0f;
		skipGroup.alpha = 0f;
		skipGroup.blocksRaycasts = false;
		BuildResults();
		for (float t = 0f; t < 1f; t += Time.deltaTime / 0.45f)
		{
			resultsGroup.alpha = t;
			resultsPanel.localScale = Vector3.one * Mathf.LerpUnclamped(0.9f, 1f, VUI.EaseOutBack(t));
			yield return null;
		}
		resultsGroup.alpha = 1f;
		resultsPanel.localScale = Vector3.one;
		Shot("results");
		// The players read the results; CONTINUE (or 60 seconds) goes back to the menu.
		float wait = 0f;
		while (!finished && wait < 60f)
		{
			wait += Time.deltaTime;
			if (skipAt > 0f && wait > 3f)
			{
				Continue();
			}
			yield return null;
		}
		Continue();
	}

	private void BuildResults()
	{
		RectTransform root = (RectTransform)transform;
		GameObject go = new GameObject("Results", typeof(RectTransform), typeof(CanvasGroup));
		RectTransform rt = go.GetComponent<RectTransform>();
		rt.SetParent(root, false);
		rt.anchorMin = Vector2.zero;
		rt.anchorMax = Vector2.one;
		rt.offsetMin = rt.offsetMax = Vector2.zero;
		resultsGroup = go.GetComponent<CanvasGroup>();
		resultsGroup.alpha = 0f;
		bool win = outcome == Outcome.Victory;
		Color accent = win ? new Color(1f, 0.78f, 0.25f) : new Color(1f, 0.38f, 0.25f);
		int rows = Mathf.Max(1, players.Count);
		float height = 330f + rows * 118f;
		resultsPanel = VUI.Rect(rt, "Panel", new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(1240f, height));
		VUI.Img(resultsPanel, "Back", VUI.Rounded, new Color(0.13f, 0.06f, 0.04f, 0.97f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
		VUI.Img(resultsPanel, "Wash", VUI.Rounded, new Color(accent.r, accent.g, accent.b, 0.12f), new Vector2(0f, 1f - 168f / height), Vector2.one, Vector2.zero, Vector2.zero);
		VUI.Img(resultsPanel, "Frame", VUI.Frame, new Color(1f, 0.69f, 0.13f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
		TextMeshProUGUI title = VUI.Text(resultsPanel, "Title", win ? "VICTORY!" : "DEFEAT", VUI.TitleFont, 92f, accent, TextAlignmentOptions.Center);
		VUI.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(1100f, 100f));
		string sub = win ? (players.Count > 0 ? players[focus].Name + " reached the summit: the island is saved!" : "The island is saved!") : (reason == Reason.Hearts && players.Count > 0 ? players[focus].Name + " ran out of hearts: the volcano erupted." : reason == Reason.Exit ? "The heroes left the island..." : "Time is up: the volcano erupted.");
		TextMeshProUGUI st = VUI.Text(resultsPanel, "Sub", sub, VUI.TextFont, 30f, new Color(1f, 0.93f, 0.82f), TextAlignmentOptions.Center);
		VUI.Place(st.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -122f), new Vector2(1100f, 40f));
		string[] heads = { "HERO", "HEARTS", "SIDE QUESTS", "ELO" };
		float[] colX = { -330f, 120f, 300f, 480f };
		for (int c = 0; c < heads.Length; c++)
		{
			TextMeshProUGUI h = VUI.Text(resultsPanel, "Head" + c, heads[c], VUI.TextFont, 20f, new Color(1f, 0.69f, 0.13f), TextAlignmentOptions.Center);
			h.characterSpacing = 6f;
			VUI.Place(h.rectTransform, new Vector2(0.5f, 1f), new Vector2(colX[c], -186f), new Vector2(c == 0 ? 420f : 200f, 28f));
		}
		// Winner first (victory), then by Elo gained in this game.
		List<int> order = Enumerable.Range(0, players.Count).OrderByDescending((int i) => win && i == focus ? 1 : 0).ThenByDescending((int i) => players[i].Elo - Start(i)).ToList();
		for (int r = 0; r < order.Count; r++)
		{
			int i = order[r];
			Player p = players[i];
			float y = -232f - r * 118f;
			RectTransform row = VUI.Rect(resultsPanel, "Row" + r, new Vector2(0.5f, 1f), new Vector2(0f, y - 50f), new Vector2(1160f, 104f));
			VUI.Img(row, "Back", VUI.Rounded, new Color(1f, 1f, 1f, r % 2 == 0 ? 0.06f : 0.03f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).raycastTarget = false;
			Texture2D portrait = Resources.Load<Texture2D>("notify/portrait_" + PortraitOf(p));
			if (portrait != null)
			{
				RawImage pi = new GameObject("Portrait", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
				pi.rectTransform.SetParent(row, false);
				pi.rectTransform.anchorMin = pi.rectTransform.anchorMax = new Vector2(0f, 0.5f);
				pi.rectTransform.anchoredPosition = new Vector2(62f, 0f);
				pi.rectTransform.sizeDelta = new Vector2(88f, 88f);
				pi.texture = portrait;
				pi.raycastTarget = false;
			}
			string badge = win && i == focus ? "  <color=#FFC94A>WINNER</color>" : (!win && reason == Reason.Hearts && i == focus ? "  <color=#FF7060>fallen</color>" : "");
			TextMeshProUGUI name = VUI.Text(row, "Name", p.Name + badge, VUI.TitleFont, 46f, ColorOf(p), TextAlignmentOptions.Left);
			name.richText = true;
			VUI.Place(name.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(colX[0] + 92f, 14f), new Vector2(420f, 56f));
			TextMeshProUGUI ch = VUI.Text(row, "Char", CharacterTitle(p), VUI.TextFont, 22f, new Color(1f, 0.9f, 0.8f, 0.75f), TextAlignmentOptions.Left);
			VUI.Place(ch.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(colX[0] + 92f, -26f), new Vector2(420f, 30f));
			Cell(row, colX[1], Mathf.Max(0, p.Health).ToString());
			Cell(row, colX[2], ChallengeDirector.SideQuestsOf(i).ToString());
			long d = p.Elo - Start(i);
			Cell(row, colX[3], $"{p.Elo}  <size=70%><color={(d >= 0 ? "#7CFF8A" : "#FF7060")}>({(d >= 0 ? "+" : "")}{d})</color></size>");
			if (win && i == focus)
			{
				Texture2D trophy = Resources.Load<Texture2D>("notify/icon_trophy");
				if (trophy != null)
				{
					RawImage ti = new GameObject("Trophy", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
					ti.rectTransform.SetParent(row, false);
					ti.rectTransform.anchorMin = ti.rectTransform.anchorMax = new Vector2(0f, 0.5f);
					ti.rectTransform.anchoredPosition = new Vector2(96f, -28f);
					ti.rectTransform.sizeDelta = new Vector2(40f, 40f);
					ti.texture = trophy;
					ti.raycastTarget = false;
				}
			}
		}
		Button b = VUI.MakeButton(resultsPanel, "CONTINUE", new Vector2(0f, -height / 2f + 64f), new Vector2(340f, 84f), new Color(0.55f, 0.18f, 0.08f), Continue);
		((RectTransform)b.transform).anchorMin = ((RectTransform)b.transform).anchorMax = new Vector2(0.5f, 0.5f);
	}

	private long Start(int i)
	{
		return eloStart != null && i < eloStart.Length ? eloStart[i] : players[i].Elo;
	}

	private static void Cell(RectTransform row, float x, string text)
	{
		TextMeshProUGUI t = VUI.Text(row, "Cell", text, VUI.TitleFont, 44f, Color.white, TextAlignmentOptions.Center);
		t.richText = true;
		VUI.Place(t.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(x, 0f), new Vector2(220f, 60f));
	}

	private void Continue()
	{
		if (finished)
		{
			return;
		}
		finished = true;
		Debug.Log("EndCinematic: continue -> menu after " + (Time.time - t0).ToString("0.0") + " s");
		StartCoroutine(Leave());
	}

	private IEnumerator Leave()
	{
		yield return Fade(black, black.color.a, 1f, 0.5f);
		foreach (AudioSource s in tracks.Values)
		{
			if (s != null)
			{
				s.Stop();
			}
		}
		foreach (GameObject g in spawned)
		{
			if (g != null)
			{
				Destroy(g);
			}
		}
		Running = false;
		AudioListener.pause = false;
		System.Action done = onDone;
		onDone = null;
		try
		{
			done?.Invoke();   // Game_logic.EndGame -> GameManager.End -> main menu
		}
		catch (System.Exception e)
		{
			Debug.LogError("EndCinematic: end of game failed: " + e);
		}
		Destroy(gameObject);
	}

	private void OnDestroy()
	{
		Running = false;
		AudioListener.pause = false;
	}

	// ======================================================================
	// Camera, sound, UI helpers
	// ======================================================================

	private static Vector3 P(float x, float y, float z)
	{
		return new Vector3(x, y, z);
	}

	// A direction (flat) around the winner from which the camera sees him with no other hero in between
	// and no rock of the summit in the way. Tries the winner's own facing first, then turns around him.
	private Vector3 ClearView(Transform w)
	{
		Vector3 f0 = Flat(w.forward).normalized;
		if (f0.sqrMagnitude < 0.01f)
		{
			f0 = outward;
		}
		float[] angles = { 0f, 35f, -35f, 70f, -70f, 110f, -110f, 150f, -150f, 180f };
		foreach (float deg in angles)
		{
			Vector3 f = Quaternion.AngleAxis(deg, Vector3.up) * f0;
			Vector3 camP = w.position + f * heroH * 3.2f + Vector3.up * heroH * 0.4f;
			bool clear = true;
			foreach (Transform h in heroes)
			{
				if (h == w)
				{
					continue;
				}
				Vector3 a = Flat(h.position - w.position);
				Vector3 seg = Flat(camP - w.position);
				float t = Mathf.Clamp01(Vector3.Dot(a, seg) / Mathf.Max(1e-6f, seg.sqrMagnitude));
				if ((a - seg * t).magnitude < heroH * 1.2f)
				{
					clear = false;
					break;
				}
			}
			Vector3 eye = w.position + Vector3.up * heroH * 0.8f;
			if (clear)
			{
				foreach (RaycastHit hit in Physics.RaycastAll(eye, camP - eye, (camP - eye).magnitude, ~0, QueryTriggerInteraction.Ignore))
				{
					if (hit.collider.GetComponentInParent<Player>() == null)
					{
						clear = false;
						break;
					}
				}
			}
			if (clear)
			{
				return f;
			}
		}
		return f0;
	}

	private static Vector3 Flat(Vector3 v)
	{
		v.y = 0f;
		return v;
	}

	private static Vector3 Orbit(Vector3 c, float deg, float radius, float height)
	{
		float a = deg * Mathf.Deg2Rad;
		return new Vector3(c.x + Mathf.Cos(a) * radius, height, c.z + Mathf.Sin(a) * radius);
	}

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

	private IEnumerator MoveOrbit(Vector3 c, float fromDeg, float toDeg, float r0, float r1, float h0, float h1, float dur, string shotName)
	{
		bool shot = false;
		for (float t = 0f; t < 1f; t += Time.deltaTime / dur)
		{
			float e = t * t * (3f - 2f * t);
			CameraAt(Orbit(c, Mathf.Lerp(fromDeg, toDeg, e), Mathf.Lerp(r0, r1, e), Mathf.Lerp(h0, h1, e)), c + Vector3.up, 45f);
			if (!shot && t > 0.55f)
			{
				shot = true;
				Shot(shotName);
			}
			yield return null;
		}
	}

	private IEnumerator Shake(float peak, float dur)
	{
		for (float t = 0f; t < 1f; t += Time.deltaTime / dur)
		{
			shake = peak * (1f - t);
			yield return null;
		}
		shake = 0f;
	}

	private static void Shot(string name)
	{
		if (shotPrefix != null)
		{
			ScreenCapture.CaptureScreenshot(shotPrefix + "_" + name + ".png");
			Debug.Log("EndCinematic: screenshot " + name);
		}
	}

	private AudioSource NewSource(float volume, bool loop)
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
		AudioClip c = Resources.Load<AudioClip>("ending/" + name);
		if (c == null)
		{
			c = Resources.Load<AudioClip>("intro/" + name);
		}
		if (c == null)
		{
			Debug.LogWarning("EndCinematic: missing sound " + name);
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
			s = NewSource(volume, loop);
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

	// A narrator line without a subtitle (the big titles).
	private IEnumerator Speak(string key, float delay)
	{
		yield return new WaitForSeconds(delay);
		if (!skipping && !inResults)
		{
			narrator.Say(key);
		}
	}

	private void BuildUI()
	{
		titleFont = VUI.TitleFont;
		textFont = VUI.TextFont;
		Canvas c = gameObject.AddComponent<Canvas>();
		c.renderMode = RenderMode.ScreenSpaceOverlay;
		c.sortingOrder = 31000;
		CanvasScaler cs = gameObject.AddComponent<CanvasScaler>();
		cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		cs.referenceResolution = new Vector2(1920f, 1080f);
		cs.matchWidthOrHeight = 0.5f;
		gameObject.AddComponent<GraphicRaycaster>();
		RectTransform root = (RectTransform)transform;
		tint = Full(root, "Tint", new Color(1f, 0.4f, 0.1f, 0f));
		barTop = Bar(root, "BarTop", top: true);
		barBottom = Bar(root, "BarBottom", top: false);
		subtitleGroup = Group(root, "Subtitle", new Vector2(0.5f, 0f), new Vector2(-40f, 59f), new Vector2(1380f, 110f), out RectTransform srt);
		subtitle = Text(srt, textFont, 40f, new Color(1f, 0.95f, 0.85f), TextAlignmentOptions.Center);
		subtitle.fontStyle = FontStyles.Italic;
		subtitle.outlineWidth = 0.18f;
		subtitle.outlineColor = new Color32(0, 0, 0, 200);
		cardGroup = Group(root, "Card", new Vector2(0f, 0.5f), new Vector2(560f, -40f), new Vector2(900f, 300f), out RectTransform hrt);
		cardName = Text(hrt, titleFont, 100f, Color.white, TextAlignmentOptions.BottomLeft);
		cardName.rectTransform.anchorMin = new Vector2(0f, 0.42f);
		cardName.outlineWidth = 0.2f;
		cardName.outlineColor = new Color32(30, 10, 5, 255);
		cardLine = Text(hrt, textFont, 36f, new Color(1f, 0.94f, 0.85f), TextAlignmentOptions.TopLeft);
		cardLine.rectTransform.anchorMax = new Vector2(1f, 0.4f);
		cardLine.outlineWidth = 0.16f;
		cardLine.outlineColor = new Color32(0, 0, 0, 220);
		titleGroup = Group(root, "BigTitle", new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(1600f, 400f), out titleRt);
		// A soft dark band under the subtitle: white text over the bright sky was hard to read.
		Image shade = new GameObject("Shade", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
		shade.rectTransform.SetParent(titleRt, false);
		shade.rectTransform.anchorMin = new Vector2(0.24f, 0.02f);
		shade.rectTransform.anchorMax = new Vector2(0.76f, 0.3f);
		shade.rectTransform.offsetMin = shade.rectTransform.offsetMax = Vector2.zero;
		shade.sprite = VUI.Rounded;
		shade.type = Image.Type.Sliced;
		shade.color = new Color(0f, 0f, 0f, 0.42f);
		shade.raycastTarget = false;
		bigTitle = Text(titleRt, titleFont, 220f, Color.white, TextAlignmentOptions.Center);
		bigTitle.rectTransform.anchorMin = new Vector2(0f, 0.3f);
		bigTitle.outlineWidth = 0.22f;
		bigTitle.outlineColor = new Color32(40, 10, 0, 255);
		bigSub = Text(titleRt, textFont, 44f, new Color(1f, 0.95f, 0.85f), TextAlignmentOptions.Top);
		bigSub.rectTransform.anchorMax = new Vector2(1f, 0.3f);
		bigSub.fontStyle = FontStyles.Italic;
		bigSub.outlineWidth = 0.18f;
		bigSub.outlineColor = new Color32(0, 0, 0, 220);
		black = Full(root, "Black", new Color(0f, 0f, 0f, 1f));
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
		r.SetParent(root, false);
		r.anchorMin = new Vector2(0f, top ? 1f : 0f);
		r.anchorMax = new Vector2(1f, top ? 1f : 0f);
		r.pivot = new Vector2(0.5f, top ? 1f : 0f);
		r.sizeDelta = Vector2.zero;
		img.color = Color.black;
		img.raycastTarget = false;
		return img;
	}

	private static void Stretch(RectTransform r, RectTransform parent)
	{
		r.SetParent(parent, false);
		r.anchorMin = Vector2.zero;
		r.anchorMax = Vector2.one;
		r.offsetMin = Vector2.zero;
		r.offsetMax = Vector2.zero;
	}

	private static CanvasGroup Group(RectTransform root, string name, Vector2 anchor, Vector2 pos, Vector2 size, out RectTransform rt)
	{
		GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup));
		rt = go.GetComponent<RectTransform>();
		rt.SetParent(root, false);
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
				Debug.LogWarning("EndCinematic: font " + font.name + " unusable: " + e.Message);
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
			for (float w = 0f; narrator.IsTalking && w < 1.5f; w += Time.deltaTime)
			{
				yield return null;
			}
			if (skipping || inResults)
			{
				yield break;
			}
			hold = Mathf.Max(hold, narrator.Say(voice) - 0.2f);
		}
		subtitle.text = line;
		yield return FadeGroup(subtitleGroup, 0f, 1f, 0.45f);
		yield return new WaitForSeconds(hold);
		if (subtitle.text == line && !inResults)
		{
			yield return FadeGroup(subtitleGroup, 1f, 0f, 0.45f);
		}
	}

	private IEnumerator Card(string name, string line, Color color, float hold)
	{
		cardName.text = name;
		cardName.color = color;
		cardLine.text = line;
		RectTransform r = (RectTransform)cardGroup.transform;
		Vector2 basePos = new Vector2(560f, -40f);
		for (float t = 0f; t < 1f; t += Time.deltaTime / 0.4f)
		{
			float e = 1f - Mathf.Pow(1f - t, 3f);
			cardGroup.alpha = t;
			r.anchoredPosition = basePos + new Vector2(-120f * (1f - e), 0f);
			yield return null;
		}
		cardGroup.alpha = 1f;
		r.anchoredPosition = basePos;
		yield return new WaitForSeconds(Mathf.Max(0.2f, hold - 0.8f));
		if (cardName.text == name && !inResults)
		{
			yield return FadeGroup(cardGroup, 1f, 0f, 0.4f);
		}
	}

	private IEnumerator BigTitle(string title, string sub, Color color, float hold)
	{
		bigTitle.text = title;
		bigTitle.color = color;
		bigSub.text = sub;
		Vector3 big = Vector3.one * 1.4f;
		for (float t = 0f; t < 1f; t += Time.deltaTime / 0.7f)
		{
			float e = 1f - Mathf.Pow(1f - t, 3f);
			titleGroup.alpha = Mathf.Clamp01(t * 1.6f);
			titleRt.localScale = Vector3.Lerp(big, Vector3.one, e);
			yield return null;
		}
		titleGroup.alpha = 1f;
		titleRt.localScale = Vector3.one;
		for (float t = 0f; t < hold; t += Time.deltaTime)
		{
			titleRt.localScale = Vector3.one * (1f + 0.02f * Mathf.Sin(t * 3f));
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

	private static void SetState(Animator a, string state)
	{
		if (a == null)
		{
			return;
		}
		int hash = Animator.StringToHash(state);
		if (a.HasState(0, hash))
		{
			a.CrossFadeInFixedTime(hash, 0.25f, 0);
		}
		else if (a.HasState(0, Animator.StringToHash("PLAYER_WIN")))
		{
			a.CrossFadeInFixedTime("PLAYER_WIN", 0.25f, 0);
		}
	}

	private static Bounds Bounds(GameObject go)
	{
		Renderer[] rs = go.GetComponentsInChildren<Renderer>().Where((Renderer r) => !(r is ParticleSystemRenderer)).ToArray();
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
