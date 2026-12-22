using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Volcano Rush v4 - three new side quests that work on any tile of the map (their reward does not
// depend on a place, unlike the maze, the potions and the cave which lead to fixed shortcuts):
//
//   LavaTimingQuest     precision : stop the rune in the safe zone, 2 hits out of 3 -> Tailwind (+2 tiles)
//   RuneMemoryQuest     memory    : repeat the sequence of runes (4 then 5)          -> power restored (or a heart)
//   LightningQuizQuest  speed     : 3 questions, 8 seconds each, 2 right answers     -> +1 heart
//
// They follow the same rules as the existing mini-games:
//  * Online, only the player whose turn it is plays; the others see who is playing and wait.
//    The result (0 lost, 1 won, 2 skipped) goes through NetGame.SideQuestResult, so the reward is
//    applied at the same moment on every computer (NetGame.OpenSideQuest).
//  * Local randomness (where the safe zone is, which runes, which questions) uses UnityEngine.Random:
//    only the playing computer uses it, the others only receive the result.
//  * EndQuizGame() can be called from outside (tests, end of the game): it ends the quest as lost.
// The ChallengeDirector decides when they appear (at least 2 side quests per player and per game).
public abstract class RuntimeSideQuest : Quiz
{
	protected enum Phase { Intro, Play, Done }

	public abstract string QuestName { get; }

	public abstract string QuestTag { get; }        // "PRECISION", "MEMORY", "SPEED"

	public abstract string RewardText { get; }

	public abstract Color Accent { get; }

	protected abstract string Rules { get; }

	protected Phase phase = Phase.Intro;

	protected RectTransform content;                 // area where each quest draws its game

	protected TextMeshProUGUI hint;

	private GameObject canvasGo;

	private CanvasGroup group;

	private bool ended, rewarded;

	private AudioSource sfx;

	public bool Won { get; private set; }

	public bool Finished => ended;

	// Tests: plays the quest perfectly (TestBoot -testsidequests).
	public bool AutoWin;

	public static int Started;

	public override void StartQuiz()
	{
		Started++;
		Debug.Log($"SideQuest: {QuestName} starts for {(player != null ? player.Name : "?")}");
		Build();
		NetGame.OpenSideQuest(GetType().Name, r =>
		{
			if (r == 1)
			{
				Finish(true);
			}
			else
			{
				Finish(false);
			}
		});
		if (ended || NetGame.CatchingUp)
		{
			return;   // replay: the result arrives at once
		}
		bool spectator = NetGame.Online && !NetGame.IsController;
		StartCoroutine(spectator ? Spectate() : Run());
	}

	private IEnumerator Run()
	{
		yield return Appear();
		phase = Phase.Play;
		yield return Play();
	}

	private IEnumerator Spectate()
	{
		yield return Appear();
		hint.text = (player != null ? player.Name : "A player") + " is taking on this challenge...";
		float t = 0f;
		while (!ended)
		{
			t += Time.deltaTime;
			hint.alpha = 0.6f + 0.4f * Mathf.Sin(t * 4f);
			yield return null;
		}
	}

	// The game itself: calls Report(true / false) once.
	protected abstract IEnumerator Play();

	// The playing computer reports its result (online: sent to everybody, applied on the echo).
	protected void Report(bool win)
	{
		if (ended || phase == Phase.Done)
		{
			return;
		}
		phase = Phase.Done;
		if (NetGame.SideQuestResult(win ? 1 : 0))
		{
			hint.text = "...";
			return;
		}
		Finish(win);
	}

	public override void EndQuizGame()
	{
		// Called from outside (tests, game over): the quest ends as lost.
		if (!ended)
		{
			Finish(false);
		}
	}

	private void Finish(bool win)
	{
		if (ended)
		{
			return;
		}
		ended = true;
		phase = Phase.Done;
		Won = win;
		Debug.Log($"SideQuest: {QuestName} {(win ? "WON" : "lost")} by {(player != null ? player.Name : "?")}");
		StopAllCoroutines();
		StartCoroutine(Outro(win));
	}

	private IEnumerator Outro(bool win)
	{
		Sound(win ? "sq_good" : "sq_bad", 0.9f);
		if (hint != null)
		{
			hint.text = win ? "<color=#7CFF8A>CHALLENGE WON!</color>  " + RewardText : "<color=#FF7060>Challenge failed...</color>  Better luck next time!";
			hint.alpha = 1f;
		}
		yield return new WaitForSeconds(1.6f);
		float t = 0f;
		while (t < 1f && group != null)
		{
			t += Time.deltaTime / 0.35f;
			group.alpha = 1f - t;
			yield return null;
		}
		if (canvasGo != null)
		{
			Destroy(canvasGo);
		}
		if (win && player != null && !rewarded)
		{
			rewarded = true;
			bool done = false;
			UnityEngine.Events.UnityAction l = () => done = true;
			player.End_Effect.AddListener(l);
			GiveReward(player);
			float wait = 0f;
			while (!done && wait < 15f)
			{
				wait += Time.deltaTime;
				yield return null;
			}
			player.End_Effect.RemoveListener(l);
		}
		yield return new WaitForSeconds(0.5f);
		EndQuiz.Invoke();
	}

	protected abstract void GiveReward(Player p);

	private void OnDestroy()
	{
		if (canvasGo != null)
		{
			Destroy(canvasGo);
		}
	}

	// ---------------- shared look (same colours as the game's UI) ----------------

	private void Build()
	{
		canvasGo = new GameObject("SideQuest " + QuestName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
		Canvas c = canvasGo.GetComponent<Canvas>();
		c.renderMode = RenderMode.ScreenSpaceOverlay;
		c.sortingOrder = 28000;   // above the game UI, below the notifications (29500)
		CanvasScaler cs = canvasGo.GetComponent<CanvasScaler>();
		cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		cs.referenceResolution = new Vector2(1920f, 1080f);
		cs.matchWidthOrHeight = 0.5f;
		group = canvasGo.GetComponent<CanvasGroup>();
		group.alpha = 0f;
		sfx = canvasGo.AddComponent<AudioSource>();
		sfx.playOnAwake = false;
		RectTransform root = (RectTransform)canvasGo.transform;
		VUI.Img(root, "Dim", null, new Color(0f, 0f, 0f, 0.55f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
		RectTransform panel = VUI.Rect(root, "Panel", new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(1180f, 760f));
		VUI.Img(panel, "Back", VUI.Rounded, new Color(0.13f, 0.06f, 0.04f, 1f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
		VUI.Img(panel, "Wash", VUI.Rounded, new Color(Accent.r, Accent.g, Accent.b, 0.13f), new Vector2(0f, 0.78f), Vector2.one, Vector2.zero, Vector2.zero);
		VUI.Img(panel, "Frame", VUI.Frame, new Color(1f, 0.69f, 0.13f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
		TextMeshProUGUI tag = VUI.Text(panel, "Tag", "SIDE QUEST  -  " + QuestTag, VUI.TextFont, 24f, Accent, TextAlignmentOptions.Center);
		VUI.Place(tag.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(1000f, 34f));
		tag.characterSpacing = 10f;
		TextMeshProUGUI title = VUI.Text(panel, "Title", QuestName, VUI.TitleFont, 76f, Color.Lerp(Accent, Color.white, 0.35f), TextAlignmentOptions.Center);
		VUI.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -62f), new Vector2(1100f, 90f));
		string who = player != null ? player.Name : "Hero";
		TextMeshProUGUI rules = VUI.Text(panel, "Rules", Rules.Replace("{who}", who) + "\n<color=#FFC24A>Reward: " + RewardText + "</color>", VUI.TextFont, 27f, new Color(1f, 0.93f, 0.82f), TextAlignmentOptions.Center);
		VUI.Place(rules.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -156f), new Vector2(1060f, 86f));
		rules.enableWordWrapping = true;
		content = VUI.Rect(panel, "Content", new Vector2(0.5f, 0.5f), new Vector2(0f, -60f), new Vector2(1100f, 400f));
		hint = VUI.Text(panel, "Hint", "", VUI.TextFont, 30f, Color.white, TextAlignmentOptions.Center);
		VUI.Place(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 34f), new Vector2(1100f, 50f));
		hint.richText = true;
	}

	private IEnumerator Appear()
	{
		Sound("sq_ping", 0.8f);
		float t = 0f;
		RectTransform panel = (RectTransform)canvasGo.transform.Find("Panel");
		while (t < 1f)
		{
			t += Time.deltaTime / 0.35f;
			group.alpha = Mathf.Clamp01(t * 1.4f);
			panel.localScale = Vector3.one * Mathf.LerpUnclamped(0.85f, 1f, VUI.EaseOutBack(Mathf.Clamp01(t)));
			yield return null;
		}
		panel.localScale = Vector3.one;
		yield return new WaitForSeconds(0.8f);
	}

	protected void Sound(string clip, float volume, float pitch = 1f)
	{
		if (sfx == null)
		{
			return;
		}
		AudioClip c = Resources.Load<AudioClip>("ending/" + clip);
		if (c != null)
		{
			sfx.pitch = pitch;
			sfx.PlayOneShot(c, volume);
		}
	}

	// Keyboard or click: true when the player pressed "go" this frame.
	protected static bool PressedGo()
	{
		return !NetChat.Typing && (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter));
	}
}

// ------------------------------------------------------------------ precision
public class LavaTimingQuest : RuntimeSideQuest
{
	public override string QuestName => "Lava Timing";

	public override string QuestTag => "PRECISION";

	public override string RewardText => "Tailwind (+2 tiles)";

	public override Color Accent => new Color(1f, 0.45f, 0.15f);

	protected override string Rules => "{who} must cross a river of lava on floating stones. Press SPACE (or STOP!) when the rune is in the golden zone. 2 hits out of 3 to cross.";

	private bool pressed;

	protected override IEnumerator Play()
	{
		RectTransform bar = VUI.Rect(content, "Bar", new Vector2(0.5f, 0.5f), new Vector2(0f, 70f), new Vector2(940f, 84f));
		Image lava = VUI.Img(bar, "Lava", VUI.Rounded, Color.white, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
		lava.sprite = VUI.Gradient(new Color(0.45f, 0.04f, 0.02f), new Color(1f, 0.42f, 0.05f));
		lava.type = Image.Type.Simple;
		RectTransform zone = VUI.Rect(bar, "Zone", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(150f, 84f));
		Image zoneImg = VUI.Img(zone, "Gold", VUI.Rounded, new Color(1f, 0.82f, 0.25f, 0.95f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
		RectTransform marker = VUI.Rect(bar, "Rune", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(18f, 130f));
		VUI.Img(marker, "Glow", VUI.Rounded, Color.white, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
		Image[] dots = new Image[3];
		for (int i = 0; i < 3; i++)
		{
			RectTransform d = VUI.Rect(content, "Dot" + i, new Vector2(0.5f, 0.5f), new Vector2((i - 1) * 70f, -60f), new Vector2(46f, 46f));
			dots[i] = VUI.Img(d, "Dot", VUI.Circle, new Color(1f, 1f, 1f, 0.18f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
		}
		Button stop = VUI.MakeButton(content, "STOP!", new Vector2(0f, -150f), new Vector2(300f, 84f), Accent, () => pressed = true);
		float[] zoneW = { 170f, 135f, 105f };
		float[] speed = { 620f, 820f, 1020f };
		int hits = 0;
		for (int round = 0; round < 3; round++)
		{
			float w = zoneW[round];
			float zx = Random.Range(w * 0.5f + 40f, 940f - w * 0.5f - 40f);
			zone.sizeDelta = new Vector2(w, 84f);
			zone.anchoredPosition = new Vector2(zx, 0f);
			zoneImg.color = new Color(1f, 0.82f, 0.25f, 0.95f);
			hint.text = $"Stone {round + 1} of 3  -  press SPACE when the rune is in the gold!";
			yield return new WaitForSeconds(0.5f);
			float x = 0f, dir = 1f, t = 0f;
			pressed = false;
			bool hit = false;
			while (t < 7f)
			{
				t += Time.deltaTime;
				x += dir * speed[round] * Time.deltaTime;
				if (x > 940f)
				{
					x = 940f;
					dir = -1f;
				}
				if (x < 0f)
				{
					x = 0f;
					dir = 1f;
				}
				marker.anchoredPosition = new Vector2(x, 0f);
				bool inZone = Mathf.Abs(x - zx) <= w * 0.5f;
				if (AutoWin && inZone && Mathf.Abs(x - zx) < w * 0.25f)
				{
					pressed = true;
				}
				if (PressedGo())
				{
					pressed = true;
				}
				if (pressed)
				{
					hit = inZone;
					break;
				}
				yield return null;
			}
			if (hit)
			{
				hits++;
			}
			dots[round].color = hit ? new Color(0.36f, 0.88f, 0.42f) : new Color(1f, 0.32f, 0.25f);
			zoneImg.color = hit ? new Color(0.36f, 0.88f, 0.42f) : new Color(1f, 0.32f, 0.25f);
			Sound(hit ? "sq_ping" : "sq_tick", 1f, hit ? 1.2f : 0.7f);
			hint.text = hit ? "Safe!" : "Splash! The stone sank...";
			yield return new WaitForSeconds(0.8f);
			if (hits >= 2 || hits + (2 - round) < 2)
			{
				break;   // already won, or impossible to win now
			}
		}
		stop.interactable = false;
		Report(hits >= 2);
	}

	protected override void GiveReward(Player p)
	{
		p.ExtraStepsBuff(2);
	}
}

// ------------------------------------------------------------------ memory
public class RuneMemoryQuest : RuntimeSideQuest
{
	public override string QuestName => "Rune Memory";

	public override string QuestTag => "MEMORY";

	public override string RewardText => "power restored (or +1 heart)";

	public override Color Accent => new Color(0.74f, 0.5f, 1f);

	protected override string Rules => "An ancient door is sealed by magic runes. Watch the runes light up, then repeat the order (click them or press 1-4). Two spells: 4 runes, then 5.";

	private static readonly Color[] RuneColors = { new Color(1f, 0.33f, 0.25f), new Color(0.3f, 0.62f, 1f), new Color(0.36f, 0.9f, 0.45f), new Color(1f, 0.8f, 0.2f) };

	private static readonly string[] RuneIcons = { "icon_volcano", "icon_witch", "icon_speed", "icon_shield" };

	private Image[] runes;

	private int clicked = -1;

	protected override IEnumerator Play()
	{
		runes = new Image[4];
		for (int i = 0; i < 4; i++)
		{
			int k = i;
			RectTransform r = VUI.Rect(content, "Rune" + i, new Vector2(0.5f, 0.5f), new Vector2((i - 1.5f) * 230f, 40f), new Vector2(180f, 180f));
			runes[i] = VUI.Img(r, "Orb", VUI.Circle, Dark(RuneColors[i]), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
			runes[i].raycastTarget = true;
			Button b = r.gameObject.AddComponent<Button>();
			b.targetGraphic = runes[i];
			b.onClick.AddListener(() => clicked = k);
			Texture2D icon = Resources.Load<Texture2D>("notify/" + RuneIcons[i]);
			if (icon != null)
			{
				RawImage ri = new GameObject("Icon", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
				ri.rectTransform.SetParent(r, false);
				ri.rectTransform.sizeDelta = new Vector2(96f, 96f);
				ri.texture = icon;
				ri.raycastTarget = false;
			}
			TextMeshProUGUI num = VUI.Text(r, "Key", (i + 1).ToString(), VUI.TitleFont, 34f, new Color(1f, 1f, 1f, 0.8f), TextAlignmentOptions.Center);
			VUI.Place(num.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, -40f), new Vector2(60f, 40f));
		}
		// The player reads the rules first: READY (or SPACE) starts the spell, then 3-2-1.
		bool ready = AutoWin;
		Button go = VUI.MakeButton(content, "READY!", new Vector2(0f, -150f), new Vector2(300f, 80f), Accent, () => ready = true);
		hint.text = "Read the rules, then press <color=#FFC24A>READY</color> (or SPACE) to start.";
		for (float w = 0f; !ready && w < 20f; w += Time.deltaTime)
		{
			if (PressedGo())
			{
				ready = true;
			}
			yield return null;
		}
		Destroy(go.gameObject);
		for (int c = 3; c > 0; c--)
		{
			hint.text = $"Watch the runes in... <color=#FFC24A>{c}</color>";
			Sound("sq_tick", 0.8f);
			yield return new WaitForSeconds(0.8f);
		}
		List<int> seq = new List<int>();
		int[] lengths = { 4, 5 };
		foreach (int len in lengths)
		{
			while (seq.Count < len)
			{
				int n = Random.Range(0, 4);
				if (seq.Count > 0 && n == seq[seq.Count - 1])
				{
					n = (n + 1 + Random.Range(0, 3)) % 4;
				}
				seq.Add(n);
			}
			hint.text = $"Watch the {len} runes...";
			yield return new WaitForSeconds(0.9f);
			foreach (int s in seq)
			{
				yield return Flash(s, 0.7f);              // slower than v4 (0.5 s + 0.15 s): easier to follow
				yield return new WaitForSeconds(0.35f);
			}
			hint.text = "Your turn: repeat the runes!";
			for (int i = 0; i < seq.Count; i++)
			{
				clicked = -1;
				float t = 0f;
				while (clicked < 0 && t < 8f)
				{
					t += Time.deltaTime;
					for (int k = 0; k < 4; k++)
					{
						if (!NetChat.Typing && (Input.GetKeyDown(KeyCode.Alpha1 + k) || Input.GetKeyDown(KeyCode.Keypad1 + k)))
						{
							clicked = k;
						}
					}
					if (AutoWin && t > 0.35f)
					{
						clicked = seq[i];
					}
					yield return null;
				}
				if (clicked != seq[i])
				{
					if (clicked >= 0)
					{
						StartCoroutine(Flash(clicked, 0.3f, true));
					}
					hint.text = clicked < 0 ? "Too slow... the seal closes." : "Wrong rune! The seal closes.";
					yield return new WaitForSeconds(0.9f);
					Report(false);
					yield break;
				}
				StartCoroutine(Flash(clicked, 0.25f));
			}
			hint.text = len == 4 ? "The first seal breaks! Get ready for the second one..." : "The door opens!";
			Sound("sq_good", 0.6f, 1.15f);
			yield return new WaitForSeconds(len == 4 ? 2f : 1f);
		}
		Report(true);
	}

	private IEnumerator Flash(int i, float time, bool wrong = false)
	{
		Sound("sq_ping", 0.9f, 0.8f + i * 0.18f);
		Image img = runes[i];
		Color on = wrong ? new Color(1f, 0.2f, 0.2f) : Color.Lerp(RuneColors[i], Color.white, 0.25f);
		float t = 0f;
		while (t < time)
		{
			t += Time.deltaTime;
			float k = Mathf.Sin(Mathf.Clamp01(t / time) * Mathf.PI);
			img.color = Color.Lerp(Dark(RuneColors[i]), on, k);
			img.rectTransform.parent.localScale = Vector3.one * (1f + 0.12f * k);
			yield return null;
		}
		img.color = Dark(RuneColors[i]);
		img.rectTransform.parent.localScale = Vector3.one;
	}

	private static Color Dark(Color c)
	{
		return Color.Lerp(c, Color.black, 0.55f);
	}

	protected override void GiveReward(Player p)
	{
		if (p.abilityCooldown > 0)
		{
			p.RefreshCooldown();
		}
		else
		{
			p.HealthBuff(1, "The runes heal!");
		}
	}
}

// ------------------------------------------------------------------ speed (questions)
public class LightningQuizQuest : RuntimeSideQuest
{
	public override string QuestName => "Lightning Quiz";

	public override string QuestTag => "SPEED";

	public override string RewardText => "+1 heart";

	public override Color Accent => new Color(0.35f, 0.75f, 1f);

	protected override string Rules => "A storm spirit tests {who}: 3 quick questions, 8 seconds each. Get at least 2 right!";

	private int chosen = -1;

	protected override IEnumerator Play()
	{
		List<Question> pool = new List<Question>();
		foreach (string cat in new[] { "general", "science", "sports" })
		{
			pool.AddRange(Resources.LoadAll<Question>("Questions/" + cat).Where((Question q) => q != null && q.Answers != null && q.Answers.Length >= 2 && q.GetCorrectAnswers().Count == 1 && q.Difficulty <= 5 && q.Info.Length <= 110));
		}
		if (pool.Count < 3)
		{
			Debug.LogWarning("SideQuest: Lightning Quiz has no questions, skipped");
			hint.text = "The storm passes by...";
			yield return new WaitForSeconds(1f);
			Report(false);
			yield break;
		}
		// Everything is placed from the TOP of the content area (question, timer, 2 rows of answers),
		// so the answers stay inside the panel, above the hint line, at every screen size.
		TextMeshProUGUI qText = VUI.Text(content, "Question", "", VUI.TextFont, 36f, Color.white, TextAlignmentOptions.Center);
		VUI.Place(qText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -28f), new Vector2(1040f, 100f));
		qText.enableWordWrapping = true;
		qText.enableAutoSizing = true;
		qText.fontSizeMin = 22f;
		qText.fontSizeMax = 36f;
		RectTransform timer = VUI.Rect(content, "Timer", new Vector2(0.5f, 1f), new Vector2(0f, -146f), new Vector2(1040f, 14f));
		VUI.Img(timer, "Back", VUI.Rounded, new Color(1f, 1f, 1f, 0.15f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
		Image fill = VUI.Img(timer, "Fill", VUI.Rounded, Accent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
		Button[] buttons = new Button[4];
		TextMeshProUGUI[] labels = new TextMeshProUGUI[4];
		for (int i = 0; i < 4; i++)
		{
			int k = i;
			// 2 columns of 510 px (gap 20), 2 rows of 84 px (gap 16) under the timer.
			Vector2 pos = new Vector2((i % 2 == 0 ? -1f : 1f) * 265f, -214f - (i / 2) * 100f);
			buttons[i] = VUI.MakeButton(content, "", pos, new Vector2(510f, 84f), new Color(0.3f, 0.16f, 0.1f), () => chosen = k);
			RectTransform br = (RectTransform)buttons[i].transform;
			br.anchorMin = br.anchorMax = new Vector2(0.5f, 1f);
			br.anchoredPosition = pos;
			labels[i] = buttons[i].GetComponentInChildren<TextMeshProUGUI>();
			labels[i].richText = true;
			labels[i].font = VUI.TextFont != null ? VUI.TextFont : labels[i].font;
			labels[i].enableAutoSizing = true;
			labels[i].fontSizeMin = 18f;
			labels[i].fontSizeMax = 28f;
		}
		int right = 0;
		List<Question> picked = new List<Question>();
		while (picked.Count < 3)
		{
			Question q = pool[Random.Range(0, pool.Count)];
			if (!picked.Contains(q))
			{
				picked.Add(q);
			}
		}
		for (int n = 0; n < 3; n++)
		{
			Question q = picked[n];
			int[] order = Enumerable.Range(0, q.Answers.Length).OrderBy((int _) => Random.value).Take(4).ToArray();
			int correct = q.GetCorrectAnswers()[0];
			if (!order.Contains(correct))
			{
				order[0] = correct;
				order = order.OrderBy((int _) => Random.value).ToArray();
			}
			qText.text = q.Info;
			for (int i = 0; i < 4; i++)
			{
				bool used = i < order.Length;
				buttons[i].gameObject.SetActive(used);
				if (used)
				{
					labels[i].text = $"<color=#FFC24A>{i + 1}</color>   {q.Answers[order[i]].Info}";   // keys 1-4 work too
					buttons[i].interactable = true;
					buttons[i].GetComponent<Image>().color = new Color(0.3f, 0.16f, 0.1f);
				}
			}
			hint.text = $"Question {n + 1} of 3  -  {right} right so far";
			chosen = -1;
			float t = 0f;
			while (chosen < 0 && t < 8f)
			{
				t += Time.deltaTime;
				fill.rectTransform.anchorMax = new Vector2(1f - t / 8f, 1f);
				for (int k = 0; k < 4; k++)
				{
					if (!NetChat.Typing && (Input.GetKeyDown(KeyCode.Alpha1 + k) || Input.GetKeyDown(KeyCode.Keypad1 + k)) && k < order.Length)
					{
						chosen = k;
					}
				}
				if (AutoWin && t > 0.4f)
				{
					chosen = System.Array.IndexOf(order, correct);
				}
				yield return null;
			}
			bool ok = chosen >= 0 && order[chosen] == correct;
			if (ok)
			{
				right++;
			}
			for (int i = 0; i < order.Length; i++)
			{
				buttons[i].interactable = false;
				Image bg = buttons[i].GetComponent<Image>();
				if (order[i] == correct)
				{
					bg.color = new Color(0.25f, 0.65f, 0.3f);
				}
				else if (i == chosen)
				{
					bg.color = new Color(0.75f, 0.2f, 0.15f);
				}
			}
			Sound(ok ? "sq_good" : "sq_bad", 0.7f);
			hint.text = ok ? "Right!" : (chosen < 0 ? "Time is up!" : "Wrong!");
			yield return new WaitForSeconds(1.1f);
			if (right >= 2 || right + (2 - n) < 2)
			{
				break;
			}
		}
		Report(right >= 2);
	}

	protected override void GiveReward(Player p)
	{
		p.HealthBuff(1, "Lightning Quiz won!");
	}
}

// ------------------------------------------------------------------ small UI kit
public static class VUI
{
	private static Sprite rounded, frame, circle;

	private static TMP_FontAsset titleFont, textFont;

	private static bool fontsLoaded;

	public static Sprite Rounded => rounded != null ? rounded : (rounded = RoundedSprite(fill: true));

	public static Sprite Frame => frame != null ? frame : (frame = RoundedSprite(fill: false));

	public static Sprite Circle => circle != null ? circle : (circle = CircleSprite());

	public static TMP_FontAsset TitleFont
	{
		get
		{
			LoadFonts();
			return titleFont;
		}
	}

	public static TMP_FontAsset TextFont
	{
		get
		{
			LoadFonts();
			return textFont;
		}
	}

	private static void LoadFonts()
	{
		if (fontsLoaded)
		{
			return;
		}
		fontsLoaded = true;
		titleFont = Resources.Load<TMP_FontAsset>("fonts & materials/Bangers SDF");
		textFont = Resources.Load<TMP_FontAsset>("fonts & materials/Roboto-Bold SDF");
		FontAtlasFix.Fix();   // dynamic fonts loaded late need their atlas repaired
	}

	public static RectTransform Rect(RectTransform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size)
	{
		RectTransform r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
		r.SetParent(parent, false);
		r.anchorMin = r.anchorMax = anchor;
		r.pivot = new Vector2(0.5f, 0.5f);
		r.anchoredPosition = pos;
		r.sizeDelta = size;
		return r;
	}

	public static void Place(RectTransform r, Vector2 anchor, Vector2 pos, Vector2 size)
	{
		r.anchorMin = r.anchorMax = anchor;
		r.pivot = new Vector2(0.5f, anchor.y);
		r.anchoredPosition = pos;
		r.sizeDelta = size;
	}

	public static Image Img(RectTransform parent, string name, Sprite sprite, Color color, Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax)
	{
		Image i = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
		RectTransform r = i.rectTransform;
		r.SetParent(parent, false);
		r.anchorMin = aMin;
		r.anchorMax = aMax;
		r.offsetMin = offMin;
		r.offsetMax = offMax;
		i.sprite = sprite;
		i.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
		i.color = color;
		i.raycastTarget = name == "Dim" || name == "Back";
		return i;
	}

	public static TextMeshProUGUI Text(RectTransform parent, string name, string text, TMP_FontAsset font, float size, Color color, TextAlignmentOptions align)
	{
		TextMeshProUGUI t = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
		t.rectTransform.SetParent(parent, false);
		if (font != null)
		{
			try
			{
				t.font = font;
			}
			catch (System.Exception e)
			{
				Debug.LogWarning("VUI: font " + font.name + " unusable: " + e.Message);
			}
		}
		t.text = text;
		t.fontSize = size;
		t.color = color;
		t.alignment = align;
		t.enableWordWrapping = false;
		t.raycastTarget = false;
		return t;
	}

	public static Button MakeButton(RectTransform parent, string label, Vector2 pos, Vector2 size, Color color, UnityEngine.Events.UnityAction onClick)
	{
		RectTransform r = Rect(parent, "Button " + label, new Vector2(0.5f, 0.5f), pos, size);
		Image bg = r.gameObject.AddComponent<Image>();
		bg.sprite = Rounded;
		bg.type = Image.Type.Sliced;
		bg.color = color;
		Image fr = Img(r, "Frame", Frame, new Color(1f, 0.69f, 0.13f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
		fr.raycastTarget = false;
		Button b = r.gameObject.AddComponent<Button>();
		b.targetGraphic = bg;
		ColorBlock cb = b.colors;
		cb.highlightedColor = new Color(1.15f, 1.15f, 1.15f);
		cb.pressedColor = new Color(0.8f, 0.8f, 0.8f);
		cb.disabledColor = new Color(0.85f, 0.85f, 0.85f);
		b.colors = cb;
		b.onClick.AddListener(onClick);
		TextMeshProUGUI t = Text(r, "Label", label, TitleFont, 44f, Color.white, TextAlignmentOptions.Center);
		t.rectTransform.anchorMin = Vector2.zero;
		t.rectTransform.anchorMax = Vector2.one;
		t.rectTransform.offsetMin = new Vector2(16f, 4f);
		t.rectTransform.offsetMax = new Vector2(-16f, -4f);
		t.enableWordWrapping = true;
		return b;
	}

	public static Sprite Gradient(Color left, Color right)
	{
		const int w = 128;
		Texture2D tex = new Texture2D(w, 1, TextureFormat.RGBA32, false);
		tex.wrapMode = TextureWrapMode.Clamp;
		for (int x = 0; x < w; x++)
		{
			float k = x / (w - 1f);
			tex.SetPixel(x, 0, Color.Lerp(left, right, Mathf.Sin(k * Mathf.PI) * 0.6f + k * 0.4f));
		}
		tex.Apply();
		return Sprite.Create(tex, new Rect(0, 0, w, 1), new Vector2(0.5f, 0.5f), 100f);
	}

	public static float EaseOutBack(float t)
	{
		const float c1 = 1.70158f, c3 = c1 + 1f;
		return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
	}

	private static Sprite RoundedSprite(bool fill)
	{
		const int n = 64, radius = 22, border = 4;
		Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
		tex.wrapMode = TextureWrapMode.Clamp;
		Color[] px = new Color[n * n];
		for (int y = 0; y < n; y++)
		{
			for (int x = 0; x < n; x++)
			{
				float dx = Mathf.Max(radius - x - 0.5f, x + 0.5f - (n - radius), 0f);
				float dy = Mathf.Max(radius - y - 0.5f, y + 0.5f - (n - radius), 0f);
				float d = Mathf.Sqrt(dx * dx + dy * dy) - radius;
				float inside = Mathf.Clamp01(0.5f - d);
				float a = fill ? inside : inside * Mathf.Clamp01(d + border + 0.5f);
				px[y * n + x] = new Color(1f, 1f, 1f, a);
			}
		}
		tex.SetPixels(px);
		tex.Apply();
		return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(radius + 2, radius + 2, radius + 2, radius + 2));
	}

	private static Sprite CircleSprite()
	{
		const int n = 128;
		Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
		tex.wrapMode = TextureWrapMode.Clamp;
		Color[] px = new Color[n * n];
		float r = n * 0.5f - 1f;
		for (int y = 0; y < n; y++)
		{
			for (int x = 0; x < n; x++)
			{
				float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n * 0.5f, n * 0.5f)) - r;
				px[y * n + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - d));
			}
		}
		tex.SetPixels(px);
		tex.Apply();
		return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
	}
}
