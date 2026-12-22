using UnityEngine;
using UnityEngine.Events;

public class Select_button : MonoBehaviour
{
	[HideInInspector]
	public UnityEvent click_event;

	private Material material;

	private void Start()
	{
		material = GetComponent<MeshRenderer>().material;
		material.color = Color.white;
	}

	private void OnMouseEnter()
	{
		base.transform.localScale = base.transform.localScale * 2f;
		material.color = Color.red;
	}

	private void OnMouseExit()
	{
		base.transform.localScale = base.transform.localScale / 2f;
		material.color = Color.white;
	}

	private void OnMouseUpAsButton()
	{
		// Online: only the player whose turn it is may click the 3D arrows (junctions, cave).
		if (NetGame.Online && !NetGame.IsController)
		{
			return;
		}
		click_event.Invoke();
	}
}
