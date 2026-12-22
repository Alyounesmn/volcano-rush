using UnityEngine;

public class LanternScript : MonoBehaviour
{
	[SerializeField]
	private Light LanternLight;

	public static bool isOn;

	private void Update()
	{
		if (isOn)
		{
			LanternLight.gameObject.SetActive(value: true);
		}
		else
		{
			LanternLight.gameObject.SetActive(value: false);
		}
	}
}
