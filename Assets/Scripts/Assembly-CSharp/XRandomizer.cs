using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class XRandomizer : MonoBehaviour
{
	private RectTransform mazeRect;

	private RectTransform xMarkRect;

	private Button xMarkButton;

	private Text timeText;

	private GameObject win;

	private GameObject lose;

	private float gameTime = 30f;

	private bool gameActive = true;

	[SerializeField]
	private MazeMiniGame miniGame;

	private void Start()
	{
		GameObject gameObject = GameObject.Find("Maze");
		GameObject gameObject2 = GameObject.Find("XMark");
		win = GameObject.Find("win");
		lose = GameObject.Find("lose");
		GameObject gameObject3 = GameObject.Find("timeText");
		if (gameObject3 == null)
		{
			gameObject3 = new GameObject("timeText");
			gameObject3.transform.SetParent(GameObject.Find("Canvas").transform);
			timeText = gameObject3.AddComponent<Text>();
			timeText.color = Color.white;
			timeText.fontSize = 24;
			timeText.alignment = TextAnchor.UpperCenter;
			RectTransform component = timeText.GetComponent<RectTransform>();
			component.anchorMin = new Vector2(0.5f, 1f);
			component.anchorMax = new Vector2(0.5f, 1f);
			component.pivot = new Vector2(0.5f, 1f);
			component.sizeDelta = new Vector2(200f, 50f);
			component.anchoredPosition = new Vector2(0f, -20f);
		}
		else
		{
			timeText = gameObject3.GetComponent<Text>();
		}
		if (gameObject == null || gameObject2 == null)
		{
			Debug.LogError("Maze or XMark not found in scene! Check naming.");
			return;
		}
		mazeRect = gameObject.GetComponent<RectTransform>();
		xMarkRect = gameObject2.GetComponent<RectTransform>();
		xMarkButton = gameObject2.GetComponent<Button>();
		if (win != null)
		{
			win.SetActive(value: false);
		}
		if (lose != null)
		{
			lose.SetActive(value: false);
		}
		if (xMarkButton != null)
		{
			xMarkButton.onClick.AddListener(OnXClicked);
		}
		UpdateTimerDisplay();
		StartCoroutine(PositionXAfterLayout());
	}

	private void Update()
	{
		if (gameActive)
		{
			gameTime -= Time.deltaTime;
			UpdateTimerDisplay();
			if (gameTime <= 0f)
			{
				gameTime = 0f;
				gameActive = false;
				TimeOut();
			}
		}
	}

	private void UpdateTimerDisplay()
	{
		if (timeText != null)
		{
			timeText.text = "Time: " + Mathf.CeilToInt(gameTime);
		}
	}

	private void TimeOut()
	{
		Debug.Log("Time's up! You lost.");
		if (lose != null)
		{
			lose.SetActive(value: true);
			GameObject gameObject = GameObject.Find("Maze");
			GameObject gameObject2 = GameObject.Find("XMark");
			if (gameObject != null)
			{
				gameObject.SetActive(value: false);
			}
			if (gameObject2 != null)
			{
				gameObject2.SetActive(value: false);
			}
		}
		miniGame.Lose();
	}

	private IEnumerator PositionXAfterLayout()
	{
		yield return new WaitForEndOfFrame();
		float x = Random.Range(-630, 740);
		float y = Random.Range(-350, 294);
		xMarkRect.SetParent(mazeRect);
		xMarkRect.localScale = Vector3.one;
		xMarkRect.anchorMin = new Vector2(0.5f, 0.5f);
		xMarkRect.anchorMax = new Vector2(0.5f, 0.5f);
		xMarkRect.pivot = new Vector2(0.5f, 0.5f);
		xMarkRect.localPosition = new Vector3(x, y, 0f);
	}

	private void OnXClicked()
	{
		if (!gameActive)
		{
			return;
		}
		Debug.Log("\ud83c\udfaf You found the X!");
		gameActive = false;
		if (win != null)
		{
			win.SetActive(value: true);
			GameObject gameObject = GameObject.Find("Maze");
			GameObject gameObject2 = GameObject.Find("XMark");
			if (gameObject != null)
			{
				gameObject.SetActive(value: false);
			}
			if (gameObject2 != null)
			{
				gameObject2.SetActive(value: false);
			}
		}
		miniGame.Win();
	}
}
