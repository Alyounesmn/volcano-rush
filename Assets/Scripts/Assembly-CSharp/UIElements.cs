using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[Serializable]
public struct UIElements
{
	[SerializeField]
	private RectTransform answersContentArea;

	[SerializeField]
	private TextMeshProUGUI questionInfoTextObject;

	[SerializeField]
	private TextMeshProUGUI scoreText;

	[Space]
	[SerializeField]
	private Animator resolutionScreenAnimator;

	[SerializeField]
	private Image resolutionBG;

	[SerializeField]
	private TextMeshProUGUI resolutionStateInfoText;

	[SerializeField]
	private TextMeshProUGUI resolutionScoreText;

	[Space]
	[SerializeField]
	private CanvasGroup mainCanvasGroup;

	[SerializeField]
	private RectTransform finishUIElements;

	public RectTransform AnswersContentArea => answersContentArea;

	public TextMeshProUGUI QuestionInfoTextObject => questionInfoTextObject;

	public TextMeshProUGUI ScoreText => scoreText;

	public Animator ResolutionScreenAnimator => resolutionScreenAnimator;

	public Image ResolutionBG => resolutionBG;

	public TextMeshProUGUI ResolutionStateInfoText => resolutionStateInfoText;

	public TextMeshProUGUI ResolutionScoreText => resolutionScoreText;

	public CanvasGroup MainCanvasGroup => mainCanvasGroup;

	public RectTransform FinishUIElements => finishUIElements;
}
