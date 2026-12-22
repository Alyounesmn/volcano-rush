using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class tile : MonoBehaviour
{
	[Header("Movement")]
	public bool isJunction;

	public bool isEnd;

	public bool isGameTile;

	public bool isSpecial;

	public bool isSideQuest;

	public Animations movementType;

	public List<GameObject> ActivePlayers = new List<GameObject>();

	[Header("Quiz")]
	public GameObject QuizPrefab;

	public void AddPlayer(GameObject player, int remainingSteps)
	{
		if (remainingSteps == 1 || ActivePlayers.Count == 1)
		{
			if (remainingSteps == 1)
			{
				ActivePlayers.Add(player);
				OrganizePlayers();
			}
			else
			{
				StartCoroutine(PlacePlayer(ActivePlayers[0], 0));
			}
		}
	}

	public void RemovePlayer(GameObject player)
	{
		ActivePlayers.Remove(player);
	}

	private void OrganizePlayers()
	{
		if (ActivePlayers.Count > 1)
		{
			for (int i = 0; i < ActivePlayers.Count; i++)
			{
				StartCoroutine(PlacePlayer(ActivePlayers[i], i));
			}
		}
		else if (ActivePlayers.Count == 1)
		{
			CenterPlayer(ActivePlayers[0]);
		}
	}

	private IEnumerator CenterPlayer(GameObject player)
	{
		player.GetComponent<Player>().Animation_Handler.ChangeAnimationState("PLAYER_MOVE");
		while (player.GetComponent<Player>().inTile && player.transform.position != base.transform.position)
		{
			Debug.Log("Here");
			LookAtTarget(player.transform, base.transform.position);
			player.transform.position = Vector3.MoveTowards(base.transform.position, player.transform.position, 10f * Time.fixedDeltaTime);
			yield return null;
		}
		yield return null;
		player.GetComponent<Player>().Animation_Handler.ChangeAnimationState("PLAYER_IDLE");
	}

	private IEnumerator PlacePlayer(GameObject player, int i)
	{
		Vector3 Target = base.transform.position;
		Quaternion rotation = base.transform.rotation;
		Vector3 vector = rotation * Vector3.forward;
		Vector3 vector2 = rotation * Vector3.right;
		switch (i)
		{
		case 0:
			Target += vector * 0.17f + vector2 * 0.17f;
			break;
		case 1:
			Target += vector * 0.17f + vector2 * -0.17f;
			break;
		case 2:
			Target += vector * -0.17f + vector2 * 0.17f;
			break;
		case 3:
			Target += vector * -0.17f + vector2 * -0.17f;
			break;
		}
		Player script = player.GetComponent<Player>();
		yield return new WaitUntil(() => script.inTile);
		yield return new WaitForSeconds(0.1f);
		player.GetComponent<Player>().Animation_Handler.ChangeAnimationState("PLAYER_MOVE");
		while (script.inTile && player.transform.position != Target)
		{
			LookAtTarget(player.transform, base.transform.position);
			player.transform.position = Vector3.MoveTowards(player.transform.position, Target, 10f * Time.fixedDeltaTime);
			yield return null;
		}
		yield return null;
		if (player.GetComponent<Player>().inTile)
		{
			player.GetComponent<Player>().Animation_Handler.ChangeAnimationState("PLAYER_IDLE");
		}
	}

	public void LookAtTarget(Transform rotatingObject, Vector3 targetPosition)
	{
		// Zero vector (object already at the target) spammed "Look rotation viewing vector is zero"
		// hundreds of times per second, which costs frame time.
		if (!(rotatingObject == null) && (targetPosition - rotatingObject.position).sqrMagnitude > 1E-06f)
		{
			Quaternion b = Quaternion.LookRotation(targetPosition - rotatingObject.position);
			rotatingObject.rotation = Quaternion.Lerp(rotatingObject.rotation, b, Time.fixedDeltaTime * 5f);
		}
	}
}
