using System.Collections;
using UnityEngine;
using UnityEngine.Splines;

public class PotionMiniGame : Quiz
{
	[SerializeField]
	private GameObject MiniGame;

	[SerializeField]
	private SplineKnotIndex MainSpline = new SplineKnotIndex(6, 0);

	[SerializeField]
	private SplineKnotIndex ShortCut = new SplineKnotIndex(3, 108);

	private bool isWon;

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
		if (isWon)
		{
			player.currentKnot = ShortCut;
			player.nextKnot = ShortCut;
			GameNotify.Show(NotifyKind.Event, "Shortcut Found!", player.Name + " brews the right potion and takes a secret shortcut!", GameNotify.PortraitOf(player), "icon_shortcut");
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
