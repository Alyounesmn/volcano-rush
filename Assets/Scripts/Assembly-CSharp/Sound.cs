using System;
using UnityEngine;

[Serializable]
public class Sound
{
	[SerializeField]
	private string name = string.Empty;

	[SerializeField]
	private AudioClip clip;

	[SerializeField]
	private SoundParameters parameters;

	[HideInInspector]
	public AudioSource Source;

	public string Name => name;

	public AudioClip Clip => clip;

	public SoundParameters Parameters => parameters;

	public void Play()
	{
		Source.clip = Clip;
		Source.volume = Parameters.Volume;
		Source.pitch = Parameters.Pitch;
		Source.loop = Parameters.Loop;
		Source.Play();
	}

	public void Stop()
	{
		Source.Stop();
	}
}
