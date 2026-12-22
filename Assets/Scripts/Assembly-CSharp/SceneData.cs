using System.Collections.Generic;
using UnityEngine;

public class SceneData : MonoBehaviour
{
	[Header("Characters")]
	public GameObject Witch_Prefab;

	public GameObject Knight_Prefab;

	public GameObject Jester_Prefab;

	public GameObject Werewolf_Prefab;

	[Header("PathSystem")]
	public PathSystem pathSystem;

	[Header("Dice")]
	public List<Sprite> DiceList;

	public GameObject Dice_canvas_Prefab;

	public GameObject HelpCanvasPrefab;

	public GameObject PlayerIconPrefab;

	[Header("Game_logic")]
	public GameObject Round_canvas_Prefab;

	public GameObject WinPrefab;

	public GameObject DeathPrefab;

	[Header("StatsController")]
	public GameObject HeartPrefab;

	public GameObject PlayerStatsPrefab;

	public GameObject TimerPrefab;

	[Header("CameraHandler")]
	public GameObject CameraSystemPrefab;

	public Camera MainCamera;

	[Header("Junction_Handler")]
	public GameObject Button_Prefab;

	[Header("Player")]
	public GameObject Player_turn_Prefab;

	public GameObject JesteraAbility_Prefab;

	public GameObject Player_Prefab;

	[Header("Cinematics")]
	public GameObject IntroGameobject;

	public GameObject LoseGameobject;
}
