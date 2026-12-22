using UnityEngine;

[CreateAssetMenu(fileName = "GameEvents", menuName = "Quiz/new GameEvents")]
public class GameEvents : ScriptableObject
{
	public delegate void UpdateQuestionUICallback(Question question);

	public delegate void UpdateQuestionAnswerCallback(AnswerData pickedAnswer);

	public delegate void DisplayResolutionScreenCallback(UIManager.ResolutionScreenType type, int score);

	public delegate void ScoreUpdatedCallback();

	public UpdateQuestionUICallback UpdateQuestionUI;

	public UpdateQuestionAnswerCallback UpdateQuestionAnswer;

	public DisplayResolutionScreenCallback DisplayResolutionScreen;

	public ScoreUpdatedCallback ScoreUpdated;

	[HideInInspector]
	public int CurrentFinalScore;

	[HideInInspector]
	public int StartupHighscore;

	// Title of the final quiz screen ("PERFECT! 3/3" + Elo change), set by NormalQuizManager.
	[HideInInspector]
	[System.NonSerialized]
	public string FinishTitle;
}
