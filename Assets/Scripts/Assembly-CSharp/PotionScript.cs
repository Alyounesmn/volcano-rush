using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class PotionScript : MonoBehaviour, IBeginDragHandler, IEventSystemHandler, IDragHandler, IEndDragHandler
{
	private PotionsMiniGameManager manager;

	private bool isDragging;

	public PotionType potionType;

	private Vector2 OriginalPosition;

	[SerializeField]
	private Image potionImage;

	private Vector2 Offset;

	private void Awake()
	{
		OriginalPosition = base.transform.position;
	}

	private void Update()
	{
		if (isDragging)
		{
			Vector2 mousePos = GetMousePos();
			RectTransformUtility.ScreenPointToLocalPointInRectangle(base.transform.parent.GetComponent<RectTransform>(), mousePos, null, out var localPoint);
			base.transform.localPosition = localPoint;
		}
	}

	public void SetManager(PotionsMiniGameManager newManager)
	{
		manager = newManager;
	}

	public void SetOrigin(Vector2 newOrigin)
	{
		OriginalPosition = newOrigin;
	}

	public void OnBeginDrag(PointerEventData eventData)
	{
		manager.RemovePotion(this);
		manager.DisableRaycast();
		Offset = eventData.position - (Vector2)base.transform.position;
	}

	public void OnDrag(PointerEventData eventData)
	{
		Vector2 screenPoint = GetMousePos() - Offset;
		RectTransformUtility.ScreenPointToLocalPointInRectangle(base.transform.parent.GetComponent<RectTransform>(), screenPoint, null, out var localPoint);
		base.transform.localPosition = localPoint;
	}

	public void OnEndDrag(PointerEventData eventData)
	{
		base.transform.position = OriginalPosition;
		StartCoroutine(EnableRaycastAfterDelay());
	}

	private IEnumerator EnableRaycastAfterDelay()
	{
		yield return new WaitForEndOfFrame();
		manager.EnableRaycast();
	}

	public void Up(BaseEventData data)
	{
		isDragging = false;
		base.transform.position = OriginalPosition;
		manager.EnableRaycast();
	}

	private Vector2 GetMousePos()
	{
		return Input.mousePosition;
	}

	public void DisableRaycast()
	{
		potionImage.raycastTarget = false;
	}

	public void EnableRaycast()
	{
		potionImage.raycastTarget = true;
	}
}
