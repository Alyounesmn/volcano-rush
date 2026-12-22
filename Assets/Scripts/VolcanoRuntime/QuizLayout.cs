using TMPro;
using UnityEngine;

// Volcano Rush v3 - responsive layout of the quiz screen.
//
// The quiz canvas scales with the screen HEIGHT (reference 1920 x 1080, match = height), so its width
// changes with the screen shape: 1920 units in 16:9, 1728 in 16:10, 1440 in 4:3, 1350 in 5:4.
// The original layout was made for 16:9 only:
//   * the question table was "canvas width - 800" wide: only 640 units in 4:3, so the 165-unit timer
//     covered a big part of the question;
//   * the QUIZ logo had a fixed place (450 units wide), out of the screen or over the table when narrow;
//   * the question text had a fixed size (50), so long questions overflowed into the answers;
//   * the score was placed from the left edge (x = 1633): out of the screen when the canvas is narrower.
//
// This component lays the screen out again for the current canvas size (and again when the window
// is resized). Priority to the question: the timer gets its own space, the logo and the Witch button
// shrink or move, and the texts shrink when they are long. In 16:9 the result is the original layout.
public class QuizLayout : MonoBehaviour
{
	public static bool Disabled;   // tests only (-nolayoutfix): measures the old layout

	private RectTransform canvasRect, table, questionArea, questionText, timer, logo, score, witch, answersHolder, answersContent;

	private TextMeshProUGUI questionTmp;

	private Vector2 lastSize;

	private bool found;

	private float logoTopOriginal = 543f;

	public static void Attach(GameObject quizRoot)
	{
		if (Disabled || quizRoot == null || quizRoot.GetComponent<QuizLayout>() != null)
		{
			return;
		}
		quizRoot.AddComponent<QuizLayout>();
	}

	private RectTransform Find(string name)
	{
		foreach (RectTransform rt in GetComponentsInChildren<RectTransform>(true))
		{
			if (rt.name == name)
			{
				return rt;
			}
		}
		return null;
	}

	private void Setup()
	{
		found = true;
		table = Find("QuizTableBG");
		questionArea = Find("QuestionContentArea");
		questionText = Find("Question_Info");
		timer = Find("Timer");
		logo = Find("quiz");
		score = Find("ScoreCounter");
		witch = Find("WitchButton");
		answersHolder = Find("AnswersHolder");
		answersContent = Find("A_ContentArea");
		if (table != null)
		{
			Canvas c = table.GetComponentInParent<Canvas>();
			canvasRect = c != null ? c.rootCanvas.transform as RectTransform : null;
		}
		if (questionText != null)
		{
			questionTmp = questionText.GetComponent<TextMeshProUGUI>();
			if (questionTmp != null)
			{
				// Long questions get smaller instead of overflowing into the answers.
				questionTmp.enableAutoSizing = true;
				questionTmp.fontSizeMax = Mathf.Max(questionTmp.fontSize, 50f);
				questionTmp.fontSizeMin = 24f;
				questionTmp.enableWordWrapping = true;
				questionTmp.overflowMode = TextOverflowModes.Overflow;
			}
		}
	}

	private void LateUpdate()
	{
		if (Disabled)
		{
			return;
		}
		if (!found)
		{
			Setup();
		}
		if (canvasRect == null || table == null)
		{
			return;
		}
		FitAnswers();
		Vector2 size = canvasRect.rect.size;
		if (size == lastSize || size.x < 10f)
		{
			return;
		}
		lastSize = size;
		Apply(size.x, size.y);
	}

	// Long answers shrink inside their box (they are created for every question).
	private void FitAnswers()
	{
		if (answersContent == null)
		{
			return;
		}
		Transform root = answersContent.parent != null ? answersContent.parent : answersContent;
		foreach (AnswerData a in root.GetComponentsInChildren<AnswerData>(false))
		{
			TextMeshProUGUI t = a.GetComponentInChildren<TextMeshProUGUI>();
			if (t != null && !t.enableAutoSizing)
			{
				t.fontSizeMax = t.fontSize;
				t.fontSizeMin = 20f;
				t.enableWordWrapping = true;
				t.enableAutoSizing = true;
			}
		}
	}

	private void Apply(float W, float H)
	{
		// 1. Question table: 1120 wide when there is room (16:9 and wider), never less than 600,
		//    and at least 220 units left on each side for the logo and the Witch button.
		float side = Mathf.Max(220f, (W - 1120f) * 0.5f);
		float tableWidth = Mathf.Clamp(W - 2f * side, 600f, 1120f);
		if (W - tableWidth < 40f)
		{
			tableWidth = W - 40f;
		}
		side = (W - tableWidth) * 0.5f;
		table.offsetMin = new Vector2((W - tableWidth) * 0.5f, table.offsetMin.y);
		table.offsetMax = new Vector2(-(W - tableWidth) * 0.5f, table.offsetMax.y);

		// 2. Timer: keeps its place on the corner of the question bubble, and the question text
		//    keeps away from it (right padding = the part of the timer over the bubble).
		float timerOver = 0f;
		if (timer != null && questionArea != null)
		{
			float timerSize = tableWidth < 800f ? 130f : 165f;
			timer.sizeDelta = new Vector2(timerSize, timerSize);
			timerOver = timerSize - timer.anchoredPosition.x;   // the timer sticks out by anchoredPosition.x
		}
		if (questionText != null)
		{
			questionText.offsetMin = new Vector2(30f, 10f);
			questionText.offsetMax = new Vector2(-(timerOver + 55f), -14f);   // +55: the bubble and its text are slightly tilted
		}

		// 3. QUIZ logo: top-left, as big as it fits (450 x 400 at most). Like the original design it may
		//    cover the frame of the table, but never the question bubble (which starts 100 units inside).
		if (logo != null)
		{
			float logoW = Mathf.Min(450f, side + 73f);
			if (logoW < 120f)
			{
				logo.gameObject.SetActive(value: false);   // no room at all: the logo is decoration
			}
			else
			{
				logo.gameObject.SetActive(value: true);
				float s = logoW / 450f;
				logo.sizeDelta = new Vector2(450f * s, 400f * s);
				logo.anchoredPosition = new Vector2(-W * 0.5f + 17f + 225f * s, logoTopOriginal - 200f * s);
			}
		}

		// 4. Witch button: centred in the free space left of the table, smaller if needed,
		//    or in the bottom-left corner when the space is too narrow.
		if (witch != null)
		{
			float bw = 170f;
			if (side >= 120f)
			{
				float s = Mathf.Min(1f, (side - 16f) / bw);
				witch.localScale = Vector3.one * s;
				witch.anchorMin = witch.anchorMax = new Vector2(0f, 0.5f);
				witch.pivot = new Vector2(0.5f, 0f);
				witch.anchoredPosition = new Vector2(side * 0.5f, 0f);
			}
			else
			{
				witch.localScale = Vector3.one * 0.7f;
				witch.anchorMin = witch.anchorMax = new Vector2(0f, 0f);
				witch.pivot = new Vector2(0f, 0f);
				witch.anchoredPosition = new Vector2(12f, 12f);
			}
		}

		// 5. Score: measured from the right edge (it was measured from the left edge, x = 1633),
		//    and smaller when the space right of the table is narrow, so it never covers the table.
		if (score != null)
		{
			score.anchorMin = score.anchorMax = new Vector2(1f, 1f);
			score.pivot = new Vector2(1f, 1f);
			score.anchoredPosition = new Vector2(13f, -219f);
			score.localScale = Vector3.one * Mathf.Clamp((side - 20f) / 300f, 0.5f, 1f);
		}
		Debug.Log($"QuizLayout: canvas {W:F0}x{H:F0} -> table {tableWidth:F0}, side {side:F0}, logo {(logo != null && logo.gameObject.activeSelf ? logo.sizeDelta.x.ToString("F0") : "hidden")}");
	}
}
