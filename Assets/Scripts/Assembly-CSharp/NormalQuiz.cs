using UnityEngine;

public class NormalQuiz : Quiz
{
	[SerializeField]
	private GameObject Managers;

	[SerializeField]
	private GameObject WitchButton;

	private void Start()
	{
		EndQuiz.AddListener(() =>
		{
			base.gameObject.SetActive(value: false);
		});
	}

	public override void StartQuiz()
	{
		Managers.GetComponent<NormalQuizManager>().playerELO = player.GetComponent<Player>().Elo;
		Managers.gameObject.SetActive(value: true);
		if (player.abilityType != AbilityType.WITCH_ABILITY || player.abilityCooldown != 0)
		{
			WitchButton.SetActive(value: false);
		}
		Managers.GetComponent<NormalQuizManager>().Ability.AddListener(() =>
		{
			player.abilityCooldown = player.abilityMaxcooldown;
			player.StatsController.UpdateAbility(player.StatsController.Players.IndexOf(player), 1f - (float)player.abilityCooldown / (float)player.abilityMaxcooldown);
		});
	}

	public override void EndQuizGame()
	{
		// v2 rules: the Elo comes from the Elo formula, and a heart is lost when
		// fewer than 2 of the 3 answers are right (see NormalQuizManager).
		NormalQuizManager manager = Managers.GetComponent<NormalQuizManager>();
		player.Elo = (long)Mathf.Round(manager.playerELO);
		if (manager.CorrectCount < 2)
		{
			AudioScript.instance.PlaySFX("Debuff");
			player.HealthDebuff(1, manager.CorrectCount == 0 ? "No right answer!" : "Only 1 right answer out of 3!");
		}
		EndQuiz.Invoke();
	}
}
