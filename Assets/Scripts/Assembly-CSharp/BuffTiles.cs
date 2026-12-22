using System.Collections;
using UnityEngine;

public class BuffTiles : Quiz
{
	private bool IsWaiting;

	public override void StartQuiz()
	{
		StartCoroutine(BuffCorroutine());
	}

	private IEnumerator BuffCorroutine()
	{
		player.End_Effect.AddListener(() =>
		{
			IsWaiting = false;
		});
		ChooseRandomEffect();
		yield return new WaitUntil(() => !IsWaiting);
		yield return new WaitForSeconds(1f);
		EndQuizGame();
	}

	public override void EndQuizGame()
	{
		EndQuiz.Invoke();
	}

	private void ChooseRandomEffect()
	{
		switch (NetGame.Range(0, 3))   // same choice on every computer online
		{
		case 0:
			IsWaiting = true;
			player.RefreshCooldown();
			break;
		case 1:
			IsWaiting = true;
			player.HealthBuff(1, "A healing spring!");
			break;
		case 2:
			IsWaiting = true;
			player.ExtraStepsBuff(2);
			break;
		}
	}
}
