using System;
using UnityEngine;

[Serializable]
public struct SoundParameters
{
	[Range(0f, 1f)]
	public float Volume;

	[Range(-3f, 3f)]
	public float Pitch;

	public bool Loop;
}
