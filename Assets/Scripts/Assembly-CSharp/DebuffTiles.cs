using System.Collections;
using UnityEngine;

public class DebuffTiles : Quiz
{
	private bool IsWaiting;

	public override void StartQuiz()
	{
		StartCoroutine(DeBuffCorroutine());
	}

	private IEnumerator DeBuffCorroutine()
	{
		player.End_Effect.AddListener(() =>
		{
			IsWaiting = false;
		});
		ChooseRandomEffect();
		yield return new WaitUntil(() => !IsWaiting);
		yield return new WaitForSeconds(1f);
		IsWaiting = false;
		EndQuizGame();
	}

	public override void EndQuizGame()
	{
		EndQuiz.Invoke();
	}

	private void ChooseRandomEffect()
	{
		int num = NetGame.Range(0, 100);   // same choice on every computer online
		if (num >= 0 && num < 33)
		{
			IsWaiting = true;
			player.HealthDebuff(1, "A hidden trap!");   // was 2 hearts out of 3: too harsh
			return;
		}
		int num2 = num;
		if (num2 >= 30 && num2 < 66)
		{
			IsWaiting = true;
			player.SetDizzy(2);
			return;
		}
		int num3 = num;
		if (num3 >= 60 && num3 < 99)
		{
			IsWaiting = true;
			player.GoBackDebuff(3);
		}
		else
		{
			// 1 % "instant kill" (it ended the game for everybody) replaced by going back.
			IsWaiting = true;
			player.GoBackDebuff(3);
		}
	}
}
