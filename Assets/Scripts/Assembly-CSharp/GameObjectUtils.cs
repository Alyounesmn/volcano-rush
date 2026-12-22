using UnityEngine;

public static class GameObjectUtils
{
	public static GameObject FindInactiveWithTag(string tag)
	{
		GameObject[] array = Resources.FindObjectsOfTypeAll<GameObject>();
		foreach (GameObject gameObject in array)
		{
			if (gameObject.CompareTag(tag) && !gameObject.activeInHierarchy && gameObject.hideFlags == HideFlags.None && gameObject.scene.IsValid())
			{
				return gameObject;
			}
		}
		return null;
	}
}
