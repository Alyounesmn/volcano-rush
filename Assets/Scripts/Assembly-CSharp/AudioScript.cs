using System;
using System.Collections;
using System.Linq;
using UnityEngine;

public class AudioScript : MonoBehaviour
{
	public static AudioScript instance;

	public Audio[] musicSounds;

	public Audio[] sfxSounds;

	public AudioSource musicSource;

	public AudioSource sfxSource;

	private void Awake()
	{
		instance = this;
		PlayAlbum();
	}

	public void PlayMusic(string name)
	{
		Audio audio = Array.Find(musicSounds, (Audio s) => s.name == name);
		if (audio != null)
		{
			musicSource.clip = audio.clip;
			musicSource.PlayDelayed(1f);
		}
	}

	public void PlaySFX(string name)
	{
		Audio audio = Array.Find(sfxSounds, (Audio s) => s.name == name);
		if (audio != null)
		{
			sfxSource.PlayOneShot(audio.clip);
		}
	}

	public void PlaySFXLoop(string name)
	{
		Audio audio = Array.Find(sfxSounds, (Audio s) => s.name == name);
		if (audio != null)
		{
			sfxSource.clip = audio.clip;
			sfxSource.loop = true;
			sfxSource.PlayDelayed(1f);
		}
	}

	public void PauseMusic()
	{
		musicSource.Pause();
	}

	public void ResumeMusic()
	{
		musicSource.UnPause();
	}

	public void PlayMusicLoop(string name)
	{
		Audio audio = Array.Find(musicSounds, (Audio s) => s.name == name);
		if (audio != null)
		{
			musicSource.clip = audio.clip;
			musicSource.loop = true;
			musicSource.PlayDelayed(1f);
		}
	}

	public void PlayAlbum()
	{
		StartCoroutine(PlayAlbumCoroutine());
	}

	private IEnumerator PlayAlbumCoroutine()
	{
		while (true)
		{
			Audio[] array = musicSounds.OrderBy((Audio x) => UnityEngine.Random.value).ToArray();
			Audio[] array2 = array;
			foreach (Audio audio in array2)
			{
				if (audio != null && audio.clip != null)
				{
					musicSource.clip = audio.clip;
					musicSource.Play();
					yield return new WaitForSeconds(audio.clip.length);
				}
			}
		}
	}
}
