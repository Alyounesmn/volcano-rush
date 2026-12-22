// Volcano Rush - the narrator of the intro and end cinematics.
//
// A deep male "anime narrator" voice (epic, a bit theatrical), with reverb, and a big echo on the
// shouts ("VOLCANO... RUSH!", "VICTORY!"). The clips are in Resources/narrator; they are made by
// Tools/make_narrator.py (text-to-speech + effects), which also holds the text of every line.
//
// Each cinematic owns a NarratorVoice: Say(key) plays a line, IsTalking tells when he speaks (the
// cinematic lowers its music meanwhile: Duck), Stop() silences him (SKIP).
// The subtitles stay on screen. -nonarrator switches the voice off (the subtitles stay).
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class NarratorVoice
{
	// Part of every clip that is reverb / echo after the last word (seconds).
	private const float Tail = 0.8f;

	private static bool? off;

	// Per cinematic (not static): the clips are freed with the cinematic (the PC has little RAM).
	private readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();

	private readonly AudioSource source;

	private float talkEnd = -1f;

	private float duck = 1f;

	public static bool Off => off ?? (off = System.Environment.GetCommandLineArgs().Contains("-nonarrator")).Value;

	public NarratorVoice(GameObject owner)
	{
		source = owner.AddComponent<AudioSource>();
		source.ignoreListenerPause = true;   // the cinematics pause the game's own sounds
		source.playOnAwake = false;
		source.spatialBlend = 0f;
		source.volume = 1f;
		source.priority = 0;
	}

	// Loads the clips before they are needed (a Resources.Load during a scene load would wait for it).
	public void Preload(IEnumerable<string> keys)
	{
		foreach (string k in keys)
		{
			Clip(k);
		}
	}

	public AudioClip Clip(string key)
	{
		if (Off || string.IsNullOrEmpty(key))
		{
			return null;
		}
		if (!cache.TryGetValue(key, out AudioClip c) || c == null)
		{
			c = Resources.Load<AudioClip>("narrator/" + key);
			if (c == null)
			{
				Debug.LogWarning("Narrator: missing line " + key);
			}
			cache[key] = c;
		}
		return c;
	}

	// "knight", "witch", "jester" or "werewolf" (same order as the characters everywhere else).
	public static string Hero(int typeIndex)
	{
		return new[] { "knight", "witch", "jester", "werewolf" }[Mathf.Clamp(typeIndex, 0, 3)];
	}

	// True while the words of the last line are spoken (not its reverb tail).
	public bool IsTalking => Time.time < talkEnd;

	// Seconds left before the last line's words end.
	public float Left => Mathf.Max(0f, talkEnd - Time.time);

	// Plays a line; returns how long the words last (0 if there is no voice).
	public float Say(string key, float volume = 1f)
	{
		AudioClip c = Clip(key);
		if (c == null || source == null)
		{
			return 0f;
		}
		source.PlayOneShot(c, volume);
		float words = Mathf.Max(0.3f, c.length - Tail);
		talkEnd = Time.time + words;
		Debug.Log($"Narrator: {key} ({words:0.0} s)");
		return words;
	}

	public void Stop()
	{
		if (source != null)
		{
			source.Stop();
		}
		talkEnd = -1f;
	}

	// Music volume factor: 0.45 while he talks, back to 1 smoothly afterwards.
	public float Duck()
	{
		bool talking = Time.time < talkEnd + 0.25f;
		duck = Mathf.MoveTowards(duck, talking ? 0.45f : 1f, Time.unscaledDeltaTime * (talking ? 3f : 0.9f));
		return duck;
	}
}
