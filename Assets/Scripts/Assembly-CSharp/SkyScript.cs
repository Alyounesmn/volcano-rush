using Enviro;
using UnityEngine;

public class SkyScript : MonoBehaviour
{
	[SerializeField]
	private EnviroManager enviroManager;

	private void Start()
	{
		enviroManager.Time.hours = Random.Range(0, 24);
		enviroManager.Time.minutes = Random.Range(0, 60);
		enviroManager.Time.seconds = Random.Range(0, 60);
	}

	public void SetRandomEnvirement()
	{
		enviroManager.Weather.ChangeWeather(Random.Range(0, 9));
	}

	private void Update()
	{
		if (enviroManager.isNight)
		{
			LanternScript.isOn = true;
		}
		else
		{
			LanternScript.isOn = false;
		}
	}
}
