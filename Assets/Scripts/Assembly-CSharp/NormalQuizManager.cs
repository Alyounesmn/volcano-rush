using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

// Quiz rules (Volcano Rush v2) - simple to understand, fair, a bit of pressure:
//  * A quiz tile asks 3 questions of its domain (tile colour: general, math, science, sports).
//  * Level ladder: the 1st question depends on the player's Elo
//    (Elo < 1050 -> easy, < 1250 -> medium, else hard). A right answer moves one level up,
//    a wrong one moves one level down.
//  * Points: easy 10, medium 20, hard 30, plus a speed bonus (up to +50 % if answered at once).
//    Wrong answer or time out: 0 points (no negative points).
//  * Hearts: fewer than 2 right answers out of 3 -> the player loses 1 heart (NormalQuiz).
//  * Elo: real Elo formula. Each question has a rating 700 + 100 x difficulty, so a hard
//    question gives more Elo when right and costs less when wrong.
//  * Questions are not repeated during a game; math questions are generated (never repeat).
public class NormalQuizManager : MonoBehaviour
{
	[SerializeField]
	private Quiz quiz;

	public long FinalScore;

	private Question[] _questions = new Question[0];

	[SerializeField]
	private GameEvents events;

	[SerializeField]
	private GameObject Content;

	private int questionsAnswered;

	[SerializeField]
	private Animator timerAnimtor;

	[SerializeField]
	private TextMeshProUGUI timerText;

	[SerializeField]
	private Color timerHalfWayOutColor = Color.yellow;

	[SerializeField]
	private Color timerAlmostOutColor = Color.red;

	private Color timerDefaultColor = Color.white;

	private List<AnswerData> PickedAnswers = new List<AnswerData>();

	private int timerStateParaHash;

	private IEnumerator IE_StartTimer;

	public int totalQuestions = 3;

	public float playerELO = 1000f;

	[SerializeField]
	private string selectedCategory;

	[HideInInspector]
	public UnityEvent Ability;

	private const int QuestionsPerQuiz = 3;

	private const float K = 24f;

	private static readonly int[] LevelPoints = { 10, 20, 30 };

	// Questions already asked in this game, per category (reset when all were used).
	// Names of the questions already asked, per category. Saved in PlayerPrefs, so a question
	// does not come back in the next games until all the questions of its level have been asked.
	private static readonly Dictionary<string, HashSet<string>> usedQuestions = new Dictionary<string, HashSet<string>>();

	private static HashSet<string> SeenSet(string category)
	{
		if (!usedQuestions.TryGetValue(category, out var set))
		{
			string saved = PlayerPrefs.GetString("VolcanoRush.Seen." + category, "");
			set = new HashSet<string>(saved.Split(new[] { ';' }, System.StringSplitOptions.RemoveEmptyEntries));
			usedQuestions[category] = set;
		}
		return set;
	}

	private static void SaveSeen(string category)
	{
		PlayerPrefs.SetString("VolcanoRush.Seen." + category, string.Join(";", usedQuestions[category]));
		PlayerPrefs.Save();
	}

	private Question current;

	private int level;

	private float timeLeft;

	private int totalTime;

	private bool accepting;

	private float eloAtStart;

	public int CorrectCount { get; private set; }

	public int EloDelta => Mathf.RoundToInt(playerELO) - Mathf.RoundToInt(eloAtStart);

	public Question[] Questions => _questions;

	private bool IsMath => selectedCategory == "math";

	public static int TimerForLevel(int level)
	{
		return level switch
		{
			0 => 20,
			1 => 25,
			_ => 30,
		};
	}

	private void OnEnable()
	{
		GameEvents gameEvents = events;
		gameEvents.UpdateQuestionAnswer = (GameEvents.UpdateQuestionAnswerCallback)Delegate.Combine(gameEvents.UpdateQuestionAnswer, new GameEvents.UpdateQuestionAnswerCallback(UpdateAnswers));
	}

	private void OnDisable()
	{
		GameEvents gameEvents = events;
		gameEvents.UpdateQuestionAnswer = (GameEvents.UpdateQuestionAnswerCallback)Delegate.Remove(gameEvents.UpdateQuestionAnswer, new GameEvents.UpdateQuestionAnswerCallback(UpdateAnswers));
	}

	private void Awake()
	{
		events.CurrentFinalScore = 0;
		events.FinishTitle = null;
		timerDefaultColor = timerText.color;
	}

	private void Start()
	{
		questionsAnswered = 0;
		CorrectCount = 0;
		eloAtStart = playerELO;
		level = playerELO < 1050f ? 0 : (playerELO < 1250f ? 1 : 2);
		Content.SetActive(value: true);
		QuizLayout.Attach(quiz != null ? quiz.gameObject : transform.root.gameObject);   // v3: responsive screen
		LoadQuestions(selectedCategory);
		timerStateParaHash = Animator.StringToHash("TimerState");
		Display();
	}

	private void Display()
	{
		EraseAnswers();
		accepting = false;
		if (NetGame.Online)
		{
			NetDisplay();
			return;
		}
		current = PickQuestion(level);
		if (current == null)
		{
			Debug.LogError("Quiz: no question for category " + selectedCategory);
			return;
		}
		events.UpdateQuestionUI?.Invoke(current);
		UpdateTimer(state: true);
	}

	// ---- Online games ---------------------------------------------------------------------
	// The player whose turn it is picks the question (his own "already seen" list) and sends it whole;
	// his answer clicks ("pk"), the Witch ability ("wt") and "Accept" ("ac", with the picked answers
	// and the time left) are applied on every computer in the same order.
	private void NetDisplay()
	{
		current = null;
		NetGame.Open("quiz-question", new[] { "qq" }, new[] { "qq" }, a =>
		{
			current = NetGame.QuestionFromAct(a);
			events.UpdateQuestionUI?.Invoke(current);
			UpdateTimer(state: true);
			NetGame.Open("quiz-answer", new[] { "pk", "wt", "ac" }, new[] { "ac" }, NetAnswer, bot: BotAnswer, botDelay: 3f);
		}, auto: () =>
		{
			Question q = PickQuestion(level);
			if (q != null)
			{
				NetGame.Offer("qq", NetGame.QuestionToJson(q));
			}
		});
	}

	private void NetAnswer(NetAct a)
	{
		switch (a.K)
		{
		case "pk":
			FindAnswer(a.I("i"))?.SwitchStateNow();
			break;
		case "wt":
			Ability?.Invoke();
			AudioScript.instance.PlaySFX("Witch");
			NotifyWitchSpell();
			FindAnswer(a.I("i"))?.SetButtonColor(Color.red);
			break;
		case "ac":
			{
				int[] picks = a.Arr("p");
				PickedAnswers = UnityEngine.Object.FindObjectsByType<AnswerData>(FindObjectsSortMode.None)
					.Where((AnswerData x) => picks.Contains(x.AnswerIndex)).ToList();
				timeLeft = a.F("tl");
				AcceptNow();
				break;
			}
		}
	}

	private static AnswerData FindAnswer(int index)
	{
		return UnityEngine.Object.FindObjectsByType<AnswerData>(FindObjectsSortMode.None).FirstOrDefault((AnswerData x) => x.AnswerIndex == index);
	}

	// Bot (or a player who left): right answer 65 % of the time.
	private void BotAnswer()
	{
		if (current == null)
		{
			return;
		}
		List<int> right = current.GetCorrectAnswers();
		List<int> wrong = Enumerable.Range(0, current.Answers.Length).Where((int i) => !right.Contains(i)).ToList();
		int pick = (UnityEngine.Random.value < 0.65f || wrong.Count == 0) ? right[0] : wrong[UnityEngine.Random.Range(0, wrong.Count)];
		NetGame.Offer("pk", NetGame.Data("i", pick));
		NetGame.Offer("ac", new Newtonsoft.Json.Linq.JObject { ["p"] = new Newtonsoft.Json.Linq.JArray(pick), ["tl"] = Mathf.Max(0f, timeLeft) });
	}

	// Called by the "Accept" button, and by the timer when time is out.
	public void Accept()
	{
		if (accepting || current == null)
		{
			return;
		}
		if (NetGame.Online)
		{
			NetGame.Offer("ac", new Newtonsoft.Json.Linq.JObject
			{
				["p"] = new Newtonsoft.Json.Linq.JArray(PickedAnswers.Select((AnswerData x) => x.AnswerIndex)),
				["tl"] = Mathf.Max(0f, timeLeft)
			});
			return;
		}
		AcceptNow();
	}

	private void AcceptNow()
	{
		if (accepting || current == null)
		{
			return;
		}
		accepting = true;
		UpdateTimer(state: false);
		bool flag = CompareAnswers();
		questionsAnswered++;
		int points = 0;
		if (flag)
		{
			CorrectCount++;
			float speed = totalTime > 0 ? Mathf.Clamp01(timeLeft / totalTime) : 0f;
			points = Mathf.RoundToInt(LevelPoints[level] * (1f + 0.5f * speed));
		}
		UpdateScore(points);
		UpdateELO(flag, current.Difficulty);
		ShowAnswerColors();
		AudioManager.Instance.PlaySound(flag ? "CorrectSFX" : "IncorrectSFX");
		StartCoroutine(AfterAnswer(flag, points));
	}

	private IEnumerator AfterAnswer(bool correct, int points)
	{
		yield return new WaitForSeconds(0.9f);          // let the player see the right answer in green
		events.DisplayResolutionScreen?.Invoke(correct ? UIManager.ResolutionScreenType.Correct : UIManager.ResolutionScreenType.Incorrect, points);
		yield return new WaitForSeconds(1.3f);
		level = Mathf.Clamp(level + (correct ? 1 : -1), 0, 2);
		if (questionsAnswered >= QuestionsPerQuiz)
		{
			ShowFinalResults();
			yield return new WaitForSeconds(4f);
			quiz.EndQuizGame();
		}
		else
		{
			Display();
		}
	}

	private void ShowFinalResults()
	{
		FinalScore = events.CurrentFinalScore;
		string result = CorrectCount == 3 ? "PERFECT! 3/3" : (CorrectCount == 2 ? "GOOD! 2/3" : $"{CorrectCount}/3  -1 HEART");
		int delta = EloDelta;
		events.FinishTitle = result + "\n<size=60%>Elo " + (delta >= 0 ? "+" : "") + delta + "  (" + Mathf.RoundToInt(playerELO) + ")</size>";
		SetHighscore();
		events.DisplayResolutionScreen?.Invoke(UIManager.ResolutionScreenType.Finish, events.CurrentFinalScore);
		Debug.Log($"Quiz {selectedCategory}: {CorrectCount}/3, {FinalScore} pts, Elo {eloAtStart:F0} -> {playerELO:F0}");
	}

	// Right answer in green, the wrong one the player picked in red.
	private void ShowAnswerColors()
	{
		List<int> correctAnswers = current.GetCorrectAnswers();
		foreach (AnswerData answer in UnityEngine.Object.FindObjectsByType<AnswerData>(FindObjectsSortMode.None))
		{
			TextMeshProUGUI label = answer.GetComponentInChildren<TextMeshProUGUI>();
			if (correctAnswers.Contains(answer.AnswerIndex))
			{
				answer.SetButtonColor(new Color(0.2f, 1f, 0.3f));
				if (label != null)
				{
					label.color = new Color(0.55f, 1f, 0.55f);
					label.fontStyle |= FontStyles.Bold;
				}
			}
			else if (PickedAnswers.Contains(answer))
			{
				answer.SetButtonColor(new Color(1f, 0.25f, 0.2f));
				if (label != null)
				{
					label.color = new Color(1f, 0.55f, 0.5f);
					label.fontStyle |= FontStyles.Strikethrough;
				}
			}
		}
	}

	private void UpdateTimer(bool state)
	{
		if (state)
		{
			IE_StartTimer = StartTimer();
			StartCoroutine(IE_StartTimer);
			timerAnimtor.SetInteger(timerStateParaHash, 2);
			return;
		}
		if (IE_StartTimer != null)
		{
			StopCoroutine(IE_StartTimer);
		}
		timerAnimtor.SetInteger(timerStateParaHash, 1);
	}

	private IEnumerator StartTimer()
	{
		totalTime = current.UseTimer ? current.Timer : TimerForLevel(level);
		timeLeft = totalTime;
		timerText.color = timerDefaultColor;
		timerText.text = totalTime.ToString();
		while (timeLeft > 0f)
		{
			yield return null;
			int before = Mathf.CeilToInt(timeLeft);
			timeLeft -= Time.deltaTime;
			int now = Mathf.CeilToInt(Mathf.Max(0f, timeLeft));
			if (now != before)
			{
				timerText.text = now.ToString();
				if (now <= 5)
				{
					AudioManager.Instance.PlaySound("CountdownSFX");   // tick only for the last seconds
				}
				timerText.color = now <= totalTime / 4 ? timerAlmostOutColor : (now <= totalTime / 2 ? timerHalfWayOutColor : timerDefaultColor);
			}
		}
		Accept();
	}

	// Elo: expected result against the question's rating, K = 24.
	private void UpdateELO(bool isCorrect, int questionDiff)
	{
		float questionRating = 700f + 100f * questionDiff;
		float expected = 1f / (1f + Mathf.Pow(10f, (questionRating - playerELO) / 400f));
		float change = K * ((isCorrect ? 1f : 0f) - expected);
		playerELO = Mathf.Clamp(playerELO + change, 400f, 2400f);
	}

	private void SetHighscore()
	{
		if (PlayerPrefs.GetInt("Game_Highscore_Value") < events.CurrentFinalScore)
		{
			PlayerPrefs.SetInt("Game_Highscore_Value", events.CurrentFinalScore);
		}
	}

	private void UpdateScore(int add)
	{
		events.CurrentFinalScore += add;
		events.ScoreUpdated?.Invoke();
	}

	private static int LevelOf(Question q)
	{
		return q.Difficulty <= 3 ? 0 : (q.Difficulty <= 6 ? 1 : 2);
	}

	// Picks an unused question of the wanted level (or the closest level that still has one).
	private Question PickQuestion(int wantedLevel)
	{
		if (IsMath)
		{
			// v3: about 1 math question in 3 is a logic puzzle or riddle from the bank
			// (Resources/Questions/math); the others are calculations made on the fly.
			if (_questions == null || _questions.Length == 0 || UnityEngine.Random.Range(0, 3) != 0)
			{
				return MathQuestionGenerator.Make(wantedLevel);
			}
		}
		if (_questions == null || _questions.Length == 0)
		{
			return null;
		}
		HashSet<string> used = SeenSet(selectedCategory);
		int level = Mathf.Clamp(wantedLevel, 0, 2);
		List<Question> ofLevel = _questions.Where((Question q) => LevelOf(q) == level).ToList();
		if (ofLevel.Count == 0)
		{
			ofLevel = _questions.ToList();
		}
		List<Question> fresh = ofLevel.Where((Question q) => !used.Contains(q.name)).ToList();
		if (fresh.Count == 0)
		{
			// Every question of this level was asked: start this level again.
			foreach (Question q in ofLevel)
			{
				used.Remove(q.name);
			}
			fresh = ofLevel;
		}
		Question pick = fresh[UnityEngine.Random.Range(0, fresh.Count)];
		used.Add(pick.name);
		SaveSeen(selectedCategory);
		return pick;
	}

	private Question UnusedFallback()
	{
		return _questions[UnityEngine.Random.Range(0, _questions.Length)];
	}

	public void SetCategory(string category)
	{
		selectedCategory = category;
		Content.SetActive(value: true);
		LoadQuestions(category);
		Display();
	}

	private void LoadQuestions(string category)
	{
		string text = "Questions/" + selectedCategory;
		_questions = Resources.LoadAll<Question>(text);
		Debug.Log("Quiz: " + _questions.Length + " questions in " + text + (IsMath ? " (plus generated calculations)" : ""));
		if (_questions.Length == 0 && !IsMath)
		{
			Debug.LogError("No questions found at " + text);
		}
	}

	public void UpdateAnswers(AnswerData newAnswer)
	{
		if (current == null || accepting)
		{
			return;
		}
		if (current.GetAnswerType == Question.AnswerType.Single)
		{
			foreach (AnswerData pickedAnswer in PickedAnswers)
			{
				if (pickedAnswer != newAnswer)
				{
					pickedAnswer.Reset();
				}
			}
			PickedAnswers.Clear();
			PickedAnswers.Add(newAnswer);
		}
		else if (PickedAnswers.Contains(newAnswer))
		{
			PickedAnswers.Remove(newAnswer);
		}
		else
		{
			PickedAnswers.Add(newAnswer);
		}
	}

	public void EraseAnswers()
	{
		PickedAnswers = new List<AnswerData>();
	}

	private bool CompareAnswers()
	{
		if (PickedAnswers.Count == 0)
		{
			return false;
		}
		List<int> correctAnswers = current.GetCorrectAnswers();
		List<int> list = PickedAnswers.Select((AnswerData x) => x.AnswerIndex).ToList();
		return !correctAnswers.Except(list).Any() && !list.Except(correctAnswers).Any();
	}

	// Witch ability: shows one wrong answer in red.
	public void ActivateWitchMode()
	{
		if (current == null)
		{
			return;
		}
		if (NetGame.Online)
		{
			List<int> right = current.GetCorrectAnswers();
			List<int> wrongIndexes = Enumerable.Range(0, current.Answers.Length).Where((int i) => !right.Contains(i)).ToList();
			if (wrongIndexes.Count > 0)
			{
				NetGame.Offer("wt", NetGame.Data("i", wrongIndexes[UnityEngine.Random.Range(0, wrongIndexes.Count)]));
			}
			return;
		}
		Ability?.Invoke();
		AudioScript.instance.PlaySFX("Witch");
		NotifyWitchSpell();
		List<int> correctAnswers = current.GetCorrectAnswers();
		List<AnswerData> list = (from answer in UnityEngine.Object.FindObjectsByType<AnswerData>(FindObjectsSortMode.None)
			where !correctAnswers.Contains(answer.AnswerIndex)
			select answer).ToList();
		if (list.Count > 0)
		{
			list[UnityEngine.Random.Range(0, list.Count)].SetButtonColor(Color.red);
		}
	}

	// v3: says that the spell was cast, never which answer it marks.
	private void NotifyWitchSpell()
	{
		string name = quiz != null && quiz.player != null ? quiz.player.Name : "The Witch";
		GameNotify.Show(NotifyKind.Power, "Mysterious Spell", name + " has cast a mysterious spell! One false answer is now cursed...", "witch", "icon_witch");
	}

	public void RestartGame()
	{
		SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
	}

	public void QuitGame()
	{
		Application.Quit();
	}
}
