using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

public class ClassicMode : MonoBehaviour, IPointerEnterHandler, IEventSystemHandler, IPointerExitHandler
{
	public TextMeshProUGUI Title;

	public TextMeshProUGUI Body;

	public void OnPointerEnter(PointerEventData eventData)
	{
		Title.text = "Classic Mode";
		Title.color = Color.green;
		Body.text = "It’s a bright day out here in the village, nothing to worry about. Want to join to enjoy the sunshine with us?";
	}

	public void OnPointerExit(PointerEventData eventData)
	{
		Title.text = string.Empty;
		Body.text = string.Empty;
	}
}
