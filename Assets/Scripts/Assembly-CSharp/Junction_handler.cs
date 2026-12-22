using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class Junction_handler : MonoBehaviour
{
	[SerializeField]
	private GameObject button_prefab;

	[SerializeField]
	private float distance;

	private int choice;

	private bool is_choosing;

	private List<GameObject> buttons = new List<GameObject>();

	[HideInInspector]
	public UnityEvent EndJunction;

	public void Initialize(GameObject button_prefab)
	{
		this.button_prefab = button_prefab;
		EndJunction = new UnityEvent();
	}

	public void StartJunction(tile tile1, tile tile2)
	{
		is_choosing = false;
		StartCoroutine(injunction(tile1, tile2));
	}

	private IEnumerator injunction(tile tile1, tile tile2)
	{
		Vector3 normalized = (tile1.transform.position - base.transform.position).normalized;
		Vector3 normalized2 = (tile2.transform.position - base.transform.position).normalized;
		Vector3 position = base.transform.position + normalized * distance;
		Vector3 position2 = base.transform.position + normalized2 * distance;
		buttons.Add(Object.Instantiate(button_prefab, position, Quaternion.LookRotation(tile1.transform.position - base.transform.position)));
		buttons.Add(Object.Instantiate(button_prefab, position2, Quaternion.LookRotation(tile2.transform.position - base.transform.position)));
		_ = buttons[0].gameObject.transform;
		_ = buttons[1].gameObject.transform;
		buttons[0].transform.Find("arrow").GetComponent<Select_button>().click_event.AddListener(choose_path_1);
		buttons[1].transform.Find("arrow").GetComponent<Select_button>().click_event.AddListener(choose_path_2);
		if (NetGame.Online)
		{
			// Online: the path chosen by the player whose turn it is ("jn", c = 0 or 1).
			NetGame.Open("junction", new[] { "jn" }, new[] { "jn" }, a =>
			{
				choice = a.I("c");
				is_choosing = false;
			}, bot: () => NetGame.Offer("jn", NetGame.Data("c", Random.Range(0, 2))), botDelay: 2f, afk: 30f);
		}
		is_choosing = true;
		yield return new WaitUntil(() => !is_choosing);
		Object.Destroy(buttons[0]);
		buttons.RemoveAt(0);
		Object.Destroy(buttons[0]);
		buttons.RemoveAt(0);
		EndJunction.Invoke();
	}

	public int get_choice()
	{
		return choice;
	}

	private void choose_path_1()
	{
		if (NetGame.Online)
		{
			NetGame.Offer("jn", NetGame.Data("c", 0));
			return;
		}
		is_choosing = false;
		choice = 0;
	}

	private void choose_path_2()
	{
		if (NetGame.Online)
		{
			NetGame.Offer("jn", NetGame.Data("c", 1));
			return;
		}
		is_choosing = false;
		choice = 1;
	}
}
