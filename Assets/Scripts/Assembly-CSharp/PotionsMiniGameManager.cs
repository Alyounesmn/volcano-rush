using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

public class PotionsMiniGameManager : MonoBehaviour
{
	[Header("Answer Attributes")]
	[SerializeField]
	private List<GameObject> potionsPrefab = new List<GameObject>();

	[SerializeField]
	private List<BucketManager> buckets = new List<BucketManager>(3);

	[SerializeField]
	private List<PotionScript> potions = new List<PotionScript>();

	[SerializeField]
	private GameObject Shelv1;

	[SerializeField]
	private GameObject Shelv2;

	[SerializeField]
	private Vector2 StartShelv1;

	[SerializeField]
	private Vector2 EndShelv1;

	[SerializeField]
	private Vector2 StartShelv2;

	[SerializeField]
	private Vector2 EndShelv2;

	[SerializeField]
	private float timer;

	[SerializeField]
	private GameObject timerText;

	[Header("Solution Attributes")]
	[SerializeField]
	private List<BucketManager> Sbuckets = new List<BucketManager>(3);

	[SerializeField]
	private List<PotionScript> Spotions = new List<PotionScript>();

	[Header("Win/Lose")]
	[SerializeField]
	private GameObject winPanel;

	[SerializeField]
	private GameObject losePanel;

	[SerializeField]
	private PotionMiniGame potionMiniGame;

	private void Start()
	{
		StartShelv1 = Shelv1.transform.Find("Start").GetComponent<RectTransform>().position;
		EndShelv1 = Shelv1.transform.Find("End").GetComponent<RectTransform>().position;
		StartShelv2 = Shelv2.transform.Find("Start").GetComponent<RectTransform>().position;
		EndShelv2 = Shelv2.transform.Find("End").GetComponent<RectTransform>().position;
		for (int i = 0; i < 12; i++)
		{
			if (i < 6)
			{
				int index = Random.Range(0, potionsPrefab.Count);
				PotionScript component = Object.Instantiate(potionsPrefab[index], Shelv1.transform).GetComponent<PotionScript>();
				potions.Add(component);
				component.SetManager(this);
				Vector2 vector = StartShelv1 + (EndShelv1 - StartShelv1) * ((float)i / 6f);
				component.gameObject.GetComponent<RectTransform>().position = vector;
				component.SetOrigin(vector);
			}
			else
			{
				PotionScript component2 = Object.Instantiate(potionsPrefab[Random.Range(0, potionsPrefab.Count)], Shelv2.transform).GetComponent<PotionScript>();
				potions.Add(component2);
				component2.SetManager(this);
				Vector2 vector2 = StartShelv2 + (EndShelv2 - StartShelv2) * ((float)(i - 6) / 6f);
				component2.gameObject.GetComponent<RectTransform>().position = vector2;
				component2.SetOrigin(vector2);
			}
		}
		potions = potions.OrderBy((PotionScript s) => Random.value).ToList();
		for (int num = 0; num < potions.Count; num++)
		{
			if (num < 4)
			{
				GameObject gameObject = Object.Instantiate(potions[num].gameObject, Sbuckets[0].transform);
				Spotions.Add(gameObject.GetComponent<PotionScript>());
				gameObject.GetComponent<PotionScript>().enabled = false;
				StartCoroutine(Sbuckets[0].PlaceCorroutine(gameObject.GetComponent<PotionScript>()));
			}
			if (num < 8 && 3 < num)
			{
				GameObject gameObject2 = Object.Instantiate(potions[num].gameObject, Sbuckets[1].transform);
				Spotions.Add(gameObject2.GetComponent<PotionScript>());
				gameObject2.GetComponent<PotionScript>().enabled = false;
				StartCoroutine(Sbuckets[1].PlaceCorroutine(gameObject2.GetComponent<PotionScript>()));
			}
			if (num > 7)
			{
				GameObject gameObject3 = Object.Instantiate(potions[num].gameObject, Sbuckets[2].transform);
				Spotions.Add(gameObject3.GetComponent<PotionScript>());
				gameObject3.GetComponent<PotionScript>().enabled = false;
				StartCoroutine(Sbuckets[2].PlaceCorroutine(gameObject3.GetComponent<PotionScript>()));
			}
		}
		StartCoroutine(TimerHandler());
	}

	private IEnumerator TimerHandler()
	{
		while (timer > 0f)
		{
			timer -= Time.deltaTime;
			timerText.GetComponent<TextMeshProUGUI>().text = Mathf.Round(timer).ToString();
			yield return null;
		}
		potionMiniGame.Lose();
		losePanel.SetActive(value: true);
	}

	public void RemovePotion(PotionScript potion)
	{
		foreach (BucketManager bucket in buckets)
		{
			bucket.RemovePotion(potion);
		}
		if (potions.IndexOf(potion) < 6)
		{
			potion.transform.SetParent(Shelv1.transform);
		}
		else
		{
			potion.transform.SetParent(Shelv2.transform);
		}
	}

	public void DisableRaycast()
	{
		foreach (PotionScript potion in potions)
		{
			potion.DisableRaycast();
		}
	}

	public void EnableRaycast()
	{
		foreach (PotionScript potion in potions)
		{
			potion.EnableRaycast();
		}
	}

	// Visible feedback for a wrong "Verify": the timer flashes red twice.
	private IEnumerator WrongFlash()
	{
		TextMeshProUGUI text = timerText.GetComponent<TextMeshProUGUI>();
		Color normal = text.color;
		for (int i = 0; i < 2; i++)
		{
			text.color = new Color(1f, 0.25f, 0.2f);
			yield return new WaitForSeconds(0.15f);
			text.color = normal;
			yield return new WaitForSeconds(0.15f);
		}
	}

	public void VerifySolution()
	{
		int num = 0;
		foreach (BucketManager bucket in buckets)
		{
			if (!bucket.VerifySolution(Sbuckets[num].GetPotions()))
			{
				Debug.Log("Solution is incorrect!");
				StartCoroutine(WrongFlash());
				return;
			}
			num++;
		}
		winPanel.SetActive(value: true);
		StopAllCoroutines();
		potionMiniGame.Win();
		Debug.Log("Solution is correct!");
	}
}
