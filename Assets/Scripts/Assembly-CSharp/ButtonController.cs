using UnityEngine;

public class ButtonController : MonoBehaviour
{
	public GameObject MathButton;

	public GameObject scienceButton;

	public GameObject generalButton;

	public GameObject BG1;

	public GameObject text;

	public void OnButtonClick()
	{
		Debug.Log("Button clicked, hiding buttons...");
		MathButton.SetActive(value: false);
		scienceButton.SetActive(value: false);
		generalButton.SetActive(value: false);
		text.SetActive(value: false);
		BG1.SetActive(value: false);
	}
}
