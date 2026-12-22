using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

public class Rushmodescript : MonoBehaviour, IPointerEnterHandler, IEventSystemHandler, IPointerExitHandler
{
	public TextMeshProUGUI Title;

	public TextMeshProUGUI Body;

	public void OnPointerEnter(PointerEventData eventData)
	{
		Title.text = "Rush Mode";
		Title.color = Color.white;
		Body.text = "The village awaits its heros to act before the volcano erupts and destroys everything in its way. Each one with their unique ability, can they make it happen before it’s too late?";
	}

	public void OnPointerExit(PointerEventData eventData)
	{
		Title.text = string.Empty;
		Body.text = string.Empty;
	}
}
