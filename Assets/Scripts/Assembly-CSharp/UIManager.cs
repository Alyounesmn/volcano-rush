using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class UIManager : MonoBehaviour
{
	public enum ResolutionScreenType
	{
		Correct = 0,
		Incorrect = 1,
		Finish = 2
	}

	[Header("References")]
	[SerializeField]
	private GameEvents events;

	[Header("UI Elements (Prefabs)")]
	[SerializeField]
	private AnswerData answerPrefab;

	[SerializeField]
	private UIElements uIElements;

	[Space]
	[SerializeField]
	private UIManagerParameters parameters;

	private List<AnswerData> currentAnswers = new List<AnswerData>();

	private int resStateParaHash;

	private IEnumerator IE_DisplayTimedResolution;

	private void OnEnable()
	{
		GameEvents gameEvents = events;
		gameEvents.UpdateQuestionUI = (GameEvents.UpdateQuestionUICallback)Delegate.Combine(gameEvents.UpdateQuestionUI, new GameEvents.UpdateQuestionUICallback(UpdateQuestionUI));
		GameEvents gameEvents2 = events;
		gameEvents2.DisplayResolutionScreen = (GameEvents.DisplayResolutionScreenCallback)Delegate.Combine(gameEvents2.DisplayResolutionScreen, new GameEvents.DisplayResolutionScreenCallback(DisplayResolution));
		GameEvents gameEvents3 = events;
		gameEvents3.ScoreUpdated = (GameEvents.ScoreUpdatedCallback)Delegate.Combine(gameEvents3.ScoreUpdated, new GameEvents.ScoreUpdatedCallback(UpdateScoreUI));
	}

	private void OnDisable()
	{
		GameEvents gameEvents = events;
		gameEvents.UpdateQuestionUI = (GameEvents.UpdateQuestionUICallback)Delegate.Remove(gameEvents.UpdateQuestionUI, new GameEvents.UpdateQuestionUICallback(UpdateQuestionUI));
		GameEvents gameEvents2 = events;
		gameEvents2.DisplayResolutionScreen = (GameEvents.DisplayResolutionScreenCallback)Delegate.Remove(gameEvents2.DisplayResolutionScreen, new GameEvents.DisplayResolutionScreenCallback(DisplayResolution));
		GameEvents gameEvents3 = events;
		gameEvents3.ScoreUpdated = (GameEvents.ScoreUpdatedCallback)Delegate.Remove(gameEvents3.ScoreUpdated, new GameEvents.ScoreUpdatedCallback(UpdateScoreUI));
	}

	private void Start()
	{
		UpdateScoreUI();
		resStateParaHash = Animator.StringToHash("ScreenState");
	}

	private void UpdateQuestionUI(Question question)
	{
		uIElements.QuestionInfoTextObject.text = question.Info;
		CreateAnswers(question);
	}

	private void DisplayResolution(ResolutionScreenType type, int score)
	{
		UpdateResUI(type, score);
		uIElements.ResolutionScreenAnimator.SetInteger(resStateParaHash, 2);
		uIElements.MainCanvasGroup.blocksRaycasts = false;
		if (type != ResolutionScreenType.Finish)
		{
			if (IE_DisplayTimedResolution != null)
			{
				StopCoroutine(IE_DisplayTimedResolution);
			}
			IE_DisplayTimedResolution = DisplayTimedResolution();
			StartCoroutine(IE_DisplayTimedResolution);
		}
	}

	private IEnumerator DisplayTimedResolution()
	{
		yield return new WaitForSeconds(1f);
		uIElements.ResolutionScreenAnimator.SetInteger(resStateParaHash, 1);
		uIElements.MainCanvasGroup.blocksRaycasts = true;
	}

	private void UpdateResUI(ResolutionScreenType type, int score)
	{
		PlayerPrefs.GetInt("Game_Highscore_Value");
		switch (type)
		{
		case ResolutionScreenType.Correct:
			uIElements.ResolutionBG.color = parameters.CorrectBGColor;
			uIElements.ResolutionStateInfoText.text = "CORRECT!";
			uIElements.ResolutionScoreText.text = "+" + score;
			break;
		case ResolutionScreenType.Incorrect:
			uIElements.ResolutionBG.color = parameters.IncorrectBGColor;
			uIElements.ResolutionStateInfoText.text = "WRONG!";
			uIElements.ResolutionScoreText.text = "+0";
			break;
		case ResolutionScreenType.Finish:
			uIElements.ResolutionBG.color = parameters.FinalBGColor;
			uIElements.ResolutionStateInfoText.text = string.IsNullOrEmpty(events.FinishTitle) ? "FINAL SCORE" : events.FinishTitle;
			StartCoroutine(CalculateScore());
			uIElements.FinishUIElements.gameObject.SetActive(value: true);
			break;
		}
	}

	private IEnumerator CalculateScore()
	{
		uIElements.ResolutionScoreText.text = events.CurrentFinalScore.ToString();
		yield return null;
	}

	private void CreateAnswers(Question question)
	{
		EraseAnswers();
		float num = 0f - parameters.Margins;
		for (int i = 0; i < question.Answers.Length; i++)
		{
			AnswerData answerData = UnityEngine.Object.Instantiate(answerPrefab, uIElements.AnswersContentArea);
			answerData.UpdateData(question.Answers[i].Info, i);
			answerData.Rect.anchoredPosition = new Vector2(0f, num);
			num -= answerData.Rect.sizeDelta.y + parameters.Margins;
			uIElements.AnswersContentArea.sizeDelta = new Vector2(uIElements.AnswersContentArea.sizeDelta.x, num * -1f);
			currentAnswers.Add(answerData);
		}
	}

	private void EraseAnswers()
	{
		foreach (AnswerData currentAnswer in currentAnswers)
		{
			UnityEngine.Object.Destroy(currentAnswer.gameObject);
		}
		currentAnswers.Clear();
	}

	private void UpdateScoreUI()
	{
		uIElements.ScoreText.text = "Score: " + events.CurrentFinalScore;
	}
}
