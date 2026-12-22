using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Volcano Rush v3 - notifications for powers, bonuses, traps and special events.
//
// A card slides in at the top of the screen: a coloured frame for the kind of effect,
// the portrait of the character concerned with an icon badge, a short title and one line
// that says what happens. Cards stack (3 at most, the next ones wait) and leave by themselves.
//
//   Buff   (green)   something good for a player
//   Debuff (red)     a trap or a penalty
//   Power  (violet)  a character ability
//   Event  (orange)  a special moment of the game
//
// The texts never give secret information (for example the Witch spell does not say which
// answer is wrong). Online, every computer shows the same cards; nothing is shown while a
// player catches up after a reconnection (the game is replayed at high speed).
public enum NotifyKind
{
	Buff,
	Debuff,
	Power,
	Event
}

public static class GameNotify
{
	public static int Shown { get; private set; }

	public static string Last { get; private set; } = "";

	public static void Show(NotifyKind kind, string title, string text, string portrait = null, string icon = null)
	{
		Last = $"{kind}: {title} - {text}";
		Debug.Log("Notify " + Last);
		if (NetGame.CatchingUp || EndCinematic.Running)
		{
			return;
		}
		Shown++;
		GameNotifyHost.Get().Enqueue(kind, title, text, portrait, icon);
	}

	// Portrait key of a player's character (Resources/notify/portrait_<key>).
	public static string PortraitOf(Player p)
	{
		if (p == null)
		{
			return null;
		}
		switch (p.abilityType)
		{
		case AbilityType.KNIGHT_ABILITY:
			return "knight";
		case AbilityType.WITCH_ABILITY:
			return "witch";
		case AbilityType.JESTER_ABILITY:
			return "jester";
		case AbilityType.WEREWOLF_ABILITY:
			return "werewolf";
		default:
			return null;
		}
	}

	public static Color ColorOf(NotifyKind kind)
	{
		switch (kind)
		{
		case NotifyKind.Buff:
			return new Color(0.36f, 0.88f, 0.42f);
		case NotifyKind.Debuff:
			return new Color(1f, 0.32f, 0.25f);
		case NotifyKind.Power:
			return new Color(0.74f, 0.5f, 1f);
		default:
			return new Color(1f, 0.6f, 0.15f);
		}
	}

	public static string TagOf(NotifyKind kind)
	{
		switch (kind)
		{
		case NotifyKind.Buff:
			return "BONUS";
		case NotifyKind.Debuff:
			return "TRAP";
		case NotifyKind.Power:
			return "POWER";
		default:
			return "EVENT";
		}
	}
}

public class GameNotifyHost : MonoBehaviour
{
	private class Card
	{
		public RectTransform rt;
		public CanvasGroup group;
		public Image frame;
		public float targetY;
		public bool leaving;
	}

	private static GameNotifyHost instance;

	private RectTransform stack;

	private readonly List<Card> cards = new List<Card>();

	private readonly Queue<System.Action> waiting = new Queue<System.Action>();

	private static Sprite panelSprite, frameSprite, circleSprite, ringSprite;

	private static TMP_FontAsset titleFont, textFont;

	private const int MaxVisible = 3;

	private const float CardW = 700f, CardH = 136f, Gap = 12f;

	public static GameNotifyHost Get()
	{
		if (instance == null)
		{
			GameObject go = new GameObject("GameNotify");
			instance = go.AddComponent<GameNotifyHost>();
			instance.Build();
		}
		return instance;
	}

	private void Build()
	{
		Canvas c = gameObject.AddComponent<Canvas>();
		c.renderMode = RenderMode.ScreenSpaceOverlay;
		c.sortingOrder = 29500;   // above the game UI, below the online HUD blocker
		CanvasScaler cs = gameObject.AddComponent<CanvasScaler>();
		cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		cs.referenceResolution = new Vector2(1920f, 1080f);
		cs.matchWidthOrHeight = 0.5f;
		GameObject s = new GameObject("Stack", typeof(RectTransform));
		stack = s.GetComponent<RectTransform>();
		stack.SetParent(transform, worldPositionStays: false);
		// Right side, below the "X's Turn" banner (top centre, down to about 270 px) and the settings
		// button (top right), above the dice wheel (bottom right): nothing of the game is hidden.
		stack.anchorMin = stack.anchorMax = new Vector2(1f, 1f);
		stack.pivot = new Vector2(1f, 1f);
		stack.anchoredPosition = new Vector2(-28f, -280f);
		stack.sizeDelta = new Vector2(CardW, 10f);
		if (panelSprite == null)
		{
			panelSprite = RoundedSprite(fill: true);
			frameSprite = RoundedSprite(fill: false);
			circleSprite = CircleSprite(ring: false);
			ringSprite = CircleSprite(ring: true);
		}
		if (titleFont == null)
		{
			titleFont = Resources.Load<TMP_FontAsset>("fonts & materials/Bangers SDF");
			textFont = Resources.Load<TMP_FontAsset>("fonts & materials/Roboto-Bold SDF");
			FontAtlasFix.Fix();   // these dynamic fonts need a readable Alpha8 atlas
		}
		SceneManager.activeSceneChanged += OnSceneChanged;
	}

	private void OnDestroy()
	{
		SceneManager.activeSceneChanged -= OnSceneChanged;
		if (instance == this)
		{
			instance = null;
		}
	}

	// The cards belong to the game: they disappear when the scene changes.
	private void OnSceneChanged(Scene a, Scene b)
	{
		Destroy(gameObject);
	}

	public void Enqueue(NotifyKind kind, string title, string text, string portrait, string icon)
	{
		void show() => StartCoroutine(Run(kind, title, text, portrait, icon));
		if (cards.Count >= MaxVisible)
		{
			waiting.Enqueue(show);
		}
		else
		{
			show();
		}
	}

	private void Update()
	{
		// Cards glide to their place in the stack.
		for (int i = 0; i < cards.Count; i++)
		{
			Card c = cards[i];
			if (c.leaving)
			{
				continue;
			}
			c.targetY = -i * (CardH + Gap);
			Vector2 p = c.rt.anchoredPosition;
			p.y = Mathf.Lerp(p.y, c.targetY, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));
			c.rt.anchoredPosition = p;
		}
		if (waiting.Count > 0 && cards.Count < MaxVisible)
		{
			waiting.Dequeue()();
		}
	}

	private IEnumerator Run(NotifyKind kind, string title, string text, string portrait, string icon)
	{
		Color col = GameNotify.ColorOf(kind);
		Card card = MakeCard(kind, col, title, text, portrait, icon);
		cards.Add(card);
		card.rt.anchoredPosition = new Vector2(0f, -(cards.Count - 1) * (CardH + Gap) + 70f);
		// In: fade + small overshoot.
		float t = 0f;
		while (t < 1f)
		{
			t += Time.unscaledDeltaTime / 0.35f;
			float e = EaseOutBack(Mathf.Clamp01(t));
			card.group.alpha = Mathf.Clamp01(t * 1.6f);
			card.rt.localScale = Vector3.one * Mathf.LerpUnclamped(0.85f, 1f, e);
			yield return null;
		}
		card.rt.localScale = Vector3.one;
		// Hold: the frame glows softly.
		float hold = 2.6f + Mathf.Clamp(text.Length / 40f, 0f, 1.6f);
		float h = 0f;
		while (h < hold)
		{
			h += Time.unscaledDeltaTime;
			Color fc = col;
			fc.a = 0.75f + 0.25f * Mathf.Sin(h * 5f);
			card.frame.color = fc;
			yield return null;
		}
		// Out: slide right and fade.
		card.leaving = true;
		float o = 0f;
		Vector2 start = card.rt.anchoredPosition;
		while (o < 1f)
		{
			o += Time.unscaledDeltaTime / 0.3f;
			card.group.alpha = 1f - o;
			card.rt.anchoredPosition = start + new Vector2(90f * o * o, 0f);
			yield return null;
		}
		cards.Remove(card);
		Destroy(card.rt.gameObject);
	}

	private static float EaseOutBack(float x)
	{
		const float c1 = 1.70158f, c3 = c1 + 1f;
		return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
	}

	private Card MakeCard(NotifyKind kind, Color col, string title, string text, string portrait, string icon)
	{
		GameObject root = new GameObject("Card " + title, typeof(RectTransform), typeof(CanvasGroup));
		RectTransform rt = root.GetComponent<RectTransform>();
		rt.SetParent(stack, worldPositionStays: false);
		rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
		rt.pivot = new Vector2(0.5f, 1f);
		rt.sizeDelta = new Vector2(CardW, CardH);
		CanvasGroup g = root.GetComponent<CanvasGroup>();
		g.alpha = 0f;
		g.blocksRaycasts = false;
		g.interactable = false;

		Image bg = AddImage(rt, "Panel", panelSprite, new Color(0.13f, 0.06f, 0.04f, 0.94f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
		bg.type = Image.Type.Sliced;
		// Colour wash on the left side.
		Image wash = AddImage(rt, "Wash", panelSprite, new Color(col.r, col.g, col.b, 0.22f), Vector2.zero, new Vector2(0.38f, 1f), Vector2.zero, Vector2.zero);
		wash.type = Image.Type.Sliced;
		Image frame = AddImage(rt, "Frame", frameSprite, col, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
		frame.type = Image.Type.Sliced;

		// Portrait (or the icon alone) in a ring of the kind colour.
		float ps = CardH - 26f;
		Texture2D portraitTex = portrait != null ? Resources.Load<Texture2D>("notify/portrait_" + portrait) : null;
		Texture2D iconTex = icon != null ? Resources.Load<Texture2D>("notify/" + icon) : null;
		RectTransform holder = NewRect(rt, "PortraitHolder", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(22f + ps * 0.5f, 0f), new Vector2(ps, ps));
		AddImage(holder, "Back", circleSprite, new Color(0.05f, 0.02f, 0.02f, 1f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
		if (portraitTex != null)
		{
			RawImage face = new GameObject("Face", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
			RectTransform frt = face.rectTransform;
			frt.SetParent(holder, worldPositionStays: false);
			frt.anchorMin = Vector2.zero;
			frt.anchorMax = Vector2.one;
			frt.offsetMin = new Vector2(5f, 5f);
			frt.offsetMax = new Vector2(-5f, -5f);
			face.texture = portraitTex;
			face.raycastTarget = false;
		}
		else if (iconTex != null)
		{
			AddRaw(holder, "BigIcon", iconTex, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(ps * 0.78f, ps * 0.78f));
		}
		AddImage(holder, "Ring", ringSprite, col, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
		if (portraitTex != null && iconTex != null)
		{
			RectTransform badge = NewRect(holder, "Badge", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-2f, 12f), new Vector2(56f, 56f));
			AddImage(badge, "BadgeBack", circleSprite, new Color(0.13f, 0.06f, 0.04f, 1f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
			AddImage(badge, "BadgeRing", ringSprite, col, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
			AddRaw(badge, "Icon", iconTex, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(42f, 42f));
		}

		float left = 22f + ps + 22f;
		TextMeshProUGUI tag = AddText(rt, "Tag", GameNotify.TagOf(kind), textFont, 17f, col, new Vector2(left, -14f), new Vector2(-24f, 24f));
		tag.characterSpacing = 8f;
		TextMeshProUGUI t1 = AddText(rt, "Title", title, titleFont, 40f, Color.Lerp(col, Color.white, 0.25f), new Vector2(left, -34f), new Vector2(-24f, 46f));
		t1.enableAutoSizing = true;
		t1.fontSizeMin = 26f;
		t1.fontSizeMax = 40f;
		TextMeshProUGUI t2 = AddText(rt, "Text", text, textFont, 24f, new Color(1f, 0.93f, 0.82f), new Vector2(left, -80f), new Vector2(-24f, 52f));
		t2.enableAutoSizing = true;
		t2.fontSizeMin = 16f;
		t2.fontSizeMax = 24f;
		t2.enableWordWrapping = true;
		return new Card { rt = rt, group = g, frame = frame };
	}

	private static RectTransform NewRect(RectTransform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size)
	{
		RectTransform r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
		r.SetParent(parent, worldPositionStays: false);
		r.anchorMin = anchorMin;
		r.anchorMax = anchorMax;
		r.anchoredPosition = pos;
		r.sizeDelta = size;
		return r;
	}

	private static Image AddImage(RectTransform parent, string name, Sprite sprite, Color color, Vector2 anchorMin, Vector2 anchorMax, Vector2 offMin, Vector2 offMax)
	{
		Image img = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
		RectTransform r = img.rectTransform;
		r.SetParent(parent, worldPositionStays: false);
		r.anchorMin = anchorMin;
		r.anchorMax = anchorMax;
		r.offsetMin = offMin;
		r.offsetMax = offMax;
		img.sprite = sprite;
		img.color = color;
		img.raycastTarget = false;
		return img;
	}

	private static RawImage AddRaw(RectTransform parent, string name, Texture tex, Vector2 anchor, Vector2 pos, Vector2 size)
	{
		RawImage img = new GameObject(name, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
		RectTransform r = img.rectTransform;
		r.SetParent(parent, worldPositionStays: false);
		r.anchorMin = r.anchorMax = anchor;
		r.anchoredPosition = pos;
		r.sizeDelta = size;
		img.texture = tex;
		img.raycastTarget = false;
		return img;
	}

	private static TextMeshProUGUI AddText(RectTransform parent, string name, string text, TMP_FontAsset font, float size, Color color, Vector2 topLeft, Vector2 rightAndHeight)
	{
		TextMeshProUGUI t = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
		RectTransform r = t.rectTransform;
		r.SetParent(parent, worldPositionStays: false);
		r.anchorMin = new Vector2(0f, 1f);
		r.anchorMax = new Vector2(1f, 1f);
		r.pivot = new Vector2(0f, 1f);
		r.offsetMin = new Vector2(topLeft.x, topLeft.y - rightAndHeight.y);
		r.offsetMax = new Vector2(rightAndHeight.x, topLeft.y);
		if (font != null)
		{
			try
			{
				t.font = font;
			}
			catch (System.Exception e)
			{
				// Keep the default TMP font rather than losing the whole card.
				Debug.LogWarning("GameNotify: font " + font.name + " unusable: " + e.Message);
			}
		}
		t.text = text;
		t.fontSize = size;
		t.color = color;
		t.alignment = TextAlignmentOptions.TopLeft;
		t.enableWordWrapping = false;
		t.raycastTarget = false;
		return t;
	}

	// ---------- procedural sprites (no extra image files needed) ----------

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
				float d = Mathf.Sqrt(dx * dx + dy * dy) - radius;   // < 0 inside
				float inside = Mathf.Clamp01(0.5f - d);
				float a = fill ? inside : inside * Mathf.Clamp01(d + border + 0.5f);
				px[y * n + x] = new Color(1f, 1f, 1f, a);
			}
		}
		tex.SetPixels(px);
		tex.Apply();
		return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(radius + 2, radius + 2, radius + 2, radius + 2));
	}

	private static Sprite CircleSprite(bool ring)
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
				float inside = Mathf.Clamp01(0.5f - d);
				float a = ring ? inside * Mathf.Clamp01(d + 6.5f) : inside;
				px[y * n + x] = new Color(1f, 1f, 1f, a);
			}
		}
		tex.SetPixels(px);
		tex.Apply();
		return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
	}
}
