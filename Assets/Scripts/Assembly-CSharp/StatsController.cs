using System;
using System.Collections;
using System.Collections.Generic;
using EditorAttributes;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class StatsController : MonoBehaviour
{
	[Serializable]
	public class PlayerUI
	{
		public GameObject PlayerStats;

		public PlayerUI(GameObject playerStats)
		{
			PlayerStats = playerStats;
		}
	}

	[Header("Canvas")]
	private GameObject StatsCanvas;

	private TextMeshProUGUI TimerUI;

	[Header("Players")]
	public List<Player> Players = new List<Player>();

	public List<PlayerUI> PlayersUI = new List<PlayerUI>();

	[Header("Prefabs")]
	[SerializeField]
	private GameObject HeartPrefab;

	[SerializeField]
	private GameObject PlayerStatsPrefab;

	[SerializeField]
	private GameObject TimerPrefab;

	[Header("States")]
	private bool active_timer = true;

	private bool active_abilities = true;

	private bool TimerBlinking;

	private int currentPlayer = -1;

	public void Initialize(GameObject HeartPrefab, GameObject PlayerStatsPrefab, GameObject TimerPrefab, bool activeTimer)
	{
		this.HeartPrefab = HeartPrefab;
		this.PlayerStatsPrefab = PlayerStatsPrefab;
		this.TimerPrefab = TimerPrefab;
		active_timer = activeTimer;
	}

	public void AddPlayer(Player player)
	{
		Players.Add(player);
	}

	[Button("Add Heart", 18f, true)]
	public void AddHeart(int playerIndex)
	{
		Players[playerIndex].Health++;
		PlayersUI[playerIndex].PlayerStats.transform.Find("InformationPlatform").transform.Find("InformationHolder").transform.Find("HeartCount").GetComponent<TextMeshProUGUI>().text = Players[playerIndex].Health.ToString();
	}

	[Button("Remove Heart", 18f, true)]
	public void RemoveHeart(int playerIndex)
	{
		if (Players[playerIndex].Health != 0)
		{
			Players[playerIndex].Health--;
			PlayersUI[playerIndex].PlayerStats.transform.Find("InformationPlatform").transform.Find("InformationHolder").transform.Find("HeartCount").GetComponent<TextMeshProUGUI>().text = Players[playerIndex].Health.ToString();
		}
	}

	[Button("Update Timer", 18f, true)]
	public void UpdateTimer(float time)
	{
		TimeSpan timeSpan = TimeSpan.FromSeconds(time);
		string text = $"{timeSpan.Minutes:D2}:{timeSpan.Seconds:D2}";
		TimerUI.text = text;
		if (time < 60f && !TimerBlinking)
		{
			TimerBlinking = true;
			StartCoroutine(TimerBlink());
		}
		else if (time > 60f)
		{
			TimerBlinking = false;
		}
	}

	private IEnumerator TimerBlink()
	{
		while (TimerBlinking)
		{
			TimerUI.color = Color.red;
			yield return new WaitForSeconds(0.5f);
			TimerUI.color = Color.white;
			yield return new WaitForSeconds(0.5f);
		}
	}

	[Button("Update Ability", 18f, true)]
	public void UpdateAbility(int playerIndex, float abilitypercent)
	{
		if (active_abilities)
		{
			StartCoroutine(fillLerp(abilitypercent, 1f, PlayersUI[playerIndex].PlayerStats.transform.Find("AbilityPlatform").transform.Find("AbilityHolder").transform.Find("AbilityIcon").GetComponent<Image>()));
		}
	}

	private IEnumerator fillLerp(float end, float duration, Image image)
	{
		float time = 0f;
		float start2 = image.fillAmount;
		while (time < duration)
		{
			image.fillAmount = Mathf.Lerp(start2, end, time / duration);
			time += Time.deltaTime;
			yield return null;
		}
		image.fillAmount = end;
	}

	[Button("Create", 18f, true)]
	public void Create(int StartHealth)
	{
		StatsCanvas = new GameObject("StatsCanvas");
		GameObject gameObject = new GameObject("Players");
		gameObject.transform.SetParent(StatsCanvas.transform);
		for (int i = 0; i < Players.Count; i++)
		{
			GameObject gameObject2 = UnityEngine.Object.Instantiate(PlayerStatsPrefab, gameObject.transform);
			gameObject2.name = "Player " + (i + 1);
			gameObject2.transform.Find("InformationPlatform").transform.Find("InformationHolder").transform.Find("PlayerName").GetComponentInChildren<TextMeshProUGUI>().text = Players[i].Name;
			gameObject2.transform.Find("IconPlatform").transform.Find("IconHolder").transform.Find("Icon").GetComponent<Image>().sprite = Players[i].Icon;
			PlayersUI.Add(new PlayerUI(gameObject2));
			UpdateAbility(i, 0f);
			for (int j = 0; j < StartHealth; j++)
			{
				AddHeart(i);
			}
			gameObject2.SetActive(value: false);
		}
		if (active_timer)
		{
			TimerUI = UnityEngine.Object.Instantiate(TimerPrefab, StatsCanvas.transform).GetComponentInChildren<TextMeshProUGUI>();
			TimerUI.transform.parent.name = "Timer";
		}
		currentPlayer = -1;
	}

	[Button("Show", 18f, true)]
	public void Show(int playernumber)
	{
		Debug.Log("Show Player " + playernumber);
		StartCoroutine(ShowCorroutine(playernumber));
	}

	private IEnumerator ShowCorroutine(int playernumber)
	{
		if (currentPlayer != -1)
		{
			PlayersUI[currentPlayer].PlayerStats.GetComponent<Animations_Handler>().ChangeAnimationState("Exit Animation");
			yield return new WaitForSeconds(PlayersUI[currentPlayer].PlayerStats.GetComponent<Animations_Handler>().GetAnimationLength("Exit Animation"));
			PlayersUI[currentPlayer].PlayerStats.SetActive(value: false);
		}
		currentPlayer = playernumber;
		PlayersUI[currentPlayer].PlayerStats.SetActive(value: true);
	}

	[Button("Hide", 18f, true)]
	public void Hide()
	{
		PlayersUI[currentPlayer].PlayerStats.GetComponent<Animations_Handler>().ChangeAnimationState("Exit Animation");
		StartCoroutine(WaitAndHide());
	}

	private IEnumerator WaitAndHide()
	{
		yield return new WaitForSeconds(TimerUI.transform.parent.GetComponent<Animations_Handler>().GetAnimationLength("Exit Animation"));
		PlayersUI[currentPlayer].PlayerStats.SetActive(value: false);
		currentPlayer = -1;
	}

	public void DestroyStats()
	{
		UnityEngine.Object.Destroy(TimerUI);
		foreach (PlayerUI item in PlayersUI)
		{
			UnityEngine.Object.Destroy(item.PlayerStats);
		}
		foreach (Player player in Players)
		{
			player.DestroyPlayer();
		}
	}
}
