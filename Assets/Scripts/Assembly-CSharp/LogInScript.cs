using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class LogInScript : MonoBehaviour
{
	public TMP_InputField usernameInputField;

	public TMP_InputField passwordInputField;

	public TextMeshProUGUI Message;

	public GameObject MessageGameObject;

	public Button LogInButton;

	public GameObject ProfileList;

	public GameObject CharacterSelection;

	public GameObject LoginPopUpPanel;

	public bool playerExists;

	public bool correctPassword;

	private static bool shouldShowPopUpPanel;

	private static string playername;

	private void Start()
	{
	}

	public void LogIn()
	{
		string text = usernameInputField.text;
		string text2 = passwordInputField.text;
		string text3 = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), "Players.json"));
		if (text3 == null)
		{
			return;
		}
		Dictionary<string, PlayerAccount> dictionary = JsonConvert.DeserializeObject<Dictionary<string, PlayerAccount>>(text3);
		if (dictionary.ContainsKey(text))
		{
			playerExists = true;
			PlayerAccount playerAccount = dictionary[text];
			if (playerAccount.password == text2)
			{
				correctPassword = true;
				Debug.Log("LogIn successful!");
				if (!GameManager.playerExists(text))
				{
					GameManager.addPlayer(new MenuPlayer(playerAccount.name, CharacterType.Knight, playerAccount.elo), StartGameScenario.getStartSlot());
					LoginPopUpPanel.SetActive(value: false);
					ProfileList.SetActive(value: false);
					CharacterSelection.SetActive(value: true);
					usernameInputField.text = null;
					passwordInputField.text = null;
				}
				else
				{
					Message.text = text + " has already joined the game!";
					MessageGameObject.SetActive(value: true);
				}
			}
			else
			{
				correctPassword = false;
				Message.text = "Incorrect password!";
				MessageGameObject.SetActive(value: true);
			}
		}
		else
		{
			playerExists = false;
			Message.text = "Player does not even exist!";
			MessageGameObject.SetActive(value: true);
		}
	}

	private void Update()
	{
		if (shouldShowPopUpPanel)
		{
			LoginPopUpPanel.SetActive(value: true);
			usernameInputField.text = playername;
			setShoulShowPopUpPanel(boolean: false);
		}
	}

	public static bool getShouldShowPopUpPanel()
	{
		return shouldShowPopUpPanel;
	}

	public static void setShoulShowPopUpPanel(bool boolean)
	{
		shouldShowPopUpPanel = boolean;
	}

	public static void setPlayerName(string name)
	{
		playername = name;
	}
}
