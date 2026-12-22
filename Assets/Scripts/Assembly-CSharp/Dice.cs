using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public class Dice : MonoBehaviour
{
	[Header("Prefabs")]
	[SerializeField]
	private GameObject Dice_canvas;

	[Header("Events")]
	[HideInInspector]
	public UnityEvent End_rolling = new UnityEvent();

	[HideInInspector]
	public UnityEvent End_Help = new UnityEvent();

	[Header("Components")]
	private GameObject dice;

	private Button RollButton;

	private Button HelpButton;

	private StatsController statsController;

	[SerializeField]
	private List<Sprite> diceList;

	[Header("States")]
	private bool is_rolling;

	private int result;

	[Header("Help")]
	[SerializeField]
	private GameObject HelpCanvasPrefab;

	[SerializeField]
	private GameObject PlayerIconPrefab;

	public void Initialize(GameObject Dice_canvas, GameObject HelpCanvasPrefab, GameObject PlayerIconPrefab, StatsController statsController, List<Sprite> diceList)
	{
		this.Dice_canvas = Dice_canvas;
		this.HelpCanvasPrefab = HelpCanvasPrefab;
		this.PlayerIconPrefab = PlayerIconPrefab;
		this.diceList = diceList;
		End_rolling = new UnityEvent();
		End_Help = new UnityEvent();
		SetStatController(statsController);
	}

	public void SetStatController(StatsController statsController)
	{
		this.statsController = statsController;
	}

	public void Start_rolling(Player player, bool active_help)
	{
		is_rolling = true;
		dice = Object.Instantiate(Dice_canvas);
		dice.name = "Dice";
		if (active_help)
		{
			RollButton = dice.transform.Find("Roll button").gameObject.GetComponent<Button>();
			RollButton.gameObject.SetActive(value: true);
			RollButton.onClick.AddListener(() =>
			{
				if (NetGame.Online)
				{
					NetGame.Offer("roll");   // online: applied when the server sends it back to everybody
					return;
				}
				StartCoroutine(Roll_Sequence());
			});
			HelpButton = dice.transform.Find("Help button").gameObject.GetComponent<Button>();
			HelpButton.gameObject.SetActive(value: true);
			HelpButton.onClick.AddListener(() =>
			{
				Help(player);
			});
		}
		else
		{
			RollButton = dice.transform.Find("FullRoll button").gameObject.GetComponent<Button>();
			RollButton.gameObject.SetActive(value: true);
			RollButton.onClick.AddListener(() =>
			{
				if (NetGame.Online)
				{
					NetGame.Offer("roll");
					return;
				}
				StartCoroutine(Roll_Sequence());
			});
		}
		if (NetGame.Online)
		{
			// Online: wait for "roll" or "help" (give a heart) from the player whose turn it is.
			// A bot rolls after 2 s; an idle player rolls automatically after 60 s.
			NetGame.Open("dice", new[] { "roll", "help" }, new[] { "roll", "help" }, a =>
			{
				if (dice == null)
				{
					return;                     // the game ended meanwhile (timer)
				}
				if (a.K == "roll")
				{
					StartCoroutine(Roll_Sequence());
				}
				else
				{
					GiveHeart(a.I("i"), player);
				}
			}, bot: () => NetGame.Offer("roll"), botDelay: 2f, afk: 60f);
		}
		StartCoroutine(Choose_sequence());
	}

	private IEnumerator Roll_Sequence()
	{
		float timer = 3f;
		// Online: the result comes from the shared random generator (same on every computer);
		// the faces shown during the animation are only decoration.
		int netI = NetGame.Online ? NetGame.Range(1, diceList.Count) : 0;
		int netJ = NetGame.Online ? NetGame.Range(1, diceList.Count) : 0;
		AudioScript.instance.PlaySFX("Dice");
		Image dice1 = dice.transform.Find("DiceHolder").transform.Find("Dice1").gameObject.GetComponent<Image>();
		Image dice2 = dice.transform.Find("DiceHolder").transform.Find("Dice2").gameObject.GetComponent<Image>();
		int i = 0;
		int j = 0;
		while (timer > 0f)
		{
			if (dice1 == null || dice2 == null)
			{
				yield break;                    // the game ended during the roll (timer): the dice are gone
			}
			timer -= Time.deltaTime;
			i = Random.Range(1, diceList.Count);
			dice1.sprite = diceList[i - 1];
			j = Random.Range(1, diceList.Count);
			dice2.sprite = diceList[j - 1];
			yield return new WaitForSeconds(0.1f);
			timer -= 0.1f;
		}
		if (dice1 == null || dice2 == null)
		{
			yield break;
		}
		if (NetGame.Online)
		{
			i = netI;
			j = netJ;
			dice1.sprite = diceList[i - 1];
			dice2.sprite = diceList[j - 1];
		}
		result = i + j;
		is_rolling = false;
	}

	private IEnumerator Choose_sequence()
	{
		yield return new WaitUntil(() => !is_rolling);
		yield return new WaitForSeconds(3f);
		Object.Destroy(dice);
		End_rolling.Invoke();
	}

	private void Help(Player player)
	{
		if (player.Health == 1)
		{
			dice.transform.Find("LowHealth message").gameObject.SetActive(value: true);
			return;
		}
		GameObject HelpCanvas = Object.Instantiate(HelpCanvasPrefab);
		HelpCanvas.transform.Find("Help Panel").transform.Find("GobackButton").gameObject.SetActive(value: true);
		HelpCanvas.transform.Find("Help Panel").transform.Find("GobackButton").gameObject.GetComponent<Button>().onClick.AddListener(() =>
		{
			Object.Destroy(HelpCanvas);
			dice.transform.Find("Help button").gameObject.SetActive(value: true);
			dice.transform.Find("Roll button").gameObject.SetActive(value: true);
			dice.transform.Find("DiceHolder").gameObject.SetActive(value: true);
		});
		dice.transform.Find("Help button").gameObject.SetActive(value: false);
		dice.transform.Find("Roll button").gameObject.SetActive(value: false);
		dice.transform.Find("DiceHolder").gameObject.SetActive(value: false);
		int num = 0;
		for (int num2 = 0; num2 < statsController.PlayersUI.Count; num2++)
		{
			if (statsController.Players[num2] == player)
			{
				num++;
				continue;
			}
			GameObject obj = Object.Instantiate(PlayerIconPrefab, HelpCanvas.transform.Find("PlayersHolder").transform);
			int index = num2;
			Vector3 position = HelpCanvas.transform.Find("Start").transform.GetComponent<RectTransform>().position;
			Vector3 position2 = HelpCanvas.transform.Find("End").transform.GetComponent<RectTransform>().position;
			obj.GetComponent<RectTransform>().position = new Vector3(position.x + (position2.x - position.x) * (float)(num2 - num + 1) / (float)statsController.PlayersUI.Count, position.y, position.z);
			obj.GetComponent<RectTransform>().anchorMax = new Vector2(0f, 0.5f);
			obj.GetComponent<RectTransform>().anchorMin = new Vector2(0f, 0.5f);
			obj.transform.Find("PlayerName").gameObject.GetComponent<TextMeshProUGUI>().text = statsController.Players[num2].Name;
			obj.transform.Find("HeartCount").gameObject.GetComponent<TextMeshProUGUI>().text = statsController.Players[num2].Health.ToString();
			obj.transform.Find("IconPlatform").transform.Find("IconHolder").transform.Find("Icon").transform.gameObject.GetComponent<Image>().sprite = statsController.Players[num2].Icon;
			obj.transform.Find("IconPlatform").AddComponent<Button>().onClick.AddListener(() =>
			{
				Object.Destroy(HelpCanvas);
				if (NetGame.Online)
				{
					if (!NetGame.Offer("help", NetGame.Data("i", index)))
					{
						dice.transform.Find("Help button").gameObject.SetActive(value: true);
						dice.transform.Find("Roll button").gameObject.SetActive(value: true);
						dice.transform.Find("DiceHolder").gameObject.SetActive(value: true);
					}
					return;
				}
				GiveHeart(index, player);
			});
		}
	}

	private void GiveHeart(int playerIndex, Player player)
	{
		if (statsController.Players.IndexOf(player) == playerIndex)
		{
			dice.transform.Find("SamePlayer message").gameObject.SetActive(value: true);
			return;
		}
		statsController.AddHeart(playerIndex);
		statsController.RemoveHeart(statsController.Players.IndexOf(player));
		Player receiver = statsController.Players[playerIndex];
		GameNotify.Show(NotifyKind.Event, "Helping Hand", player.Name + " gives one of their hearts to " + receiver.Name + ".", GameNotify.PortraitOf(player), "icon_help");
		foreach (StatsController.PlayerUI item in statsController.PlayersUI)
		{
			Object.Destroy(item.PlayerStats.GetComponent<Button>());
		}
		Object.Destroy(dice);
		StartCoroutine(Help_visuals(playerIndex, player));
	}

	private IEnumerator Help_visuals(int playerIndex, Player player)
	{
		player.Animation_Handler.ChangeAnimationState("PLAYER_HELP");
		yield return new WaitForSeconds(player.Animation_Handler.GetAnimationLength("PLAYER_HELP"));
		player.Animation_Handler.ChangeAnimationState("PLAYER_IDLE");
		player.Camera.Disactivate_Cameras();
		statsController.Players[playerIndex].Camera.Set_Face_Camera();
		statsController.Players[playerIndex].Animation_Handler.ChangeAnimationState("PLAYER_BUFF");
		yield return new WaitForSeconds(statsController.Players[playerIndex].Animation_Handler.GetAnimationLength("PLAYER_BUFF"));
		statsController.Players[playerIndex].Animation_Handler.ChangeAnimationState("PLAYER_IDLE");
		statsController.Players[playerIndex].Camera.Disactivate_Cameras();
		player.Camera.Set_Face_Camera();
		yield return new WaitForSeconds(1f);
		End_Help.Invoke();
	}

	public int Get_result()
	{
		return result;
	}

	public void DestroyDice()
	{
		if (dice != null)
		{
			Object.Destroy(dice);
		}
	}
}
