using System.Collections;
using UnityEngine;
using UnityEngine.Splines;

public class MazeMiniGame : Quiz
{
	private bool IsWon;

	[SerializeField]
	private SplineKnotIndex MainSpline = new SplineKnotIndex(5, 0);

	[SerializeField]
	private SplineKnotIndex ShortCut = new SplineKnotIndex(1, 124);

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
		if (IsWon)
		{
			player.currentKnot = ShortCut;
			player.nextKnot = ShortCut;
			GameNotify.Show(NotifyKind.Event, "Shortcut Found!", player.Name + (" wins the maze and takes a secret shortcut!"), GameNotify.PortraitOf(player), "icon_shortcut");
		}
		else
		{
			player.currentKnot = MainSpline;
			player.nextKnot = MainSpline;
		}
		StartCoroutine(EndCorroutine());
	}

	private IEnumerator EndCorroutine()
	{
		yield return new WaitForSeconds(1f);
		EndQuiz.Invoke();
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
		IsWon = true;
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
		IsWon = false;
		EndQuizGame();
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
		IsWon = false;
		EndQuizGame();
	}
}
