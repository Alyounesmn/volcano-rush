using System;
using UnityEngine;

[Serializable]
public struct Answer
{
	[SerializeField]
	public string _info;

	[SerializeField]
	public bool _isCorrect;

	public string Info => _info;

	public bool IsCorrect => _isCorrect;
}
