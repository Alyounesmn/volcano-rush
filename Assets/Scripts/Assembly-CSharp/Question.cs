using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "New Question", menuName = "Quiz/new Question")]
public class Question : ScriptableObject
{
	public enum AnswerType
	{
		Multi = 0,
		Single = 1
	}

	[SerializeField]
	public string _info = string.Empty;

	[SerializeField]
	private Answer[] _answers;

	[SerializeField]
	public bool _useTimer;

	[SerializeField]
	public int _timer;

	[SerializeField]
	[Range(0f, 10f)]
	public int _difficulty;

	[SerializeField]
	public AnswerType _answerType;

	[SerializeField]
	public int _addScore = 10;

	public string Info => _info;

	public Answer[] Answers => _answers;

	public bool UseTimer => _useTimer;

	public int Timer => _timer;

	public int Difficulty => _difficulty;

	public AnswerType GetAnswerType => _answerType;

	public int AddScore => _addScore;

	// Creates a single-answer question from code (math generator, question importer).
	public static Question Create(string info, string[] answers, int correctIndex, int difficulty, int timer)
	{
		Question q = CreateInstance<Question>();
		q.name = info.Length > 40 ? info.Substring(0, 40) : info;
		q._info = info;
		q._answers = new Answer[answers.Length];
		for (int i = 0; i < answers.Length; i++)
		{
			q._answers[i] = new Answer { _info = answers[i], _isCorrect = i == correctIndex };
		}
		q._difficulty = difficulty;
		q._useTimer = timer > 0;
		q._timer = timer;
		q._answerType = AnswerType.Single;
		q._addScore = difficulty <= 3 ? 10 : (difficulty <= 6 ? 20 : 30);
		return q;
	}

	// Online games: rebuilds the question picked by the player whose turn it is (sent by the network).
	public static Question FromNet(string name, string info, string[] answers, int[] correct, int difficulty, int timer, bool multi)
	{
		Question q = CreateInstance<Question>();
		q.name = name;
		q._info = info;
		q._answers = new Answer[answers.Length];
		for (int i = 0; i < answers.Length; i++)
		{
			q._answers[i] = new Answer { _info = answers[i], _isCorrect = System.Array.IndexOf(correct, i) >= 0 };
		}
		q._difficulty = difficulty;
		q._useTimer = timer > 0;
		q._timer = timer;
		q._answerType = multi ? AnswerType.Multi : AnswerType.Single;
		q._addScore = difficulty <= 3 ? 10 : (difficulty <= 6 ? 20 : 30);
		return q;
	}

	public List<int> GetCorrectAnswers()
	{
		List<int> list = new List<int>();
		for (int i = 0; i < Answers.Length; i++)
		{
			if (Answers[i].IsCorrect)
			{
				list.Add(i);
			}
		}
		return list;
	}
}
