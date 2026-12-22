using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class CardUI : MonoBehaviour
{
	private TextMeshProUGUI username;

	private Button button;

	private TextMeshProUGUI elo;

	private TextMeshProUGUI[] texts;

	public void initTexts()
	{
		texts = GetComponentsInChildren<TextMeshProUGUI>();
		button = GetComponentInChildren<Button>();
		if (texts.Length < 2)
		{
			Debug.Log("Text not found");
		}
		else
		{
			username = texts[0];
			elo = texts[1];
		}
		if (button != null)
		{
			button.onClick.AddListener(onClick);
		}
		else
		{
			Debug.Log("Button not found");
		}
	}

	public void setUsername(string newUsername)
	{
		if (username != null)
		{
			username.text = newUsername;
		}
	}

	public void onClick()
	{
		Debug.Log("Join Button Cliked");
		LogInScript.setShoulShowPopUpPanel(boolean: true);
		LogInScript.setPlayerName(username.text);
	}

	public void setElo(long elo2)
	{
		if (elo == null)
		{
			Debug.Log("Elo not found");
		}
		else
		{
			elo.text = elo2.ToString();
		}
	}
}
