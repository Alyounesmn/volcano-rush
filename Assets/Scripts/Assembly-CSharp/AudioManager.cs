using UnityEngine;

public class AudioManager : MonoBehaviour
{
	public static AudioManager Instance;

	[SerializeField]
	private Sound[] sounds;

	[SerializeField]
	private AudioSource sourcePrefab;

	[SerializeField]
	private string startupTrack = string.Empty;

	private void Awake()
	{
		if (Instance != null)
		{
			Object.Destroy(base.gameObject);
		}
		else
		{
			Instance = this;
			Object.DontDestroyOnLoad(base.gameObject);
		}
		InitSounds();
	}

	private void Start()
	{
		if (!string.IsNullOrEmpty(startupTrack))
		{
			PlaySound(startupTrack);
		}
	}

	private void InitSounds()
	{
		Sound[] array = sounds;
		foreach (Sound sound in array)
		{
			AudioSource audioSource = Object.Instantiate(sourcePrefab, base.gameObject.transform);
			audioSource.name = sound.Name;
			sound.Source = audioSource;
		}
	}

	public void PlaySound(string name)
	{
		Sound sound = GetSound(name);
		if (sound != null)
		{
			sound.Play();
		}
		else
		{
			Debug.LogWarning("Sound by the name " + name + " is not found! Issues occured at AudioManager.PlaySound()");
		}
	}

	public void StopSound(string name)
	{
		Sound sound = GetSound(name);
		if (sound != null)
		{
			sound.Stop();
		}
		else
		{
			Debug.LogWarning("Sound by the name " + name + " is not found! Issues occured at AudioManager.StopSound()");
		}
	}

	private Sound GetSound(string name)
	{
		Sound[] array = sounds;
		foreach (Sound sound in array)
		{
			if (sound.Name == name)
			{
				return sound;
			}
		}
		return null;
	}
}
