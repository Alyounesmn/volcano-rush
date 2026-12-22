using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

public class ChooseProfile : MonoBehaviour
{
	public GameObject cardPrefab;

	public Transform scrollContent;

	public static bool updateSignal;

	private void Start()
	{
		instantiateCard();
	}

	private void Update()
	{
		if (updateSignal)
		{
			updateCard();
			updateSignal = false;
		}
	}

	public void instantiateCard()
	{
		if (!File.Exists("Players.json"))
		{
			return;
		}
		string text = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), "Players.json"));
		if (text == null)
		{
			return;
		}
		Dictionary<string, PlayerAccount> dictionary = JsonConvert.DeserializeObject<Dictionary<string, PlayerAccount>>(text);
		foreach (KeyValuePair<string, PlayerAccount> item in dictionary)
		{
			CardUI component = Object.Instantiate(cardPrefab, scrollContent).GetComponent<CardUI>();
			component.initTexts();
			if (component != null)
			{
				component.setUsername(dictionary[item.Key].name);
				component.setElo(dictionary[item.Key].elo);
				Debug.Log("Instantiated!");
			}
			else
			{
				Debug.Log("Object is NUUUUUUL");
			}
		}
	}

	public void updateCard()
	{
		foreach (Transform item in scrollContent)
		{
			Object.Destroy(item.gameObject);
		}
		instantiateCard();
	}
}
