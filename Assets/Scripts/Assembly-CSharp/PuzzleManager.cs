using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Sliding puzzle "Sort the image" (3 x 3).
//
// v3 (fix of the empty puzzle): the pieces used to be 3D quads placed with
//   gameTransform.localPosition = MoveTowards(gameTransform.position, camera.position, ...)
// i.e. a WORLD position used as a LOCAL canvas position. The board therefore moved with the
// camera: depending on where the player stood on the map, the pieces ended up behind the panel
// background or out of the screen, and the puzzle looked empty (3 spots out of 8 in the test).
// Now the pieces are UI images (RawImage + uvRect) inside the puzzle canvas: their place does not
// depend on the camera, and they are always drawn on top of the panel.
//
// Three versions (v3), chosen at random, easier ones more often for players with a low Elo:
//   Slide       the original sliding puzzle, well mixed (40 moves), 150 s
//   EasySlide   same rules, only a few moves to undo (8 to 12), 120 s
//   Swap        no empty space: click two pieces to swap them, 100 s
//
// The picture comes from a pool (Resources/puzzles + the original train picture). Each candidate is
// checked before use (exists, big enough, not blank). An invalid picture is skipped with a log line,
// and if no picture is valid the puzzle uses numbered tiles, so it is never empty.
public class PuzzleManager : MonoBehaviour
{
	[SerializeField]
	private Transform gameTransform;

	[SerializeField]
	private Transform piecePrefab;

	[SerializeField]
	private GameObject winTextObject;

	[SerializeField]
	private PuzzleMiniGame miniGame;

	[SerializeField]
	private Camera mainCamera;

	[SerializeField]
	private Canvas canva;

	[SerializeField]
	private TextMeshProUGUI timerText;

	private const int Size = 3;

	public enum PuzzleMode
	{
		Slide,
		EasySlide,
		Swap
	}

	public PuzzleMode Mode { get; private set; }

	private RectTransform selected;   // Swap mode: first piece clicked

	private readonly List<RectTransform> pieces = new List<RectTransform>();   // pieces[slot] = piece in that slot

	private int emptyLocation;

	private bool shuffling;

	private float gameTime = 150f;

	private bool gameActive = true;

	private float cell;

	private static readonly List<string> recentImages = new List<string>();   // the last pictures shown (not repeated soon)

	public string ImageName { get; private set; } = "";

	public bool UsesNumbers { get; private set; }

	private void Start()
	{
		mainCamera = Camera.main;
		if (canva != null && mainCamera != null)
		{
			canva.worldCamera = mainCamera;
			canva.planeDistance = Mathf.Max(0.15f, mainCamera.nearClipPlane + 0.05f);
		}
		Mode = PickMode();
		gameTime = Mode == PuzzleMode.Slide ? 150f : (Mode == PuzzleMode.EasySlide ? 120f : 100f);
		Texture2D image = PickImage();
		BuildBoard(image);
		AddInstructions();
		Debug.Log($"Puzzle: mode {Mode}, picture '{ImageName}', {gameTime:F0} s");
		winTextObject.SetActive(value: false);
		shuffling = true;
		StartCoroutine(WaitShuffle(0.5f));
	}

	// Lower Elo -> easier versions more often. Uses the local random generator: online only the
	// player whose turn it is sees the puzzle, the other computers only get the result.
	private PuzzleMode PickMode()
	{
		long elo = (miniGame != null && miniGame.player != null) ? miniGame.player.Elo : 1000;
		int[] weights = elo < 1050 ? new[] { 25, 40, 35 } : (elo < 1250 ? new[] { 40, 35, 25 } : new[] { 55, 30, 15 });
		int roll = Random.Range(0, 100);
		if (roll < weights[0])
		{
			return PuzzleMode.Slide;
		}
		return roll < weights[0] + weights[1] ? PuzzleMode.EasySlide : PuzzleMode.Swap;
	}

	private void AddInstructions()
	{
		GameObject go = new GameObject("Instructions", typeof(RectTransform), typeof(TextMeshProUGUI));
		RectTransform board = gameTransform as RectTransform;
		RectTransform rt = go.GetComponent<RectTransform>();
		rt.SetParent(board, worldPositionStays: false);
		rt.anchorMin = new Vector2(0f, 0f);
		rt.anchorMax = new Vector2(1f, 0f);
		rt.pivot = new Vector2(0.5f, 1f);
		rt.sizeDelta = new Vector2(cell * 1.5f, cell * 0.3f);
		rt.anchoredPosition = new Vector2(0f, -cell * 0.06f);
		TextMeshProUGUI t = go.GetComponent<TextMeshProUGUI>();
		t.text = Mode == PuzzleMode.Swap ? "Click two pieces to swap them" : (Mode == PuzzleMode.EasySlide ? "Easy puzzle: slide the pieces into the empty space" : "Slide the pieces into the empty space");
		t.fontSize = cell * 0.13f;
		t.enableWordWrapping = true;
		t.alignment = TextAlignmentOptions.Top;
		t.color = new Color(1f, 0.85f, 0.6f);
		t.raycastTarget = false;
	}

	// ---------- picture pool ----------

	private Texture2D PickImage()
	{
		List<Texture2D> pool = new List<Texture2D>(Resources.LoadAll<Texture2D>("puzzles"));
		Texture original = null;
		if (piecePrefab != null)
		{
			MeshRenderer r = piecePrefab.GetComponent<MeshRenderer>();
			if (r != null && r.sharedMaterial != null)
			{
				original = r.sharedMaterial.mainTexture;
			}
		}
		if (original is Texture2D t2 && !pool.Exists(p => p.name == t2.name))
		{
			pool.Add(t2);
		}
		// Random order; the pictures shown recently go to the end (oldest first).
		for (int i = 0; i < pool.Count; i++)
		{
			int j = Random.Range(i, pool.Count);
			(pool[i], pool[j]) = (pool[j], pool[i]);
		}
		foreach (string name in recentImages)
		{
			int k = pool.FindIndex(p => p != null && p.name == name);
			if (k >= 0)
			{
				Texture2D recent = pool[k];
				pool.RemoveAt(k);
				pool.Add(recent);
			}
		}
		int rejected = 0;
		foreach (Texture2D candidate in pool)
		{
			string why = Validate(candidate);
			if (why == null)
			{
				recentImages.Remove(candidate.name);
				recentImages.Add(candidate.name);
				if (recentImages.Count > Mathf.Max(1, Mathf.Min(6, pool.Count - 1)))
				{
					recentImages.RemoveAt(0);
				}
				Debug.Log($"Puzzle: picture '{candidate.name}' ({candidate.width}x{candidate.height}), {pool.Count - rejected} valid of {pool.Count}");
				return candidate;
			}
			rejected++;
			Debug.LogWarning($"Puzzle: picture '{(candidate != null ? candidate.name : "null")}' skipped: {why}");
		}
		Debug.LogError($"Puzzle: no valid picture ({pool.Count} candidates): numbered tiles used");
		return null;
	}

	// Returns null when the picture can be used, otherwise the reason.
	public static string Validate(Texture2D tex)
	{
		if (tex == null)
		{
			return "missing (null reference)";
		}
		if (tex.width < 64 || tex.height < 64)
		{
			return $"too small ({tex.width}x{tex.height})";
		}
		float ratio = (float)tex.width / tex.height;
		if (ratio < 0.5f || ratio > 2f)
		{
			return $"bad shape ({tex.width}x{tex.height})";
		}
		// Look at the real pixels on the GPU (works even if the texture is not readable):
		// a fully transparent or single-colour picture would look like an empty puzzle.
		RenderTexture rt = RenderTexture.GetTemporary(16, 16, 0, RenderTextureFormat.ARGB32);
		RenderTexture previous = RenderTexture.active;
		try
		{
			Graphics.Blit(tex, rt);
			RenderTexture.active = rt;
			Texture2D probe = new Texture2D(16, 16, TextureFormat.RGBA32, false);
			probe.ReadPixels(new Rect(0, 0, 16, 16), 0, 0);
			probe.Apply();
			Color[] px = probe.GetPixels();
			Object.Destroy(probe);
			float alpha = 0f, mean = 0f;
			foreach (Color c in px)
			{
				alpha += c.a;
				mean += c.grayscale;
			}
			alpha /= px.Length;
			mean /= px.Length;
			float variance = 0f;
			foreach (Color c in px)
			{
				variance += (c.grayscale - mean) * (c.grayscale - mean);
			}
			variance /= px.Length;
			if (alpha < 0.5f)
			{
				return $"mostly transparent (alpha {alpha:F2})";
			}
			if (variance < 0.001f)
			{
				return $"blank or single colour (variance {variance:F4})";
			}
		}
		catch (System.Exception e)
		{
			Debug.LogWarning("Puzzle: pixel check failed for " + tex.name + ": " + e.Message);   // keep the picture
		}
		finally
		{
			RenderTexture.active = previous;
			RenderTexture.ReleaseTemporary(rt);
		}
		return null;
	}

	// ---------- board ----------

	private void BuildBoard(Texture2D image)
	{
		UsesNumbers = image == null;
		ImageName = image != null ? image.name : "numbers";
		foreach (Transform child in gameTransform)
		{
			Object.Destroy(child.gameObject);
		}
		RectTransform board = gameTransform as RectTransform;
		RectTransform canvasRect = canva != null ? canva.transform as RectTransform : board.parent as RectTransform;
		Vector2 area = canvasRect.rect.size;
		float side = Mathf.Min(area.x * 0.48f, area.y * 0.62f);
		cell = side / Size;
		board.localScale = Vector3.one;
		board.localRotation = Quaternion.identity;
		board.anchorMin = board.anchorMax = new Vector2(0.5f, 0.5f);
		board.pivot = new Vector2(0.5f, 0.5f);
		board.sizeDelta = new Vector2(side, side);
		board.anchoredPosition3D = new Vector3(area.x * 0.01f, -area.y * 0.05f, 0f);
		float gap = cell * 0.02f;
		for (int i = 0; i < Size; i++)
		{
			for (int j = 0; j < Size; j++)
			{
				int index = i * Size + j;
				GameObject go = new GameObject($"Piece {index}", typeof(RectTransform), typeof(RawImage), typeof(Button));
				RectTransform rt = go.GetComponent<RectTransform>();
				rt.SetParent(board, worldPositionStays: false);
				rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
				rt.sizeDelta = new Vector2(cell - gap, cell - gap);
				rt.anchoredPosition = SlotPosition(index);
				rt.localScale = Vector3.one;
				RawImage img = go.GetComponent<RawImage>();
				if (image != null)
				{
					img.texture = image;
					img.uvRect = new Rect((float)j / Size, 1f - (float)(i + 1) / Size, 1f / Size, 1f / Size);
				}
				else
				{
					img.color = new Color(0.55f + 0.05f * j, 0.25f + 0.05f * i, 0.12f);
					AddNumber(rt, index + 1);
				}
				Button b = go.GetComponent<Button>();
				b.transition = Selectable.Transition.None;
				b.onClick.AddListener(() => OnPieceClicked(rt));
				pieces.Add(rt);
				emptyLocation = -1;
				if (index == Size * Size - 1 && Mode != PuzzleMode.Swap)
				{
					emptyLocation = index;
					go.SetActive(value: false);
				}
			}
		}
		if (image != null)
		{
			AddPreview(board, image, side);
		}
	}

	// Small "model" picture next to the board, so players know what to rebuild.
	private void AddPreview(RectTransform board, Texture2D image, float side)
	{
		GameObject go = new GameObject("Preview", typeof(RectTransform), typeof(RawImage));
		RectTransform rt = go.GetComponent<RectTransform>();
		rt.SetParent(board.parent, worldPositionStays: false);
		rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
		float s = side * 0.42f;
		rt.sizeDelta = new Vector2(s, s);
		rt.anchoredPosition = board.anchoredPosition + new Vector2(side * 0.5f + s * 0.5f + side * 0.12f, -side * 0.5f + s * 0.5f);
		rt.localScale = Vector3.one;
		RawImage img = go.GetComponent<RawImage>();
		img.texture = image;
		img.raycastTarget = false;
		img.color = new Color(1f, 1f, 1f, 0.9f);
		GameObject label = new GameObject("PreviewLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
		RectTransform lrt = label.GetComponent<RectTransform>();
		lrt.SetParent(rt, worldPositionStays: false);
		lrt.anchorMin = new Vector2(0f, 1f);
		lrt.anchorMax = new Vector2(1f, 1f);
		lrt.pivot = new Vector2(0.5f, 0f);
		lrt.sizeDelta = new Vector2(0f, s * 0.25f);
		lrt.anchoredPosition = new Vector2(0f, 4f);
		TextMeshProUGUI t = label.GetComponent<TextMeshProUGUI>();
		t.text = "Model";
		t.fontSize = s * 0.14f;
		t.alignment = TextAlignmentOptions.Bottom;
		t.color = new Color(1f, 0.85f, 0.6f);
		t.raycastTarget = false;
		previewObject = go;   // hidden with the board when the game ends
	}

	private GameObject previewObject;

	private void AddNumber(RectTransform piece, int n)
	{
		GameObject go = new GameObject("Number", typeof(RectTransform), typeof(TextMeshProUGUI));
		RectTransform rt = go.GetComponent<RectTransform>();
		rt.SetParent(piece, worldPositionStays: false);
		rt.anchorMin = Vector2.zero;
		rt.anchorMax = Vector2.one;
		rt.sizeDelta = Vector2.zero;
		TextMeshProUGUI t = go.GetComponent<TextMeshProUGUI>();
		t.text = n.ToString();
		t.fontSize = cell * 0.45f;
		t.alignment = TextAlignmentOptions.Center;
		t.color = Color.white;
		t.raycastTarget = false;
	}

	private Vector2 SlotPosition(int slot)
	{
		int i = slot / Size;
		int j = slot % Size;
		return new Vector2((j - (Size - 1) * 0.5f) * cell, ((Size - 1) * 0.5f - i) * cell);
	}

	// ---------- game ----------

	private void Update()
	{
		if (!gameActive)
		{
			return;
		}
		gameTime -= Time.deltaTime;
		timerText.text = $"{Mathf.CeilToInt(gameTime)}";
		if (gameTime <= 0f)
		{
			Finish(won: false);
		}
		else if (!shuffling && CheckCompletion())
		{
			Finish(won: true);
		}
	}

	private void Finish(bool won)
	{
		gameActive = false;
		gameTransform.gameObject.SetActive(value: false);
		if (previewObject != null)
		{
			previewObject.SetActive(value: false);
		}
		winTextObject.SetActive(value: true);
		if (!won)
		{
			TextMeshProUGUI component = winTextObject.GetComponent<TextMeshProUGUI>();
			if (component != null)
			{
				component.text = "TIME'S UP!";
				component.fontSize = 36f;
				component.alignment = TextAlignmentOptions.Center;
			}
			miniGame.Lose();
		}
		else
		{
			miniGame.Win();
		}
	}

	private void OnPieceClicked(RectTransform piece)
	{
		if (!gameActive || shuffling)
		{
			return;
		}
		int i = pieces.IndexOf(piece);
		if (i < 0)
		{
			return;
		}
		if (Mode != PuzzleMode.Swap)
		{
			TryMove(i);
			return;
		}
		if (selected == null)
		{
			selected = piece;
			Highlight(piece, on: true);
			return;
		}
		int a = pieces.IndexOf(selected);
		Highlight(selected, on: false);
		selected = null;
		if (a != i)
		{
			SwapSlots(a, i);
		}
	}

	private void Highlight(RectTransform piece, bool on)
	{
		piece.localScale = on ? Vector3.one * 0.9f : Vector3.one;
		RawImage img = piece.GetComponent<RawImage>();
		if (img != null && img.texture != null)
		{
			img.color = on ? new Color(1f, 0.9f, 0.5f) : Color.white;
		}
	}

	private void SwapSlots(int a, int b)
	{
		(pieces[a], pieces[b]) = (pieces[b], pieces[a]);
		pieces[a].anchoredPosition = SlotPosition(a);
		pieces[b].anchoredPosition = SlotPosition(b);
	}

	// ---------- test helpers (TestBoot) ----------

	// Number of the piece in each slot (0..8, the empty piece is 8 in the slide versions).
	public int[] CurrentOrder()
	{
		int[] order = new int[pieces.Count];
		for (int i = 0; i < pieces.Count; i++)
		{
			order[i] = int.Parse(pieces[i].name.Substring(6));
		}
		return order;
	}

	public bool Ready => gameActive && !shuffling;

	// Clicks the piece in a slot, like a player would.
	public void ClickSlot(int slot)
	{
		Button b = pieces[slot].GetComponent<Button>();
		if (b != null)
		{
			b.onClick.Invoke();
		}
	}

	// Moves the piece in slot i into the empty slot if they are side by side.
	private bool TryMove(int i)
	{
		int er = emptyLocation / Size, ec = emptyLocation % Size;
		int r = i / Size, c = i % Size;
		if (Mathf.Abs(er - r) + Mathf.Abs(ec - c) != 1)
		{
			return false;
		}
		(pieces[i], pieces[emptyLocation]) = (pieces[emptyLocation], pieces[i]);
		pieces[i].anchoredPosition = SlotPosition(i);
		pieces[emptyLocation].anchoredPosition = SlotPosition(emptyLocation);
		emptyLocation = i;
		return true;
	}

	private bool CheckCompletion()
	{
		for (int i = 0; i < pieces.Count; i++)
		{
			if (pieces[i].name != $"Piece {i}")
			{
				return false;
			}
		}
		return true;
	}

	private int Misplaced()
	{
		int n = 0;
		for (int i = 0; i < pieces.Count; i++)
		{
			if (pieces[i].name != $"Piece {i}")
			{
				n++;
			}
		}
		return n;
	}

	private IEnumerator WaitShuffle(float duration)
	{
		yield return new WaitForSeconds(duration);
		Shuffle();
		shuffling = false;
	}

	// Random legal moves from the solved picture, so the puzzle can always be solved.
	private void Shuffle()
	{
		if (Mode == PuzzleMode.Swap)
		{
			// Random order with at least 5 pieces out of place.
			int guard2 = 0;
			do
			{
				for (int i = 0; i < pieces.Count; i++)
				{
					SwapSlots(i, Random.Range(i, pieces.Count));
				}
			}
			while (Misplaced() < 5 && guard2++ < 100);
			return;
		}
		int target = Mode == PuzzleMode.Slide ? 40 : Random.Range(8, 13);
		int previous = -1;
		int moves = 0;
		int guard = 0;
		while ((moves < target || CheckCompletion()) && guard++ < 5000)
		{
			int er = emptyLocation / Size, ec = emptyLocation % Size;
			List<int> options = new List<int>();
			if (er > 0) options.Add(emptyLocation - Size);
			if (er < Size - 1) options.Add(emptyLocation + Size);
			if (ec > 0) options.Add(emptyLocation - 1);
			if (ec < Size - 1) options.Add(emptyLocation + 1);
			options.Remove(previous);   // do not undo the last move
			int pick = options[Random.Range(0, options.Count)];
			previous = emptyLocation;
			TryMove(pick);
			moves++;
		}
	}
}
