using System.Collections;
using System.Collections.Generic;
using System.IO;
using Cinemachine;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class GameManager : MonoBehaviour
{
	[Header("Scene Data")]
	[SerializeField]
	private SceneData sceneData;

	[Header("Player")]
	private static MenuPlayer[] menuPlayers = new MenuPlayer[4];

	private List<MenuPlayer> players = new List<MenuPlayer>();

	private List<Player> playersList = new List<Player>();

	[Header("GameMode")]
	[SerializeField]
	public static GameMode gameMode;

	[Header("Loading Scene")]
	[SerializeField]
	private GameObject loadingScene;

	[SerializeField]
	private Image loadingBar;

	[Header("Quizes in Tiles")]
	[SerializeField]
	private List<GameObject> QuizesPrefabs;

	private void Start()
	{
		Object.DontDestroyOnLoad(base.gameObject);
		for (int i = 0; i < 4; i++)
		{
			menuPlayers[i] = null;
		}
	}

	private void Update()
	{
	}

	public static void addPlayer(MenuPlayer player, int startSlot)
	{
		menuPlayers[startSlot] = player;
	}

	public void setGameModeToClassic()
	{
		gameMode = GameMode.Classic;
	}

	public void setGameModeToRush()
	{
		gameMode = GameMode.Rush;
	}

	public void setGameModeToNightmare()
	{
		gameMode = GameMode.Nightmare;
	}

	public static int getNumberOfPlayers()
	{
		int num = 0;
		for (int i = 0; i < 4; i++)
		{
			if (StartGameScenario.ready[i])
			{
				num++;
			}
		}
		return num;
	}

	public static void printPlayersNames()
	{
		for (int i = 0; i < 4; i++)
		{
			if (menuPlayers[i] != null)
			{
				Debug.Log(menuPlayers[i].getName());
			}
		}
	}

	public static MenuPlayer getMenuPlayerAtIndex(int index)
	{
		return menuPlayers[index];
	}

	public static GameMode getGameMode()
	{
		return gameMode;
	}

	public static bool playerExists(string playername)
	{
		bool result = false;
		for (int i = 0; i < 4; i++)
		{
			MenuPlayer menuPlayer = menuPlayers[i];
			if (menuPlayer != null && menuPlayer.getName() == playername)
			{
				return true;
			}
		}
		return result;
	}

	public void resetPlayers()
	{
		for (int i = 0; i < 4; i++)
		{
			menuPlayers[i] = null;
		}
	}

	public void resetMode()
	{
		gameMode = GameMode.Classic;
	}

	private bool gameStarting;

	public void StartGame()
	{
		// A double click on "Start !" loaded the game twice (crash or 8 players).
		if (gameStarting)
		{
			return;
		}
		gameStarting = true;
		Fillplayers();
		foreach (MenuPlayer player in players)
		{
			if (player != null)
			{
				GameObject obj = new GameObject(player.getName());
				obj.AddComponent<MenuPlayerHolder>().Initialize(player);
				Object.DontDestroyOnLoad(obj);
			}
		}
		StartCoroutine(StartGameAsync());
	}

	private IEnumerator StartGameAsync()
	{
		Application.backgroundLoadingPriority = ThreadPriority.Low;
		loadingScene.SetActive(value: true);
		AsyncOperation asyncOperation = SceneManager.LoadSceneAsync("Game Scene", LoadSceneMode.Single);
		asyncOperation.allowSceneActivation = false;
		while (asyncOperation.progress < 0.9f)
		{
			float fillAmount = Mathf.Clamp01(asyncOperation.progress / 0.9f);
			loadingBar.fillAmount = fillAmount;
			yield return null;
		}
		loadingBar.fillAmount = 1f;
		asyncOperation.allowSceneActivation = true;
		yield return new WaitUntil(() => asyncOperation.isDone);
		Object.Destroy(loadingScene);
		SetScene();
	}

	private void SetScene()
	{
		Debug.Log("Setting up the scene...");
		bool active_abilities = gameMode != GameMode.Nightmare;
		bool flag = ((gameMode != GameMode.Classic) ? true : false);
		sceneData = Object.FindFirstObjectByType<SceneData>();
		if (sceneData == null)
		{
			Debug.LogError("SceneData not found in the scene.");
			return;
		}
		// Online: the map (bonus / trap / puzzle tiles, quiz domains) and the start positions come from
		// the room seed, so every computer builds exactly the same game.
		setupRng = NetGame.Online ? new System.Random(NetGame.Seed) : null;
		InitializeTiles();
		StatsController statsController = new GameObject("StatsController").AddComponent<StatsController>();
		statsController.Initialize(sceneData.HeartPrefab, sceneData.PlayerStatsPrefab, sceneData.TimerPrefab, flag);
		List<int> list = new List<int> { 0, 1, 2, 3 };
		Shuffle(list);
		GameObject gameObject = new GameObject("Players");
		GameObject gameObject2 = new GameObject("Camera System");
		for (int i = 0; i < players.Count; i++)
		{
			GameObject gameObject3 = Object.Instantiate(sceneData.Player_Prefab);
			gameObject3.name = "Player" + (i + 1);
			gameObject3.transform.SetParent(gameObject.transform);
			switch (players[i].character)
			{
			case CharacterType.Knight:
				Object.Instantiate(sceneData.Knight_Prefab, gameObject3.transform).transform.name = "Character";
				break;
			case CharacterType.Witch:
				Object.Instantiate(sceneData.Witch_Prefab, gameObject3.transform).transform.name = "Character";
				break;
			case CharacterType.Jester:
				Object.Instantiate(sceneData.Jester_Prefab, gameObject3.transform).transform.name = "Character";
				break;
			case CharacterType.Werewolf:
				Object.Instantiate(sceneData.Werewolf_Prefab, gameObject3.transform).transform.name = "Character";
				break;
			}
			Player component = gameObject3.GetComponent<Player>();
			gameObject3.GetComponent<Dice>().Initialize(sceneData.Dice_canvas_Prefab, sceneData.HelpCanvasPrefab, sceneData.PlayerIconPrefab, statsController, sceneData.DiceList);
			gameObject3.GetComponent<Junction_handler>().Initialize(sceneData.Button_Prefab);
			Camera_handler component2 = gameObject3.GetComponent<Camera_handler>();
			GameObject obj = Object.Instantiate(sceneData.CameraSystemPrefab);
			obj.name = "Player" + (i + 1);
			obj.transform.SetParent(gameObject2.transform);
			CinemachineVirtualCamera component3 = obj.transform.Find("Follow_camera").GetComponent<CinemachineVirtualCamera>();
			component3.Follow = gameObject3.transform;
			component3.LookAt = gameObject3.transform;
			CinemachineVirtualCamera component4 = obj.transform.Find("Junction_camera").GetComponent<CinemachineVirtualCamera>();
			component4.Follow = gameObject3.transform;
			component4.LookAt = gameObject3.transform;
			CinemachineVirtualCamera component5 = obj.transform.Find("Face_camera").GetComponent<CinemachineVirtualCamera>();
			component5.Follow = gameObject3.transform;
			component5.LookAt = gameObject3.transform;
			CinemachineFreeLook component6 = obj.transform.Find("FreeLook_camera").GetComponent<CinemachineFreeLook>();
			component6.Follow = gameObject3.transform.Find("Player_Canvas");
			component6.LookAt = gameObject3.transform.Find("Player_Canvas");
			component2.Initialize(component3, component4, component5, component6);
			component.Initialize(players[i].name, players[i].elo, sceneData.Player_turn_Prefab, sceneData.pathSystem, active_abilities, statsController, sceneData.JesteraAbility_Prefab);
			component.Start_position(list[i]);
			playersList.Add(component);
		}
		playersList[0].Camera.Set_Face_Camera();
		playersList[0].Camera.Disactivate_Cameras();
		int startHealth = ((players.Count == 2) ? 4 : 3);
		statsController.Create(startHealth);
		Game_logic game_logic = new GameObject("GameLogic").AddComponent<Game_logic>();
		float startTimer = gameMode switch
		{
			GameMode.Classic => 0f, 
			GameMode.Rush => playersList.Count * 9 * 90, 
			GameMode.Nightmare => playersList.Count * 9 * 85, 
			_ => 0f, 
		};
		if (flag && NetAutoStart.TestTimer > 0f)
		{
			startTimer = NetAutoStart.TestTimer;   // tests only (-testtimer N): short Rush / Nightmare game
		}
		game_logic.Initialize(StartTimer: startTimer, players: playersList, StatsController: statsController, active_timer: flag, active_abilities: active_abilities, IntroGameObject: sceneData.IntroGameobject, LoseGameobject: sceneData.LoseGameobject);
		if (NetGame.Online)
		{
			NetGame.AttachGame(playersList, statsController, game_logic);
		}
		game_logic.LaunchGame();
		game_logic.EndGame.AddListener(End);
	}

	private System.Random setupRng;

	private float SetupValue()
	{
		return setupRng != null ? (float)setupRng.NextDouble() : Random.value;
	}

	private int SetupRange(int min, int max)
	{
		return setupRng != null ? setupRng.Next(min, max) : Random.Range(min, max);
	}

	// Side quests that do not depend on where they are on the map, found on the map's own tiles.
	private GameObject FindTilePrefab<T>() where T : Quiz
	{
		foreach (path path in sceneData.pathSystem.Paths)
		{
			foreach (tile tile in path.Tiles)
			{
				if (tile.QuizPrefab != null && tile.QuizPrefab.GetComponent<T>() != null)
				{
					return tile.QuizPrefab;
				}
			}
		}
		return null;
	}

	private void InitializeTiles()
	{
		// v2: more surprises during a game. On each quiz tile: 6 % puzzle mini-game,
		// 4 % bonus tile, 3 % trap tile, otherwise a quiz of a random domain.
		// (Maze, potions and cave stay where they are: they lead to fixed shortcuts.)
		GameObject puzzle = FindTilePrefab<PuzzleMiniGame>();
		GameObject buff = FindTilePrefab<BuffTiles>();
		GameObject debuff = FindTilePrefab<DebuffTiles>();
		int extraPuzzles = 0, extraBuffs = 0, extraDebuffs = 0;
		foreach (path path in sceneData.pathSystem.Paths)
		{
			foreach (tile tile in path.Tiles)
			{
				if (tile.isGameTile || tile.isSpecial || tile.isSideQuest)
				{
					if (!tile.isSpecial && !tile.isSideQuest)
					{
						float roll = SetupValue();
						if (roll < 0.06f && puzzle != null)
						{
							tile.QuizPrefab = puzzle;
							extraPuzzles++;
						}
						else if (roll < 0.10f && buff != null)
						{
							tile.QuizPrefab = buff;
							extraBuffs++;
						}
						else if (roll < 0.13f && debuff != null)
						{
							tile.QuizPrefab = debuff;
							extraDebuffs++;
						}
						else
						{
							tile.QuizPrefab = QuizesPrefabs[SetupRange(0, QuizesPrefabs.Count)];
						}
					}
					if (tile.QuizPrefab == null)
					{
						continue;
					}
					if (tile.QuizPrefab.GetComponent<Quiz>().TilePrefab != null)
					{
						Object.Instantiate(tile.QuizPrefab.GetComponent<Quiz>().TilePrefab, tile.transform.position, tile.transform.rotation).transform.SetParent(tile.transform);
					}
				}
			}
		}
		Debug.Log($"Tiles: +{extraPuzzles} puzzle, +{extraBuffs} bonus, +{extraDebuffs} trap tiles this game");
		ChallengeDirector.Reset(QuizesPrefabs, players.Count, puzzle);
	}

	private void Shuffle<T>(List<T> list)
	{
		for (int i = 0; i < list.Count; i++)
		{
			int index = SetupRange(i, list.Count);
			T value = list[i];
			list[i] = list[index];
			list[index] = value;
		}
	}

	private void Fillplayers()
	{
		MenuPlayer[] array = menuPlayers;
		foreach (MenuPlayer menuPlayer in array)
		{
			if (menuPlayer != null)
			{
				players.Add(menuPlayer);
			}
		}
	}

	private void Refillplayers()
	{
		int num = 0;
		MenuPlayer[] array = menuPlayers;
		foreach (MenuPlayer menuPlayer in array)
		{
			if (menuPlayer != null)
			{
				menuPlayer.elo = playersList[num].Elo;
				num++;
			}
		}
	}

	public static void updateElosInJson()
	{
		string text = Path.Combine(Directory.GetCurrentDirectory(), "Players.json");
		if (!File.Exists(text))
		{
			return;
		}
		Dictionary<string, PlayerAccount> dictionary = JsonConvert.DeserializeObject<Dictionary<string, PlayerAccount>>(File.ReadAllText(text));
		for (int i = 0; i < 4; i++)
		{
			if (menuPlayers[i] != null && dictionary.ContainsKey(menuPlayers[i].getName()))
			{
				PlayerAccount playerAccount = dictionary[menuPlayers[i].getName()];
				playerAccount.elo = menuPlayers[i].elo;
				dictionary[menuPlayers[i].getName()] = playerAccount;
			}
		}
		string contents = JsonConvert.SerializeObject(dictionary, Formatting.Indented);
		File.WriteAllText(text, contents);
	}

	public static void setPlayerElo(int index, long elo)
	{
		menuPlayers[index].elo = elo;
	}

	public static long getPlayerElo(int index)
	{
		return menuPlayers[index].elo;
	}

	private void End()
	{
		Debug.Log("End of the game");
		Refillplayers();
		if (NetGame.Online || onlineFinished)
		{
			// Online: only the profile of this computer's player is saved (if he used a local profile).
			FinishOnline();
		}
		else
		{
			updateElosInJson();
		}
		foreach (Player players in playersList)
		{
			Object.Destroy(players.gameObject);
		}
		Debug.Log("Destroying players");
		SceneManager.LoadScene("Main Menu");
		Object.Destroy(base.gameObject);
	}

	private bool onlineFinished;

	// Online: the game is over (at the same point of the action stream on every computer). The profile of
	// this computer's player is saved and the room is left at once; the end cinematic is then only local.
	public void FinishOnline()
	{
		if (onlineFinished || !NetGame.Online)
		{
			return;
		}
		onlineFinished = true;
		SaveOnlineElo();
		NetSession.I?.GameFinished();
	}

	private void SaveOnlineElo()
	{
		NetSession s = NetSession.I;
		int me = NetGame.MyPlayerIndex;
		if (s == null || string.IsNullOrEmpty(s.ProfileKey) || me < 0 || me >= playersList.Count)
		{
			return;
		}
		string text = Path.Combine(Directory.GetCurrentDirectory(), "Players.json");
		if (!File.Exists(text))
		{
			return;
		}
		Dictionary<string, PlayerAccount> dictionary = JsonConvert.DeserializeObject<Dictionary<string, PlayerAccount>>(File.ReadAllText(text));
		if (dictionary.TryGetValue(s.ProfileKey, out PlayerAccount account))
		{
			account.elo = playersList[me].Elo;
			File.WriteAllText(text, JsonConvert.SerializeObject(dictionary, Formatting.Indented));
			Debug.Log($"Online: Elo of profile {s.ProfileKey} saved: {account.elo}");
		}
	}

	// Online: the player leaves during the game -> back to the main menu, nothing saved.
	public void AbortToMenu()
	{
		StopAllCoroutines();
		foreach (Player p in playersList)
		{
			if (p != null)
			{
				Object.Destroy(p.gameObject);
			}
		}
		Time.timeScale = 1f;
		SceneManager.LoadScene("Main Menu");
		Object.Destroy(base.gameObject);
	}

	public void Exit()
	{
		Application.Quit();
	}
}
