using System.Collections;
using UnityEngine;

public class PuzzleMiniGame : Quiz
{
	private bool isWon;

	[SerializeField]
	private GameObject MiniGame;

	public override void StartQuiz()
	{
		NetGame.OpenSideQuest(this.GetType().Name, r =>
		{
			if (r == 1)
			{
				WinNow();
			}
			else if (r == 0)
			{
				LoseNow();
			}
			else
			{
				SkipNow();
			}
		});
	}

	public override void EndQuizGame()
	{
		// Reward: +1 heart for the player who solved the puzzle
		// (before: "+0 steps" for every player, which did nothing).
		if (isWon)
		{
			player.HealthBuff(1, "Puzzle solved!");
		}
		StartCoroutine(EndCorroutine());
	}

	private IEnumerator EndCorroutine()
	{
		yield return new WaitForSeconds(1f);
		MiniGame.SetActive(value: false);
		EndQuiz.Invoke();
	}

	public void Skip()
	{
		if (NetGame.SideQuestResult(2))
		{
			return;
		}
		SkipNow();
	}

	private void SkipNow()
	{
		EndQuizGame();
	}

	public void Win()
	{
		if (NetGame.SideQuestResult(1))
		{
			return;
		}
		WinNow();
	}

	private void WinNow()
	{
		isWon = true;
		EndQuizGame();
	}

	public void Lose()
	{
		if (NetGame.SideQuestResult(0))
		{
			return;
		}
		LoseNow();
	}

	private void LoseNow()
	{
		EndQuizGame();
	}
}
