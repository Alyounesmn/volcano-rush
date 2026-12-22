using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Volcano Rush - decides which challenge starts when a player stops on a tile.
//
// v3 (puzzles stay occasional and fair):
//  * never more than 2 puzzles per player and per game;
//  * no new puzzle for a player who had one during his last 4 stops;
//  * a second puzzle is less likely (50 %), and even less (25 %) while another player has had none.
//
// v4 (every player plays at least 2 side quests per game):
// Before, the side quests only came from the map: the fixed maze, potion and cave tiles, and about
// 6 % of the quiz tiles turned into puzzles. With about 15 stops per player, many players finished a
// game with 0 or 1 side quest.
// Now the director follows each player:
//  * side quests counted per player: puzzle, maze, potions, cave and the 3 new quests
//    (Lava Timing, Rune Memory, Lightning Quiz - see SideQuestKit.cs);
//  * while a player has fewer than 2, a quiz tile may become a side quest: never before his 2nd stop,
//    never less than 3 stops after his previous side quest, 30 % chance per stop, and for sure at his
//    4th stop (1st quest) and 8th stop (2nd quest) at the latest - so they come at different moments
//    (at the deadline a bonus or trap tile can also become the side quest, so nobody is forgotten);
//  * the quest given is the one this player has played the least (then the least played in the game),
//    so a player does not get the same quest twice in a row;
//  * a refused puzzle becomes one of the new quests (or a quiz if the player just had a side quest).
// If the game ends before (very short game), nothing is forced: the end of the game is never delayed.
//
// Online: every computer runs this at the same moment with the same data and the shared random
// generator (NetGame.Range), so all of them make the same decision.
public static class ChallengeDirector
{
	public const int MaxPuzzlesPerPlayer = 2;

	public const int CooldownStops = 4;

	public const int MinSideQuests = 2;

	public const int MinGap = 3;

	public const int EarliestStop = 2;

	public const int ChancePercent = 30;

	private static readonly int[] Deadline = { 4, 8 };

	// A player who has made this many stops has always had his 2 side quests.
	public const int GuaranteeStops = 8;

	private static List<GameObject> quizPrefabs = new List<GameObject>();

	private static GameObject puzzlePrefab;

	private static readonly List<GameObject> runtimeQuests = new List<GameObject>();

	private static GameObject templatesRoot;

	private static readonly Dictionary<int, int> puzzles = new Dictionary<int, int>();

	private static readonly Dictionary<int, int> stops = new Dictionary<int, int>();

	private static readonly Dictionary<int, int> lastPuzzleStop = new Dictionary<int, int>();

	private static readonly Dictionary<int, int> sideQuests = new Dictionary<int, int>();

	private static readonly Dictionary<int, int> lastSideStop = new Dictionary<int, int>();

	private static readonly Dictionary<int, List<string>> history = new Dictionary<int, List<string>>();

	private static readonly Dictionary<string, int> usage = new Dictionary<string, int>();

	private static int playerCount;

	public static int PuzzlesStarted { get; private set; }

	public static int PuzzlesReplaced { get; private set; }

	public static int Forced { get; private set; }

	public static bool Quiet;   // tests: no log line and no notification per decision

	public static void Reset(List<GameObject> normalQuizzes, int players, GameObject puzzle = null)
	{
		quizPrefabs = normalQuizzes ?? new List<GameObject>();
		if (puzzle != null)
		{
			puzzlePrefab = puzzle;
		}
		playerCount = players;
		puzzles.Clear();
		stops.Clear();
		lastPuzzleStop.Clear();
		sideQuests.Clear();
		lastSideStop.Clear();
		history.Clear();
		usage.Clear();
		PuzzlesStarted = 0;
		PuzzlesReplaced = 0;
		Forced = 0;
		MakeTemplates();
	}

	// The 3 new quests are made from code: one template each, under an inactive object
	// (Player.cs instantiates the template like any tile prefab).
	private static void MakeTemplates()
	{
		runtimeQuests.RemoveAll((GameObject g) => g == null);
		if (templatesRoot != null && runtimeQuests.Count == 3)
		{
			return;
		}
		templatesRoot = new GameObject("SideQuestTemplates");
		templatesRoot.SetActive(false);
		Object.DontDestroyOnLoad(templatesRoot);
		runtimeQuests.Clear();
		foreach (System.Type t in new[] { typeof(LavaTimingQuest), typeof(RuneMemoryQuest), typeof(LightningQuizQuest) })
		{
			GameObject go = new GameObject(t.Name);
			go.transform.SetParent(templatesRoot.transform, false);
			Quiz q = (Quiz)go.AddComponent(t);
			q.EndQuiz = new UnityEngine.Events.UnityEvent();
			runtimeQuests.Add(go);
		}
	}

	public static IReadOnlyList<GameObject> RuntimeTemplates
	{
		get
		{
			MakeTemplates();
			return runtimeQuests;
		}
	}

	public static int PuzzlesOf(int player)
	{
		return puzzles.TryGetValue(player, out int n) ? n : 0;
	}

	public static int SideQuestsOf(int player)
	{
		return sideQuests.TryGetValue(player, out int n) ? n : 0;
	}

	public static int StopsOf(int player)
	{
		return stops.TryGetValue(player, out int n) ? n : 0;
	}

	public static List<string> HistoryOf(int player)
	{
		return history.TryGetValue(player, out List<string> h) ? h : new List<string>();
	}

	public static string Summary()
	{
		List<string> parts = new List<string>();
		for (int i = 0; i < playerCount; i++)
		{
			parts.Add($"P{i + 1}: {SideQuestsOf(i)} side quests in {StopsOf(i)} stops [{string.Join(", ", HistoryOf(i))}]");
		}
		return string.Join(" | ", parts);
	}

	public static bool IsPuzzle(GameObject prefab)
	{
		return prefab != null && prefab.GetComponent<PuzzleMiniGame>() != null;
	}

	public static bool IsSideQuest(GameObject prefab)
	{
		return prefab != null && (prefab.GetComponent<PuzzleMiniGame>() != null || prefab.GetComponent<MazeMiniGame>() != null || prefab.GetComponent<PotionMiniGame>() != null || prefab.GetComponent<CaveScript>() != null || prefab.GetComponent<RuntimeSideQuest>() != null);
	}

	private static bool IsBonusOrTrap(GameObject prefab)
	{
		return prefab != null && (prefab.GetComponent<BuffTiles>() != null || prefab.GetComponent<DebuffTiles>() != null);
	}

	private static bool IsNormalQuiz(GameObject prefab)
	{
		return prefab != null && prefab.GetComponent<NormalQuiz>() != null;
	}

	public static string TypeName(GameObject prefab)
	{
		Quiz q = prefab != null ? prefab.GetComponent<Quiz>() : null;
		return q != null ? q.GetType().Name.Replace("MiniGame", "").Replace("Quest", "").Replace("Script", "") : "?";
	}

	private static void Log(string s)
	{
		if (!Quiet)
		{
			Debug.Log(s);
		}
	}

	// Called when a player stops on a tile. Returns the challenge to start there.
	public static GameObject Resolve(int player, string playerName, GameObject tilePrefab)
	{
		int stop = StopsOf(player) + 1;
		stops[player] = stop;
		GameObject result = tilePrefab;
		string reason = null;
		if (IsPuzzle(tilePrefab))
		{
			string refused = PuzzleRefusal(player, stop);
			if (refused != null && quizPrefabs.Count > 0)
			{
				PuzzlesReplaced++;
				if (SinceSideQuest(player, stop) >= MinGap && runtimeQuests.Count > 0)
				{
					result = Pick(player, stop, allowPuzzle: false);
					reason = "puzzle refused: " + refused;
				}
				else
				{
					result = quizPrefabs[NetGame.Range(0, quizPrefabs.Count)];
					Log($"ChallengeDirector: puzzle tile for {playerName} becomes a {result.name} quiz ({refused})");
					return result;
				}
			}
		}
		else if ((IsNormalQuiz(tilePrefab) || IsBonusOrTrap(tilePrefab)) && Due(player, stop, !IsNormalQuiz(tilePrefab), out string due))
		{
			result = Pick(player, stop, allowPuzzle: true);
			reason = due;
			Forced++;
		}
		if (IsSideQuest(result))
		{
			Count(player, stop, result);
			Log($"ChallengeDirector: side quest #{SideQuestsOf(player)} for {playerName} at stop {stop}: {TypeName(result)}" + (reason != null ? $" ({reason})" : " (on the map)"));
			if (reason != null)
			{
				AnnounceSurprise(playerName, result);
			}
		}
		return result;
	}

	private static string PuzzleRefusal(int player, int stop)
	{
		int mine = PuzzlesOf(player);
		int since = lastPuzzleStop.TryGetValue(player, out int last) ? stop - last : int.MaxValue;
		if (mine >= MaxPuzzlesPerPlayer)
		{
			return $"already {mine} puzzles this game";
		}
		if (since <= CooldownStops)
		{
			return $"had a puzzle {since} stop(s) ago";
		}
		if (mine >= 1)
		{
			bool someoneHasNone = false;
			for (int i = 0; i < playerCount; i++)
			{
				if (i != player && PuzzlesOf(i) == 0)
				{
					someoneHasNone = true;
				}
			}
			int chance = someoneHasNone ? 25 : 50;
			if (NetGame.Range(0, 100) >= chance)
			{
				return $"second puzzle refused by chance ({chance} %)";
			}
		}
		return null;
	}

	private static int SinceSideQuest(int player, int stop)
	{
		return lastSideStop.TryGetValue(player, out int last) ? stop - last : int.MaxValue;
	}

	// True when this player should get a side quest now (see the rules at the top).
	private static bool Due(int player, int stop, bool onlyAtDeadline, out string why)
	{
		why = null;
		int k = SideQuestsOf(player);
		if (k >= MinSideQuests || runtimeQuests.Count == 0 || stop < EarliestStop || SinceSideQuest(player, stop) < MinGap)
		{
			return false;
		}
		int deadline = k == 0 ? Deadline[0] : Mathf.Max(Deadline[1], lastSideStop[player] + MinGap + 1);
		if (stop >= deadline)
		{
			why = $"guaranteed side quest {k + 1}/{MinSideQuests}, deadline stop {deadline}";
			return true;
		}
		if (!onlyAtDeadline && NetGame.Range(0, 100) < ChancePercent)
		{
			why = $"side quest {k + 1}/{MinSideQuests} by chance ({ChancePercent} %)";
			return true;
		}
		return false;
	}

	// The quest this player has played the least, then the least played in the game; ties by chance.
	private static GameObject Pick(int player, int stop, bool allowPuzzle)
	{
		List<GameObject> candidates = new List<GameObject>(runtimeQuests.Where((GameObject g) => g != null));
		if (allowPuzzle && puzzlePrefab != null && PuzzleAllowed(player, stop))
		{
			candidates.Add(puzzlePrefab);
		}
		List<string> mine = HistoryOf(player);
		string lastType = mine.Count > 0 ? mine[mine.Count - 1] : null;
		int Score(GameObject g)
		{
			string n = TypeName(g);
			int own = mine.Count((string x) => x == n);
			int all = usage.TryGetValue(n, out int u) ? u : 0;
			return own * 1000 + (n == lastType ? 500 : 0) + all;
		}
		int best = candidates.Min(Score);
		List<GameObject> top = candidates.Where((GameObject g) => Score(g) == best).ToList();
		return top[top.Count == 1 ? 0 : NetGame.Range(0, top.Count)];
	}

	// Puzzle rules without drawing a random number (used to list the candidates).
	private static bool PuzzleAllowed(int player, int stop)
	{
		int since = lastPuzzleStop.TryGetValue(player, out int last) ? stop - last : int.MaxValue;
		return PuzzlesOf(player) < MaxPuzzlesPerPlayer && since > CooldownStops;
	}

	private static void Count(int player, int stop, GameObject quest)
	{
		sideQuests[player] = SideQuestsOf(player) + 1;
		lastSideStop[player] = stop;
		string n = TypeName(quest);
		List<string> h = HistoryOf(player);
		if (!history.ContainsKey(player))
		{
			history[player] = h;
		}
		h.Add(n);
		usage[n] = (usage.TryGetValue(n, out int u) ? u : 0) + 1;
		if (IsPuzzle(quest))
		{
			puzzles[player] = PuzzlesOf(player) + 1;
			lastPuzzleStop[player] = stop;
			PuzzlesStarted++;
		}
	}

	private static void AnnounceSurprise(string playerName, GameObject quest)
	{
		if (Quiet)
		{
			return;
		}
		RuntimeSideQuest q = quest.GetComponent<RuntimeSideQuest>();
		string title = q != null ? q.QuestName : "Picture Puzzle";
		GameNotify.Show(NotifyKind.Event, "Side Quest!", "A mysterious challenge appears on " + playerName + "'s path: " + title + "!", null, "icon_trophy");
	}
}
