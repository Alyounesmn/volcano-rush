using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Splines;
using UnityEngine.UI;

public class Player : MonoBehaviour
{
	[Header("Player information")]
	public string Name;

	public int Health;

	public long Elo;

	[Header("Player UI")]
	private TextMeshProUGUI Playername;

	private TextMeshProUGUI Remaining_turns;

	[SerializeField]
	private TextMeshProUGUI EffectText;

	public Sprite Icon;

	public Sprite AbilityIcon;

	public Sprite GrayedAbilityIcon;

	[SerializeField]
	private GameObject player_turn_Prefab;

	private GameObject player_turn;

	[Header("Turn scripts")]
	public Camera_handler Camera;

	private Dice Dice;

	private Junction_handler Junction_Handler;

	[Header("Movement Attributes")]
	[SerializeField]
	private float moveSpeed = 10f;

	[SerializeField]
	private float movementLerp = 10f;

	[SerializeField]
	private float rotationLerp = 10f;

	private int remainingSteps;

	[Header("Knot Logic")]
	[SerializeField]
	private PathSystem pathSystem;

	public SplineKnotIndex currentKnot;

	public SplineKnotIndex nextKnot;

	[Header("Interpolation")]
	private float currentT;

	[Header("States")]
	private bool active_abilities = true;

	public bool inTile;

	private bool isPlayerTurn;

	private bool isMoving;

	private bool isDizzled;

	private bool helped;

	private bool isWaiting;

	private bool isWaitingJunction;

	public bool win;

	[Header("Animations/OST")]
	[HideInInspector]
	public Animations_Handler Animation_Handler;

	[Header("Ability")]
	public AbilityType abilityType;

	public int abilityMaxcooldown;

	public int abilityCooldown;

	private bool isActivated;

	[SerializeField]
	private GameObject JesterAbilityPrefab;

	[Header("Stats")]
	public StatsController StatsController;

	[Header("Events")]
	[HideInInspector]
	public UnityEvent End_turn = new UnityEvent();

	[HideInInspector]
	public UnityEvent End_Effect = new UnityEvent();

	[Header("Hacks")]
	private bool CreatorMod;

	public void Initialize(string Name, long Elo, GameObject player_turn_Prefab, PathSystem pathSystem, bool active_abilities, StatsController StatsController, GameObject JesterAbilityPrefab)
	{
		Health = 0;
		this.Name = Name;
		this.Elo = Elo;
		this.player_turn_Prefab = player_turn_Prefab;
		this.pathSystem = pathSystem;
		this.active_abilities = active_abilities;
		this.JesterAbilityPrefab = JesterAbilityPrefab;
		SetStatController(StatsController);
		Dice = GetComponent<Dice>();
		Junction_Handler = GetComponent<Junction_handler>();
		Animation_Handler = base.transform.Find("Character").GetComponent<Animations_Handler>();
		Icon = base.transform.Find("Character").GetComponent<Character>().Icon;
		AbilityIcon = base.transform.Find("Character").GetComponent<Character>().AbilityIcon;
		GrayedAbilityIcon = base.transform.Find("Character").GetComponent<Character>().GrayedAbilityIcon;
		Camera = GetComponent<Camera_handler>();
		Playername = base.transform.Find("Player_Canvas").Find("Playername").GetComponent<TextMeshProUGUI>();
		Remaining_turns = base.transform.Find("Player_Canvas").Find("Remaining_turns").GetComponent<TextMeshProUGUI>();
		Dice.End_rolling.AddListener(End_waiting);
		Dice.End_Help.AddListener(End_help);
		Junction_Handler.EndJunction.AddListener(End_waitingJunction);
		abilityType = base.transform.Find("Character").GetComponent<Character>().AbilityType;
		abilityMaxcooldown = base.transform.Find("Character").GetComponent<Character>().AbilityCooldown;
	}

	public void SetStatController(StatsController statsController)
	{
		StatsController = statsController;
		StatsController.AddPlayer(this);
	}

	private void Start()
	{
		Dice = GetComponent<Dice>();
		Junction_Handler = GetComponent<Junction_handler>();
		Animation_Handler = base.transform.Find("Character").GetComponent<Animations_Handler>();
		Icon = base.transform.Find("Character").GetComponent<Character>().Icon;
		AbilityIcon = base.transform.Find("Character").GetComponent<Character>().AbilityIcon;
		GrayedAbilityIcon = base.transform.Find("Character").GetComponent<Character>().GrayedAbilityIcon;
		Camera = GetComponent<Camera_handler>();
		Playername = base.transform.Find("Player_Canvas").Find("Playername").GetComponent<TextMeshProUGUI>();
		Remaining_turns = base.transform.Find("Player_Canvas").Find("Remaining_turns").GetComponent<TextMeshProUGUI>();
		Dice.End_rolling.AddListener(End_waiting);
		Dice.End_Help.AddListener(End_help);
		Junction_Handler.EndJunction.AddListener(End_waitingJunction);
		abilityType = base.transform.Find("Character").GetComponent<Character>().AbilityType;
		abilityMaxcooldown = base.transform.Find("Character").GetComponent<Character>().AbilityCooldown;
	}

	private void Update()
	{
		if (Input.GetKeyDown(KeyCode.F2) && !NetGame.Online)   // cheats would break online games
		{
			CreatorMod = !CreatorMod;
		}
		if (!inTile)
		{
			move();
		}
		if (isPlayerTurn)
		{
			if (Input.GetKeyDown(KeyCode.M) && !NetChat.Typing)
			{
				Camera.Switch_FreeLook_Camera();
			}
			if (Input.GetKeyDown(KeyCode.H) && CreatorMod)
			{
				StatsController.AddHeart(StatsController.Players.IndexOf(this));
			}
			if (Input.GetKeyDown(KeyCode.K) && CreatorMod)
			{
				StatsController.RemoveHeart(StatsController.Players.IndexOf(this));
			}
			if (Input.GetKeyDown(KeyCode.L) && CreatorMod)
			{
				SetDizzy(1);
			}
			if (Input.GetKeyDown(KeyCode.J) && CreatorMod)
			{
				InstantKill();
			}
			if (Input.GetKeyDown(KeyCode.U) && CreatorMod)
			{
				SetSpeedBuff(1);
			}
			if (Input.GetKeyDown(KeyCode.I) && CreatorMod)
			{
				HealthBuff(1);
			}
			if (Input.GetKeyDown(KeyCode.O) && CreatorMod)
			{
				ExtraStepsBuff(1);
			}
			if (Input.GetKeyDown(KeyCode.P) && CreatorMod)
			{
				RefreshCooldown();
			}
			if (Input.GetKeyDown(KeyCode.Y) && CreatorMod)
			{
				GoBackDebuff(1);
			}
			if (Input.GetKeyDown(KeyCode.T) && CreatorMod)
			{
				HealthDebuff(1);
			}
			if (Input.GetKeyDown(KeyCode.G) && CreatorMod)
			{
				Camera.Disactivate_Cameras();
				End_turn.Invoke();
			}
			if (Input.GetKeyDown(KeyCode.X) && CreatorMod)
			{
				ExtraStepsBuff(2);
			}
		}
	}

	public void Start_position(int i)
	{
		Playername.text = Name;
		Remaining_turns.enabled = false;
		abilityCooldown = abilityMaxcooldown;
		Camera.Set_Track(pathSystem.Paths[i].CameraTrack);
		currentKnot.Knot = 0;
		currentKnot.Spline = i;
		currentT = 0f;
		Spline spline = pathSystem.splineContainer.Splines[currentKnot.Spline];
		nextKnot = new SplineKnotIndex(currentKnot.Spline, (currentKnot.Knot + 1) % spline.Knots.Count());
		base.transform.position = pathSystem.splineContainer.EvaluatePosition(currentKnot.Spline, currentT);
		Animation_Handler.ChangeAnimationState(Animations.PLAYER_IDLE.ToString());
	}

	private IEnumerator DizzyMessage()
	{
		Camera.Set_Face_Camera();
		EffectText.text = Name + " is Dizzy";
		EffectText.color = Color.red;
		Notify(NotifyKind.Debuff, "Still Dizzy", Name + " is too dizzy to play this turn.", "icon_dizzy");
		yield return new WaitForSeconds(5f);
		EffectText.text = "";
		Camera.Disactivate_Cameras();
		End_turn.Invoke();
	}

	public void Start_turn()
	{
		if (!isDizzled)
		{
			isPlayerTurn = true;
			Camera.Set_Face_Camera();
			StartCoroutine(turn_sequence());
		}
		else
		{
			StartCoroutine(DizzyMessage());
		}
	}

	private IEnumerator turn_sequence()
	{
		player_turn = Object.Instantiate(player_turn_Prefab);
		player_turn.transform.Find("Playername_turn").gameObject.GetComponent<TextMeshProUGUI>().text = Name + "'s Turn";
		yield return new WaitForSeconds(2f);
		Object.Destroy(player_turn);
		turnDice();
		yield return new WaitUntil(() => !isWaiting);
		if (helped)
		{
			Camera.Disactivate_Cameras();
			End_turn.Invoke();
			yield break;
		}
		remainingSteps = Dice.Get_result();
		if (abilityType == AbilityType.JESTER_ABILITY && active_abilities && abilityCooldown == 0)
		{
			GameObject AbilityUI = Object.Instantiate(JesterAbilityPrefab);
			System.Action reRoll = () =>
			{
				isWaiting = false;
				abilityCooldown = abilityMaxcooldown + 1;
				StatsController.UpdateAbility(StatsController.Players.IndexOf(this), 1f - (float)abilityCooldown / (float)abilityMaxcooldown);
				isActivated = true;
			};
			AbilityUI.transform.Find("ReRoll Button").GetComponent<Button>().onClick.AddListener(() =>
			{
				if (NetGame.Online)
				{
					NetGame.Offer("jr");
					return;
				}
				reRoll();
			});
			AbilityUI.transform.Find("Move Button").GetComponent<Button>().onClick.AddListener(() =>
			{
				if (NetGame.Online)
				{
					NetGame.Offer("jm");
					return;
				}
				isWaiting = false;
			});
			if (NetGame.Online)
			{
				// Jester: re-roll ("jr") or move ("jm"), chosen by the player whose turn it is.
				NetGame.Open("jester", new[] { "jr", "jm" }, new[] { "jr", "jm" }, a =>
				{
					if (a.K == "jr")
					{
						reRoll();
					}
					else
					{
						isWaiting = false;
					}
				}, bot: () => NetGame.Offer(Random.Range(0, 2) == 0 ? "jr" : "jm"), botDelay: 2f, afk: 30f);
			}
			AbilityUI.transform.Find("Current Roll").GetComponent<TextMeshProUGUI>().text = "Current Roll : " + remainingSteps;
			isWaiting = true;
			yield return new WaitUntil(() => !isWaiting);
			Object.Destroy(AbilityUI);
			if (isActivated)
			{
				AudioScript.instance.PlaySFX("Jester");
				StartCoroutine(EffectTextCorroutine("Second Chance!", Color.blue));
				Notify(NotifyKind.Power, "Second Chance!", Name + " juggles with fate: the dice roll again!", "icon_jester");
				Animation_Handler.ChangeAnimationState(Animations.PLAYER_ABILITY.ToString());
				yield return new WaitForSeconds(Animation_Handler.GetAnimationLength(Animations.PLAYER_ABILITY.ToString()));
				Animation_Handler.ChangeAnimationState(Animations.PLAYER_IDLE.ToString());
				turnDice();
				yield return new WaitUntil(() => !isWaiting);
				if (helped)
				{
					Camera.Disactivate_Cameras();
					End_turn.Invoke();
					yield break;
				}
				remainingSteps = Dice.Get_result();
				isActivated = false;
			}
		}
		Remaining_turns.enabled = true;
		Remaining_turns.text = remainingSteps.ToString();
		Camera.Set_Follow_Camera();
		yield return moveInpath();
		if (win)
		{
			Camera.Set_Face_Camera();
			Animation_Handler.ChangeAnimationState(Animations.PLAYER_WIN.ToString());
			yield return new WaitForSeconds(Animation_Handler.GetAnimationLength(Animations.PLAYER_WIN.ToString()));
			End_turn.Invoke();
			yield break;
		}
		if (Health <= 0)
		{
			Camera.Set_Face_Camera();
			Animation_Handler.ChangeAnimationState(Animations.PLAYER_DEATH.ToString());
			yield return new WaitForSeconds(Animation_Handler.GetAnimationLength(Animations.PLAYER_DEATH.ToString()));
			End_turn.Invoke();
			yield break;
		}
		if (abilityType == AbilityType.WEREWOLF_ABILITY && abilityCooldown == 0 && NetGame.Range(0, 5) == 0)
		{
			AudioScript.instance.PlaySFX("Werewolf");
			StartCoroutine(EffectTextCorroutine("Wild Sprint!", Color.blue));
			Animation_Handler.ChangeAnimationState(Animations.PLAYER_ABILITY.ToString());
			yield return new WaitForSeconds(Animation_Handler.GetAnimationLength(Animations.PLAYER_ABILITY.ToString()));
			Animation_Handler.ChangeAnimationState(Animations.PLAYER_IDLE.ToString());
			abilityCooldown = abilityMaxcooldown;
			StatsController.UpdateAbility(StatsController.Players.IndexOf(this), 1f - (float)abilityCooldown / (float)abilityMaxcooldown);
			remainingSteps = NetGame.Range(1, 4);
			Notify(NotifyKind.Power, "Wild Sprint!", Name + " howls at the moon and dashes " + remainingSteps + (remainingSteps == 1 ? " more tile!" : " more tiles!"), "icon_werewolf");
			yield return moveInpath();
		}
		Animation_Handler.ChangeAnimationState(Animations.PLAYER_IDLE.ToString());
		yield return new WaitForSeconds(2f);
		Remaining_turns.enabled = false;
		// Tiles without a quiz (plain path tiles) used to crash the turn (null prefab) and freeze the game.
		GameObject quizSource = pathSystem.Paths[currentKnot.Spline].Tiles[currentKnot.Knot].QuizPrefab;
		// v3: the challenge director may turn a puzzle tile into a quiz (puzzles stay occasional and fair).
		quizSource = ChallengeDirector.Resolve(StatsController.Players.IndexOf(this), Name, quizSource);
		if (quizSource != null)
		{
			isWaiting = true;
			GameObject QuizPrefab = Object.Instantiate(quizSource);
			QuizPrefab.GetComponent<Quiz>().player = this;
			QuizPrefab.GetComponent<Quiz>().EndQuiz.AddListener(End_waiting);
			QuizPrefab.GetComponent<Quiz>().StartQuiz();
			yield return new WaitUntil(() => !isWaiting);
			Object.Destroy(QuizPrefab);
		}
		if (abilityCooldown > 0)
		{
			abilityCooldown--;
		}
		isPlayerTurn = false;
		yield return new WaitForSeconds(3f);
		End_turn.Invoke();
	}

	private void turnDice()
	{
		isWaiting = true;
		helped = false;
		Dice.SetStatController(StatsController);
		Dice.Start_rolling(this, active_abilities);
	}

	private IEnumerator moveInpath()
	{
		while (remainingSteps != 0)
		{
			if (pathSystem.Paths[currentKnot.Spline].Tiles[currentKnot.Knot].isJunction)
			{
				yield return new WaitUntil(() => !isMoving);
				Camera.Set_Junction_Camera();
				pathSystem.splineContainer.KnotLinkCollection.TryGetKnotLinks(currentKnot, out var LinKnots);
				isWaitingJunction = true;
				Junction_Handler.StartJunction(pathSystem.Paths[LinKnots[0].Spline].Tiles[LinKnots[0].Knot + 1], pathSystem.Paths[LinKnots[1].Spline].Tiles[LinKnots[1].Knot + 1]);
				yield return new WaitUntil(() => !isWaitingJunction);
				Camera.Set_Follow_Camera();
				switch (Junction_Handler.get_choice())
				{
				case 0:
					currentKnot = LinKnots[0];
					break;
				case 1:
					currentKnot = LinKnots[1];
					break;
				}
				LinKnots = null;
			}
			isMoving = true;
			inTile = false;
			AudioScript.instance.PlaySFXLoop("Move");
			StartCoroutine(GoNext());
			yield return new WaitUntil(() => !isMoving);
			if (pathSystem.Paths[currentKnot.Spline].Tiles[currentKnot.Knot].isEnd)
			{
				StartCoroutine(EffectTextCorroutine("You Win", Color.green));
				Notify(NotifyKind.Event, "Victory!", Name + " reached the top of the volcano!", "icon_trophy");
				win = true;
				break;
			}
			if (pathSystem.Paths[currentKnot.Spline].Tiles[currentKnot.Knot].isSideQuest)
			{
				Animation_Handler.ChangeAnimationState(Animations.PLAYER_IDLE.ToString());
				GameObject sideQuest = pathSystem.Paths[currentKnot.Spline].Tiles[currentKnot.Knot].QuizPrefab;
				if (sideQuest != null)
				{
					isWaiting = true;
					GameObject QuizPrefab = Object.Instantiate(sideQuest);
					QuizPrefab.GetComponent<Quiz>().player = this;
					QuizPrefab.GetComponent<Quiz>().EndQuiz.AddListener(End_waiting);
					QuizPrefab.GetComponent<Quiz>().StartQuiz();
					yield return new WaitUntil(() => !isWaiting);
					Object.Destroy(QuizPrefab);
				}
			}
			if (Health <= 0)
			{
				break;
			}
			if (pathSystem.Paths[currentKnot.Spline].Tiles[currentKnot.Knot].isJunction)
			{
				Animation_Handler.ChangeAnimationState(Animations.PLAYER_IDLE.ToString());
			}
			if (pathSystem.Paths[currentKnot.Spline].Tiles[currentKnot.Knot].isGameTile)
			{
				remainingSteps--;
				Remaining_turns.text = remainingSteps.ToString();
			}
		}
	}

	private void move()
	{
		float t = Mathf.Pow(0.5f, movementLerp);
		Vector3 a = pathSystem.splineContainer.EvaluatePosition(currentKnot.Spline, currentT);
		base.transform.position = Vector3.Lerp(a, base.transform.position, t);
		pathSystem.splineContainer.Splines[currentKnot.Spline].Evaluate(currentT, out var _, out var tangent, out var _);
		Vector3 forward = pathSystem.splineContainer.transform.TransformDirection(tangent);
		if (forward.sqrMagnitude > 0.0001f)
		{
			base.transform.rotation = Quaternion.Lerp(base.transform.rotation, Quaternion.LookRotation(forward, Vector3.up), rotationLerp);
		}
		base.transform.rotation = Quaternion.Euler(0f, base.transform.rotation.eulerAngles.y, 0f);
	}

	private IEnumerator GoNext()
	{
		pathSystem.Paths[currentKnot.Spline].Tiles[currentKnot.Knot].RemovePlayer(base.gameObject);
		Animation_Handler.ChangeAnimationState(pathSystem.Paths[currentKnot.Spline].Tiles[currentKnot.Knot].movementType.ToString());
		Spline spline = pathSystem.splineContainer.Splines[currentKnot.Spline];
		nextKnot = new SplineKnotIndex(currentKnot.Spline, (currentKnot.Knot + 1) % spline.Knots.Count());
		SplineKnotIndex nextTile = ((!pathSystem.splineContainer.KnotLinkCollection.TryGetKnotLinks(nextKnot, out var linkedKnots) || pathSystem.Paths[nextKnot.Spline].Tiles[nextKnot.Knot].isJunction || !SplineEnd(nextKnot)) ? nextKnot : GetMain(linkedKnots));
		pathSystem.Paths[nextTile.Spline].Tiles[nextTile.Knot].AddPlayer(base.gameObject, remainingSteps);
		currentT = spline.ConvertIndexUnit(currentKnot.Knot, PathIndexUnit.Knot, PathIndexUnit.Normalized);
		float nextT = ((nextKnot.Knot != 0 || !spline.Closed) ? spline.ConvertIndexUnit(nextKnot.Knot, PathIndexUnit.Knot, PathIndexUnit.Normalized) : 1f);
		while (currentT != nextT)
		{
			currentT = Mathf.MoveTowards(currentT, nextT, AdjustedMovementSpeed(spline) * Time.deltaTime);
			yield return null;
		}
		nextKnot = nextTile;
		currentKnot = nextKnot;
		Camera.Set_Track(pathSystem.Paths[nextKnot.Spline].CameraTrack);
		isMoving = false;
		if (pathSystem.Paths[currentKnot.Spline].Tiles[currentKnot.Knot].isGameTile)
		{
			inTile = true;
		}
	}

	private void End_waiting()
	{
		isWaiting = false;
	}

	private void End_waitingJunction()
	{
		isWaitingJunction = false;
	}

	private void End_help()
	{
		isWaiting = false;
		helped = true;
	}

	private float AdjustedMovementSpeed(Spline spline)
	{
		float length = spline.GetLength();
		return moveSpeed / length;
	}

	private SplineKnotIndex GetMain(IReadOnlyList<SplineKnotIndex> List)
	{
		foreach (SplineKnotIndex item in List)
		{
			Spline spline = pathSystem.splineContainer.Splines[item.Spline];
			if (item.Knot != spline.Knots.Count() - 1)
			{
				return item;
			}
		}
		return default;
	}

	private bool SplineEnd(SplineKnotIndex knot)
	{
		Spline spline = pathSystem.splineContainer.Splines[knot.Spline];
		if (knot.Knot == spline.Knots.Count() - 1)
		{
			return true;
		}
		return false;
	}

	// v3: name of this character's ability, for the notifications.
	public string AbilityName
	{
		get
		{
			switch (abilityType)
			{
			case AbilityType.KNIGHT_ABILITY:
				return "Iron Guard";
			case AbilityType.WITCH_ABILITY:
				return "Mysterious Spell";
			case AbilityType.JESTER_ABILITY:
				return "Second Chance";
			case AbilityType.WEREWOLF_ABILITY:
				return "Wild Sprint";
			default:
				return "ability";
			}
		}
	}

	private void Notify(NotifyKind kind, string title, string text, string icon)
	{
		GameNotify.Show(kind, title, text, GameNotify.PortraitOf(this), icon);
	}

	private void NotifyIronGuard(string what)
	{
		Notify(NotifyKind.Power, "Iron Guard!", Name + "'s shield " + what, "icon_shield");
	}

	private IEnumerator EffectTextCorroutine(string text, Color color)
	{
		EffectText.text = text;
		EffectText.color = color;
		yield return new WaitForSeconds(2f);
		EffectText.text = "";
	}

	public void SetSpeedBuff(int Roundsnb)
	{
		moveSpeed *= 2f;
		AudioScript.instance.PlaySFX("Buff");
		StartCoroutine(EffectTextCorroutine("Swift Feet", Color.green));
		Notify(NotifyKind.Buff, "Swift Feet", Name + " moves twice as fast" + (Roundsnb > 0 ? " for " + Roundsnb + " turns." : "."), "icon_speed");
		Animation_Handler.ChangeAnimationState(Animations.PLAYER_BUFF.ToString());
		End_Effect.Invoke();
		if (Roundsnb != 0)
		{
			StartCoroutine(SpeedBuff(Roundsnb));
		}
	}

	private IEnumerator SpeedBuff(int Roundsnb)
	{
		End_turn.AddListener(DecrementRounds);
		yield return new WaitUntil(() => Roundsnb == 0);
		moveSpeed /= 2f;
		End_turn.RemoveListener(DecrementRounds);
		void DecrementRounds()
		{
			Roundsnb--;
		}
	}

	public void HealthBuff(int nb)
	{
		HealthBuff(nb, null);
	}

	// why: optional sentence for the notification (for example "Puzzle solved!").
	public void HealthBuff(int nb, string why)
	{
		Notify(NotifyKind.Buff, nb > 1 ? "Extra Hearts" : "Extra Heart", (why != null ? why + " " : "") + Name + " gains " + (nb > 1 ? nb + " hearts." : "a heart."), "icon_heart_plus");
		string effect = "+" + nb + (nb > 1 ? " Hearts" : " Heart");
		while (nb > 0)
		{
			StatsController.AddHeart(StatsController.Players.IndexOf(this));
			nb--;
		}
		AudioScript.instance.PlaySFX("Buff");
		StartCoroutine(EffectTextCorroutine(effect, Color.green));
		Animation_Handler.ChangeAnimationState(Animations.PLAYER_BUFF.ToString());
		End_Effect.Invoke();
	}

	public void ExtraStepsBuff(int nb)
	{
		remainingSteps += nb;
		AudioScript.instance.PlaySFX("Buff");
		StartCoroutine(EffectTextCorroutine("Tailwind", Color.green));
		Notify(NotifyKind.Buff, "Tailwind", "A magic wind pushes " + Name + " " + nb + " tiles forward.", "icon_steps");
		StartCoroutine(ExtraStepsBuffCoroutine(nb));
	}

	private IEnumerator ExtraStepsBuffCoroutine(int nb)
	{
		remainingSteps = nb;
		yield return moveInpath();
		Animation_Handler.ChangeAnimationState(Animations.PLAYER_IDLE.ToString());
		End_Effect.Invoke();
	}

	public void RefreshCooldown()
	{
		abilityCooldown = 0;
		StartCoroutine(EffectTextCorroutine("Power Restored", Color.green));
		Notify(NotifyKind.Buff, "Power Restored", Name + "'s " + AbilityName + " is ready to use again.", "icon_refresh");
		StatsController.UpdateAbility(StatsController.Players.IndexOf(this), 1f - (float)abilityCooldown / (float)abilityMaxcooldown);
		AudioScript.instance.PlaySFX("Buff");
		Animation_Handler.ChangeAnimationState(Animations.PLAYER_BUFF.ToString());
		End_Effect.Invoke();
	}

	public void HealthDebuff(int nb)
	{
		HealthDebuff(nb, null);
	}

	// why: optional sentence for the notification (for example "Fewer than 2 right answers!").
	public void HealthDebuff(int nb, string why)
	{
		if (abilityType == AbilityType.KNIGHT_ABILITY && abilityCooldown == 0 && NetGame.Range(0, 3) == 0)
		{
			AudioScript.instance.PlaySFX("Knight");
			StartCoroutine(EffectTextCorroutine("Iron Guard!", Color.blue));
			NotifyIronGuard("blocks the blow: no heart lost!");
			abilityCooldown = abilityMaxcooldown;
			StatsController.UpdateAbility(StatsController.Players.IndexOf(this), 1f - (float)abilityCooldown / (float)abilityMaxcooldown);
			StartCoroutine(Animate(Animations.PLAYER_ABILITY.ToString(), Animations.PLAYER_IDLE.ToString()));
		}
		else
		{
			while (nb > 0)
			{
				StatsController.RemoveHeart(StatsController.Players.IndexOf(this));
				nb--;
			}
			AudioScript.instance.PlaySFX("Debuff");
			StartCoroutine(EffectTextCorroutine("-" + nb + " Heart", Color.red));
			Notify(NotifyKind.Debuff, Health > 0 ? "Heart Lost" : "Out of Hearts!", (why != null ? why + " " : "") + Name + (Health > 0 ? " loses " + (nb > 1 ? nb + " hearts." : "a heart.") : " has no heart left!"), "icon_heart_broken");
			if (Health > 0)
			{
				StartCoroutine(Animate(Animations.PLAYER_DEBUFF.ToString(), Animations.PLAYER_IDLE.ToString()));
			}
			else
			{
				StartCoroutine(Animate(Animations.PLAYER_DEATH.ToString(), Animations.PLAYER_IDLE.ToString()));
			}
		}
		End_Effect.Invoke();
	}

	public void GoBackDebuff(int nb)
	{
		if (abilityType == AbilityType.KNIGHT_ABILITY && abilityCooldown == 0 && NetGame.Range(0, 3) == 0)
		{
			AudioScript.instance.PlaySFX("Knight");
			StartCoroutine(EffectTextCorroutine("Iron Guard!", Color.blue));
			NotifyIronGuard("holds firm: no step back!");
			abilityCooldown = abilityMaxcooldown;
			StatsController.UpdateAbility(StatsController.Players.IndexOf(this), 1f - (float)abilityCooldown / (float)abilityMaxcooldown);
			Animation_Handler.ChangeAnimationState(Animations.PLAYER_ABILITY.ToString());
			End_Effect.Invoke();
		}
		else
		{
			AudioScript.instance.PlaySFX("Debuff");
			StartCoroutine(EffectTextCorroutine("Rockslide!", Color.red));
			Notify(NotifyKind.Debuff, "Rockslide!", "Falling rocks push " + Name + " " + nb + " tiles back.", "icon_back");
			StartCoroutine(GobackCorroutine(nb));
		}
	}

	private IEnumerator GobackCorroutine(int nb)
	{
		Spline spline = pathSystem.splineContainer.Splines[currentKnot.Spline];
		int knot = currentKnot.Knot;
		int num = nb;
		int targetKnot = knot;
		while (targetKnot > 0 && num > 0)
		{
			targetKnot--;
			if (pathSystem.Paths[currentKnot.Spline].Tiles[targetKnot].isGameTile)
			{
				num--;
			}
		}
		float num2 = spline.ConvertIndexUnit(knot, PathIndexUnit.Knot, PathIndexUnit.Normalized);
		float endT = spline.ConvertIndexUnit(targetKnot, PathIndexUnit.Knot, PathIndexUnit.Normalized);
		float t = num2;
		while (t > endT)
		{
			t = Mathf.MoveTowards(t, endT, AdjustedMovementSpeed(spline) * Time.deltaTime);
			base.transform.position = pathSystem.splineContainer.EvaluatePosition(currentKnot.Spline, t);
			yield return null;
		}
		currentKnot.Knot = targetKnot;
		currentT = endT;
		pathSystem.Paths[currentKnot.Spline].Tiles[currentKnot.Knot].AddPlayer(base.gameObject, remainingSteps);
		End_Effect.Invoke();
	}

	public void SetDizzy(int Roundsnb)
	{
		if (abilityType == AbilityType.KNIGHT_ABILITY && abilityCooldown == 0 && NetGame.Range(0, 3) == 0)
		{
			abilityCooldown = abilityMaxcooldown;
			StatsController.UpdateAbility(StatsController.Players.IndexOf(this), 1f - (float)abilityCooldown / (float)abilityMaxcooldown);
			StartCoroutine(EffectTextCorroutine("Iron Guard!", Color.blue));
			NotifyIronGuard("protects against the dizzy spell!");
			AudioScript.instance.PlaySFX("Knight");
			Animation_Handler.ChangeAnimationState(Animations.PLAYER_ABILITY.ToString());
		}
		else
		{
			isDizzled = true;
			AudioScript.instance.PlaySFX("Debuff");
			StartCoroutine(EffectTextCorroutine("Dizzy", Color.red));
			Notify(NotifyKind.Debuff, "Dizzy!", Name + "'s head is spinning: " + (Roundsnb > 1 ? "the next " + Roundsnb + " turns are lost." : "the next turn is lost."), "icon_dizzy");
			Animation_Handler.ChangeAnimationState(Animations.PLAYER_DIZZY.ToString());
			StartCoroutine(Dizzle(Roundsnb));
		}
		End_Effect.Invoke();
	}

	public void InstantKill()
	{
		if (abilityType == AbilityType.KNIGHT_ABILITY && abilityCooldown == 0 && NetGame.Range(0, 3) == 0)
		{
			abilityCooldown = abilityMaxcooldown;
			StatsController.UpdateAbility(StatsController.Players.IndexOf(this), 1f - (float)abilityCooldown / (float)abilityMaxcooldown);
			AudioScript.instance.PlaySFX("Knight");
			StartCoroutine(EffectTextCorroutine("Iron Guard!", Color.blue));
			NotifyIronGuard("saves the day: the lava trap is avoided!");
			Animation_Handler.ChangeAnimationState(Animations.PLAYER_ABILITY.ToString());
			return;
		}
		while (Health > 0)
		{
			StatsController.RemoveHeart(StatsController.Players.IndexOf(this));
		}
		AudioScript.instance.PlaySFX("Debuff");
		StartCoroutine(EffectTextCorroutine("Lava Trap!", Color.red));
		Notify(NotifyKind.Debuff, "Lava Trap!", Name + " falls into the lava and loses every heart!", "icon_skull");
		Animation_Handler.ChangeAnimationState(Animations.PLAYER_DEATH.ToString());
		End_Effect.Invoke();
	}

	private IEnumerator Dizzle(int Roundsnb)
	{
		End_turn.AddListener(() =>
		{
			Roundsnb--;
		});
		yield return new WaitUntil(() => Roundsnb == 0);
		Animation_Handler.ChangeAnimationState(Animations.PLAYER_IDLE.ToString());
		isDizzled = false;
	}

	private IEnumerator Animate(string firstAnimation, string secondAnimation)
	{
		Animation_Handler.ChangeAnimationState(firstAnimation);
		yield return new WaitForSeconds(Animation_Handler.GetAnimationLength(firstAnimation));
		if (secondAnimation != "")
		{
			Animation_Handler.ChangeAnimationState(secondAnimation);
		}
		isWaiting = false;
	}

	// Online games: puts the player on a tile (used when the end-of-turn check finds a difference).
	public void NetTeleport(int spline, int knot)
	{
		Spline s = pathSystem.splineContainer.Splines[spline];
		currentKnot = new SplineKnotIndex(spline, knot);
		nextKnot = currentKnot;
		currentT = s.ConvertIndexUnit(knot, PathIndexUnit.Knot, PathIndexUnit.Normalized);
		base.transform.position = pathSystem.splineContainer.EvaluatePosition(spline, currentT);
		Camera.Set_Track(pathSystem.Paths[spline].CameraTrack);
	}

	public void DestroyPlayer()
	{
		Dice.DestroyDice();
	}
}
