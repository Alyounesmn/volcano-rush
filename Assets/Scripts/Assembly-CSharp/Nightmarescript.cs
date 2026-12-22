using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

public class Nightmarescript : MonoBehaviour, IPointerEnterHandler, IEventSystemHandler, IPointerExitHandler
{
	public TextMeshProUGUI Title;

	public TextMeshProUGUI Body;

	public void OnPointerEnter(PointerEventData eventData)
	{
		Title.text = "Nightmare Mode";
		Title.color = Color.red;
		Body.text = "Things have gotten worse, not much time is left, our heros lost their powers. You, are our only hope, can we count on you?";
	}

	public void OnPointerExit(PointerEventData eventData)
	{
		Title.text = string.Empty;
		Body.text = string.Empty;
	}
}
