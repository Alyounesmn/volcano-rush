using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class AnswerData : MonoBehaviour
{
	[Header("UI Elements")]
	[SerializeField]
	private TextMeshProUGUI infoTextObject;

	[SerializeField]
	private Image toggle;

	[Header("Textures")]
	[SerializeField]
	private Sprite uncheckedToggle;

	[SerializeField]
	private Sprite checkedToggle;

	[Header("References")]
	[SerializeField]
	private GameEvents events;

	private RectTransform _rect;

	private int _answerIndex = -1;

	private bool Checked;

	public RectTransform Rect
	{
		get
		{
			if (_rect == null)
			{
				_rect = GetComponent<RectTransform>() ?? base.gameObject.AddComponent<RectTransform>();
			}
			return _rect;
		}
	}

	public int AnswerIndex => _answerIndex;

	public void UpdateData(string info, int index)
	{
		infoTextObject.text = info;
		_answerIndex = index;
	}

	public void Reset()
	{
		Checked = false;
		UpdateUI();
	}

	public void SwitchState()
	{
		if (NetGame.Online)
		{
			// Online: the click is sent; it is shown when the server sends it back (on every computer).
			NetGame.Offer("pk", NetGame.Data("i", _answerIndex));
			return;
		}
		SwitchStateNow();
	}

	public void SwitchStateNow()
	{
		Checked = !Checked;
		UpdateUI();
		if (events.UpdateQuestionAnswer != null)
		{
			events.UpdateQuestionAnswer(this);
		}
	}

	private void UpdateUI()
	{
		if (!(toggle == null))
		{
			toggle.sprite = (Checked ? checkedToggle : uncheckedToggle);
		}
	}

	public void SetButtonColor(Color color)
	{
		GetComponent<Image>().color = color;
	}
}
