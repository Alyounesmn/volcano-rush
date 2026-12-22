using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public class Game_logic : MonoBehaviour
{
	[Header("Game Modes")]
	[SerializeField]
	private float Timer;

	[SerializeField]
	private bool active_timer;

	[SerializeField]
	private bool active_abilities;

	[SerializeField]
	private List<Player> players = new List<Player>();

	[SerializeField]
	private int Turn;

	[SerializeField]
	private StatsController StatsController;

	[Header("Animation")]
	[SerializeField]
	private GameObject IntroGameObject;

	[SerializeField]
	private GameObject LoseGameObject;

	[Header("Options")]
	private GameObject Options;

	[SerializeField]
	private float round_wait = 1f;

	[HideInInspector]
	public UnityEvent EndGame = new UnityEvent();

	private bool in_turn;

	// The end of the game (victory or defeat) happens only once: the timer, the hearts and the Exit button
	// can all ask for it, sometimes in the same frame.
	private bool gameEnded;

	public void Initialize(List<Player> players, StatsController StatsController, bool active_timer, bool active_abilities, float StartTimer, GameObject IntroGameObject, GameObject LoseGameobject)
	{
		this.players = players;
		this.StatsController = StatsController;
		this.active_timer = active_timer;
		this.active_abilities = active_abilities;
		Timer = StartTimer;
		this.IntroGameObject = IntroGameObject;
		LoseGameObject = LoseGameobject;
		foreach (Player player in players)
		{
			player.End_turn.AddListener(End_turn);
		}
	}

	private bool showSkipHint;

	// Small hint at the bottom of the screen while the intro plays.
	private void OnGUI()
	{
		if (!showSkipHint)
		{
			return;
		}
		GUIStyle style = new GUIStyle(GUI.skin.label)
		{
			fontSize = Mathf.Max(14, Screen.height / 45),
			alignment = TextAnchor.MiddleCenter
		};
		style.normal.textColor = new Color(1f, 1f, 1f, 0.85f);
		GUI.Label(new Rect(0f, Screen.height * 0.9f, Screen.width, Screen.height * 0.06f), "Press SPACE to skip", style);
	}

	public void LaunchGame()
	{
		Options = GameObject.FindWithTag("Options");
		if (Options != null)
		{
			Options.transform.Find("Options menu").Find("Settings Panel").transform.Find("Exit").gameObject.GetComponent<Button>().onClick.AddListener(() =>
			{
				if (NetGame.Online)
				{
					// Online: "Exit" only makes this player leave; the others continue.
					NetSession.I?.Leave();
					return;
				}
				EndOfGame(victory: false, EndCinematic.Reason.Exit);
			});
		}
		else
		{
			Debug.Log("No options found");
		}
		StartCoroutine(Start_animation());
	}

	private IEnumerator Round_sequence()
	{
		foreach (Player player in players)
		{
			if (players != null)
			{
				if (NetGame.Online)
				{
					// Online: the turn starts when its owner says so (or is skipped by the host if he is away).
					NetGame.Wait begin = NetGame.BeginTurn(players.IndexOf(player));
					yield return begin;
					if (begin.Skipped)
					{
						Turn++;
						if (Turn >= players.Count)
						{
							Turn = 0;
						}
						yield return new WaitForSeconds(1f);
						continue;
					}
				}
				in_turn = true;
				StatsController.Show(players.IndexOf(player));
				player.Start_turn();
				yield return new WaitUntil(() => !in_turn);
				if (NetGame.Online)
				{
					// Online: end-of-turn check (hearts, Elo, positions are the same everywhere).
					yield return NetGame.EndTurn();
				}
				StatsController.UpdateAbility(players.IndexOf(player), 1f - (float)player.abilityCooldown / (float)player.abilityMaxcooldown);
				if (player.Health <= 0)
				{
					EndOfGame(victory: false, EndCinematic.Reason.Hearts);
					yield break;
				}
				if (player.win)
				{
					EndOfGame(victory: true, EndCinematic.Reason.Summit);
					yield break;
				}
				Turn++;
				if (Turn >= players.Count)
				{
					Turn = 0;
				}
			}
		}
		yield return new WaitForSeconds(round_wait);
		StartCoroutine(Round_sequence());
	}

	private IEnumerator Start_animation()
	{
		Debug.Log("Start animation");
		IntroGameObject.SetActive(value: true);
		// Intro fly-over: 12 s, can be skipped with Space / Enter / Escape (after the first second).
		showSkipHint = true;
		float introTime = 0f;
		while (introTime < 12f)
		{
			if (NetGame.CatchingUp || (introTime > 1f && (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Escape))))
			{
				break;
			}
			introTime += Time.deltaTime;
			yield return null;
		}
		showSkipHint = false;
		IntroGameObject.SetActive(value: false);
		yield return new WaitForSeconds(0.5f);
		StartCoroutine(Timer_handler());
		foreach (Player player in players)
		{
			player.End_turn.AddListener(End_turn);
		}
		StartCoroutine(Round_sequence());
	}

	private IEnumerator Timer_handler()
	{
		yield return new WaitUntil(() => active_timer);
		if (Timer > 0f)
		{
			Timer -= Time.deltaTime;
			StatsController.UpdateTimer(Timer);
			StartCoroutine(Timer_handler());
		}
		else if (NetGame.Online)
		{
			// Online: the end of the timer is decided through the server (same moment for everybody).
			NetGame.RequestGameOver();
			yield return new WaitForSeconds(2f);
			StartCoroutine(Timer_handler());   // asks again until the server answers
		}
		else
		{
			EndOfGame(victory: false, EndCinematic.Reason.Timer);
		}
	}

	private void End_turn()
	{
		in_turn = false;
	}

	// Online: the Rush / Nightmare timer is over (decided by the server, same point for everybody).
	public void DeathSceneTry()
	{
		EndOfGame(victory: false, EndCinematic.Reason.Timer);
	}

	// The game is over. The result and the Elo change are the same as before (+30 each for a victory,
	// -30 each for a defeat); then the end cinematic plays (victory or defeat), shows the results and
	// calls EndGame (GameManager.End: profiles saved, back to the menu) when the players continue.
	private void EndOfGame(bool victory, EndCinematic.Reason reason)
	{
		if (gameEnded)
		{
			Debug.Log("Game_logic: end of game already started, " + reason + " ignored");
			return;
		}
		gameEnded = true;
		int focus = Mathf.Clamp(Turn, 0, Mathf.Max(0, players.Count - 1));
		if (victory)
		{
			int w = players.FindIndex((Player p) => p != null && p.win);
			focus = w >= 0 ? w : focus;
		}
		else if (reason == EndCinematic.Reason.Hearts)
		{
			int d = players.FindIndex((Player p) => p != null && p.Health <= 0);
			focus = d >= 0 ? d : focus;
		}
		long[] eloStart = new long[players.Count];
		for (int i = 0; i < players.Count; i++)
		{
			eloStart[i] = players[i] != null ? players[i].Elo : 0L;
		}
		foreach (Player player in players)
		{
			if (player != null)
			{
				player.Elo += victory ? 30L : -30L;
			}
		}
		Debug.Log($"Game_logic: game over, {(victory ? "VICTORY" : "DEFEAT")} ({reason}), focus {focus}");
		Debug.Log("ChallengeDirector: " + ChallengeDirector.Summary());
		showSkipHint = false;
		if (focus < players.Count && players[focus] != null)
		{
			players[focus].StopAllCoroutines();
		}
		if (Turn < players.Count && players[Turn] != null)
		{
			players[Turn].StopAllCoroutines();
		}
		IntroGameObject.SetActive(value: false);
		Object.Destroy(Options);
		if (StatsController != null)
		{
			StatsController.DestroyStats();
			Object.Destroy(StatsController.gameObject);
		}
		AudioScript.instance?.PauseMusic();
		// Online: the result is the same on every computer; this one saves its profile and leaves the room
		// now, so the cinematic (and its Skip button) is only local and nobody waits for anybody.
		FindAnyObjectByType<GameManager>(FindObjectsInactive.Include)?.FinishOnline();
		StopAllCoroutines();
		EndCinematic.Begin(victory ? EndCinematic.Outcome.Victory : EndCinematic.Outcome.Defeat, reason, players, focus, eloStart, () => EndGame.Invoke());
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
