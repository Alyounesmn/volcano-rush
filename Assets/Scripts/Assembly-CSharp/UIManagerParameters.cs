using System;
using UnityEngine;

[Serializable]
public struct UIManagerParameters
{
	[Header("Answers Options")]
	[SerializeField]
	private float margins;

	[Header("Resolution Screen Options")]
	[SerializeField]
	private Color correctBGColor;

	[SerializeField]
	private Color incorrectBGColor;

	[SerializeField]
	private Color finalBGColor;

	public float Margins => margins;

	public Color CorrectBGColor => correctBGColor;

	public Color IncorrectBGColor => incorrectBGColor;

	public Color FinalBGColor => finalBGColor;
}
