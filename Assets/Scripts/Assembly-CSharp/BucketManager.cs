using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

public class BucketManager : MonoBehaviour, IDropHandler, IEventSystemHandler
{
	[SerializeField]
	private List<PotionScript> potions = new List<PotionScript>();

	private Vector2 start;

	private Vector2 end;

	private void Start()
	{
		start = base.transform.Find("Start").GetComponent<RectTransform>().position;
		end = base.transform.Find("End").GetComponent<RectTransform>().position;
	}

	public void OnDrop(PointerEventData eventData)
	{
		PotionScript component = eventData.pointerDrag.GetComponent<PotionScript>();
		StartCoroutine(PlaceCorroutine(component));
	}

	public IEnumerator PlaceCorroutine(PotionScript potion)
	{
		yield return new WaitForEndOfFrame();
		if (potions.Count < 4)
		{
			potions.Add(potion);
			potion.transform.SetParent(base.transform);
			potion.GetComponent<RectTransform>().position = GetNextPosition();
		}
	}

	public void RemovePotion(PotionScript potion)
	{
		if (potions.Contains(potion))
		{
			potions.Remove(potion);
			ReplacePotions();
		}
	}

	private Vector2 GetNextPosition()
	{
		return start + (end - start) * ((float)(potions.Count - 1) / 4f);
	}

	private void ReplacePotions()
	{
		for (int i = 0; i < potions.Count; i++)
		{
			potions[i].GetComponent<RectTransform>().position = start + (end - start) * ((float)i / 4f);
		}
	}

	public bool VerifySolution(List<PotionScript> potions)
	{
		if (potions.Count != 4)
		{
			return false;
		}
		for (int i = 0; i < potions.Count; i++)
		{
			if (potions[i].potionType != this.potions[i].potionType)
			{
				return false;
			}
		}
		return true;
	}

	public List<PotionScript> GetPotions()
	{
		return potions;
	}
}
