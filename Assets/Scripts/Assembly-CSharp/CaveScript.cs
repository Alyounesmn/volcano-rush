using UnityEngine;
using UnityEngine.Splines;

public class CaveScript : Quiz
{
	private Select_button ButtonLeft;

	private Select_button ButtonRight;

	private SplineKnotIndex LeftSpline = new SplineKnotIndex(0, 181);

	private SplineKnotIndex RightSpline = new SplineKnotIndex(8, 0);

	public override void StartQuiz()
	{
		GameObject gameObject = GameObjectUtils.FindInactiveWithTag("Cave");
		gameObject.SetActive(value: true);
		ButtonLeft = gameObject.transform.Find("Left").GetComponent<Select_button>();
		ButtonRight = gameObject.transform.Find("Right").GetComponent<Select_button>();
		// The cave buttons live in the scene: remove the listeners of the previous visit,
		// otherwise they fire again for a destroyed quiz (null "Cave" object -> crash).
		ButtonLeft.click_event.RemoveAllListeners();
		ButtonRight.click_event.RemoveAllListeners();
		ButtonLeft.click_event.AddListener(() =>
		{
			if (NetGame.Online)
			{
				NetGame.Offer("cv", NetGame.Data("c", 0));
				return;
			}
			player.currentKnot = LeftSpline;
			EndQuizGame();
		});
		ButtonRight.click_event.AddListener(() =>
		{
			if (NetGame.Online)
			{
				NetGame.Offer("cv", NetGame.Data("c", 1));
				return;
			}
			player.currentKnot = RightSpline;
			EndQuizGame();
		});
		if (NetGame.Online)
		{
			// Online: the cave path chosen by the player whose turn it is ("cv", c = 0 left, 1 right).
			NetGame.Open("cave", new[] { "cv" }, new[] { "cv" }, a =>
			{
				player.currentKnot = a.I("c") == 0 ? LeftSpline : RightSpline;
				EndQuizGame();
			}, bot: () => NetGame.Offer("cv", NetGame.Data("c", Random.Range(0, 2))), botDelay: 2f, afk: 30f);
		}
	}

	public override void EndQuizGame()
	{
		GameObject cave = GameObject.FindWithTag("Cave");
		if (cave != null)
		{
			cave.SetActive(value: false);
		}
		EndQuiz.Invoke();
	}
}
