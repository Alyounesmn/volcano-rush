using System.Collections;
using System.Collections.Generic;
using Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class Game_Loader : MonoBehaviour
{
	[Header("Scene Data")]
	[SerializeField]
	private SceneData sceneData;

	[Header("Player")]
	[SerializeField]
	private List<MenuPlayer> players = new List<MenuPlayer>();

	private List<Player> playersList = new List<Player>();

	[Header("GameMode")]
	[SerializeField]
	private GameMode gameMode;

	[Header("Loading Scene")]
	[SerializeField]
	private GameObject loadingScene;

	[SerializeField]
	private Image loadingBar;

	[Header("Quizes in Tiles")]
	[SerializeField]
	private List<GameObject> QuizesPrefabs;

	private void Awake()
	{
		Object.DontDestroyOnLoad(base.gameObject);
	}

	public void StartGame()
	{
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
		AsyncOperation asyncOperation = SceneManager.LoadSceneAsync("Game Scene");
		asyncOperation.allowSceneActivation = false;
		Object.DontDestroyOnLoad(loadingScene);
		loadingScene.SetActive(value: true);
		while (asyncOperation.progress < 0.9f)
		{
			float fillAmount = Mathf.Clamp01(asyncOperation.progress / 0.9f);
			loadingBar.fillAmount = fillAmount;
			yield return null;
		}
		loadingBar.fillAmount = 1f;
		Debug.Log("Press any key to continue...");
		yield return new WaitUntil(() => Input.anyKeyDown);
		asyncOperation.allowSceneActivation = true;
		yield return new WaitUntil(() => asyncOperation.isDone);
		Object.Destroy(loadingScene);
		SetScene();
	}

	private void SetScene()
	{
		bool active_abilities = gameMode != GameMode.Nightmare;
		bool flag = ((gameMode != GameMode.Classic) ? true : false);
		sceneData = Object.FindFirstObjectByType<SceneData>();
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
		int startHealth = ((players.Count == 2) ? 4 : 3);
		statsController.Create(startHealth);
		Game_logic game_logic = new GameObject("GameLogic").AddComponent<Game_logic>();
		game_logic.Initialize(StartTimer: gameMode switch
		{
			GameMode.Classic => 0f, 
			GameMode.Rush => 1800f, 
			GameMode.Nightmare => 900f, 
			_ => 0f, 
		}, players: playersList, StatsController: statsController, active_timer: flag, active_abilities: active_abilities, IntroGameObject: sceneData.IntroGameobject, LoseGameobject: sceneData.LoseGameobject);
		game_logic.LaunchGame();
	}

	private void InitializeTiles()
	{
		foreach (path path in sceneData.pathSystem.Paths)
		{
			foreach (tile tile in path.Tiles)
			{
				if (tile.isGameTile || tile.isSpecial)
				{
					if (tile.isGameTile)
					{
						tile.QuizPrefab = QuizesPrefabs[Random.Range(0, QuizesPrefabs.Count)];
					}
					Object.Instantiate(tile.QuizPrefab.GetComponent<Quiz>().TilePrefab, tile.transform.position, tile.transform.rotation).transform.SetParent(tile.transform);
				}
			}
		}
	}

	private void Shuffle<T>(List<T> list)
	{
		for (int i = 0; i < list.Count; i++)
		{
			int index = Random.Range(i, list.Count);
			T value = list[i];
			list[i] = list[index];
			list[index] = value;
		}
	}
}
