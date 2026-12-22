using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class AddProfileScript : MonoBehaviour
{
	public TMP_InputField usernameInputField;

	public TMP_InputField passwordInputField;

	public TMP_InputField passwordConfirmInputField;

	public TextMeshProUGUI Message;

	public GameObject MessageGameObject;

	public GameObject PopUpPanel;

	public GameObject ProfileList;

	public GameObject CharacterSelection;

	public Button addProfileButton;

	private bool done;

	private string message;

	private void Start()
	{
	}

	public void AddProfile()
	{
		if (usernameInputField.text != null)
		{
			if (passwordInputField.text != null && passwordConfirmInputField.text != null)
			{
				if (passwordInputField.text == passwordConfirmInputField.text)
				{
					PlayerAccount playerAccount = new PlayerAccount(usernameInputField.text, passwordInputField.text);
					done = playerAccount.saveInJSON();
					if (done)
					{
						GameManager.addPlayer(new MenuPlayer(playerAccount.name, CharacterType.Knight, playerAccount.elo), StartGameScenario.getStartSlot());
						usernameInputField.text = null;
						passwordInputField.text = null;
						passwordConfirmInputField.text = null;
						PopUpPanel.SetActive(value: false);
						ProfileList.SetActive(value: false);
						CharacterSelection.SetActive(value: true);
						ChooseProfile.updateSignal = true;
					}
					else
					{
						message = "This username has already been used!";
						Message.text = message;
						MessageGameObject.SetActive(value: true);
					}
				}
				else
				{
					message = "Password and confirm password are not the same!";
					Message.text = message;
					MessageGameObject.SetActive(value: true);
				}
			}
			else
			{
				message = "You must fill both password and confirm password fields!";
				Message.text = message;
				MessageGameObject.SetActive(value: true);
			}
		}
		else
		{
			message = "You must fill player name field!";
			Message.text = message;
			MessageGameObject.SetActive(value: true);
		}
	}

	private void Awake()
	{
	}

	private void Update()
	{
	}
}
