using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class StartGameScenario : MonoBehaviour
{
	[SerializeField]
	private Button[] registerOrLoginButtons;

	[SerializeField]
	private TextMeshProUGUI[] playerNames;

	[SerializeField]
	private GameObject[] playerNamesGO;

	[SerializeField]
	private TextMeshProUGUI[] descriptionTitles;

	[SerializeField]
	private GameObject[] descriptionTitlesGO;

	[SerializeField]
	private TextMeshProUGUI[] descriptionTexts;

	[SerializeField]
	private GameObject[] descriptionTextsGO;

	[SerializeField]
	private GameObject[] chooseCharacter;

	[SerializeField]
	private GameObject startGameButton;

	[SerializeField]
	private Image[] characterImages;

	[SerializeField]
	private GameObject[] readyDisplayer;

	[SerializeField]
	private Button[] leftButons;

	[SerializeField]
	private Button[] rightButons;

	private static List<PlayerAccount> listOfPlayers = new List<PlayerAccount>();

	private static int numberOfPlayers;

	public static int numberOfPlayersLeftToAssign;

	public static bool[] ready = new bool[4];

	private string[] descriptionTitlesVal = new string[4] { "The Knight", "Werewolf", "The Witch", "The Jester" };

	private string[] descriptionTextsVal = new string[4] { "", "", "", "" };

	private CharacterType[] characters = new CharacterType[4]
	{
		CharacterType.Knight,
		CharacterType.Werewolf,
		CharacterType.Witch,
		CharacterType.Jester
	};

	public static string[] charactersPaths = new string[4] { "UI/KnightCharacter", "UI/WarewolfCharacter", "UI/WitchCharacter", "UI/JesterCharacter" };

	public int[] charactersIndexes = new int[4];

	[SerializeField]
	public static Sprite[] charactersPictures = new Sprite[4];

	private static int startSlot;

	internal static List<PlayerAccount> ListOfPlayers
	{
		get
		{
			return listOfPlayers;
		}
		set
		{
			listOfPlayers = value;
		}
	}

	private void Start()
	{
		for (int i = 0; i < 4; i++)
		{
			int ii = i;
			playerNames[i].text = "";
			descriptionTitles[i].text = "";
			descriptionTexts[i].text = "";
			leftButons[i].onClick.AddListener(() =>
			{
				changeIndexBy(ii, -1);
			});
			rightButons[i].onClick.AddListener(() =>
			{
				changeIndexBy(ii, 1);
			});
		}
		for (int num = 0; num < 4; num++)
		{
			charactersPictures[num] = Resources.Load<Sprite>(charactersPaths[num]);
		}
		Debug.Log(charactersPictures[0]);
	}

	private void Update()
	{
		updatePlayerSlots();
	}

	public static int GetNumberOfPlayers()
	{
		return numberOfPlayers;
	}

	public void StartGameWithNumberOfPlayers(int numberOfPlayersArg)
	{
		numberOfPlayers = numberOfPlayersArg;
		numberOfPlayersLeftToAssign = numberOfPlayersArg;
		Debug.Log("Starting game with " + numberOfPlayersArg + " players");
	}

	public int decoder(int index)
	{
		return index switch
		{
			0 => 2, 
			1 => 3, 
			2 => 4, 
			_ => 0, 
		};
	}

	public void addPlayer(PlayerAccount player)
	{
		ListOfPlayers.Add(player);
	}

	public void setStartSlot(int startSlotArg)
	{
		startSlot = startSlotArg;
	}

	public static int getStartSlot()
	{
		return startSlot;
	}

	public void startGame()
	{
		Debug.Log("Starting game with " + GameManager.getNumberOfPlayers() + " players");
		for (int i = 0; i < 4; i++)
		{
			if (GameManager.getMenuPlayerAtIndex(i) != null)
			{
				Debug.Log(GameManager.getMenuPlayerAtIndex(i).getCharacter());
			}
		}
		GameManager.printPlayersNames();
		Debug.Log(GameManager.getGameMode());
	}

	public void changeIndexBy(int index, int value)
	{
		if (value == 1)
		{
			charactersIndexes[index] = (charactersIndexes[index] + 1) % 4;
		}
		else
		{
			charactersIndexes[index] = (charactersIndexes[index] + 3) % 4;
		}
	}

	public void setPlayerReady(int index)
	{
		ready[index] = !ready[index];
		if (ready[index])
		{
			readyDisplayer[index].SetActive(value: true);
			rightButons[index].interactable = false;
			leftButons[index].interactable = false;
			GameManager.getMenuPlayerAtIndex(index).setCharacter(characters[charactersIndexes[index]]);
		}
		else
		{
			readyDisplayer[index].SetActive(value: false);
			rightButons[index].interactable = true;
			leftButons[index].interactable = true;
		}
	}

	public int getCharacterIndex(int index)
	{
		return charactersIndexes[index];
	}

	public void updatePlayerSlots()
	{
		for (int i = 0; i < 4; i++)
		{
			if (GameManager.getMenuPlayerAtIndex(i) != null)
			{
				playerNames[i].text = GameManager.getMenuPlayerAtIndex(i).getName();
				chooseCharacter[i].SetActive(value: true);
				descriptionTextsGO[i].SetActive(value: true);
				descriptionTitlesGO[i].SetActive(value: true);
				playerNamesGO[i].SetActive(value: true);
				characterImages[i].sprite = charactersPictures[charactersIndexes[i]];
				descriptionTitles[i].text = descriptionTitlesVal[charactersIndexes[i]];
				descriptionTexts[i].text = descriptionTextsVal[charactersIndexes[i]];
				if (ready[i])
				{
					readyDisplayer[i].SetActive(value: true);
					rightButons[i].interactable = false;
					leftButons[i].interactable = false;
				}
				else
				{
					readyDisplayer[i].SetActive(value: false);
					rightButons[i].interactable = true;
					leftButons[i].interactable = true;
				}
			}
			else
			{
				chooseCharacter[i].SetActive(value: false);
				playerNamesGO[i].SetActive(value: false);
				descriptionTextsGO[i].SetActive(value: false);
				descriptionTitlesGO[i].SetActive(value: false);
			}
		}
		if (GameManager.getNumberOfPlayers() >= 2)
		{
			startGameButton.SetActive(value: true);
		}
		else
		{
			startGameButton.SetActive(value: false);
		}
	}
}
