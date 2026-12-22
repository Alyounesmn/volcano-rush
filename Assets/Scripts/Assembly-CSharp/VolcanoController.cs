using System.Collections;
using UnityEngine;

public class VolcanoController : MonoBehaviour
{
	[Header("Debris Settings")]
	public VolcanoShotter debrisController;

	[Header("Lava Settings")]
	public AlembicAnimatorController lavaController;

	public float lavaStartDelay = 2f;

	public float lavaStartSpeed = 1.5f;

	[Header("Lava Rise Before Flow")]
	public Transform lavaObject;

	public float riseHeight = 1f;

	public float riseDuration = 1f;

	[Header("Sequence Trigger")]
	public bool startSequence;

	private bool hasStarted;

	private Vector3 lavaInitialPos;

	private void Start()
	{
		if (lavaObject != null)
		{
			lavaInitialPos = lavaObject.position;
			lavaObject.gameObject.SetActive(value: false);
		}
	}

	private void Update()
	{
		if (startSequence && !hasStarted)
		{
			hasStarted = true;
			StartCoroutine(PlayVolcanoSequence());
		}
		else if (!startSequence && hasStarted)
		{
			hasStarted = false;
			lavaObject.gameObject.SetActive(value: false);
			lavaObject.position = lavaInitialPos;
			lavaController.Stop();
		}
	}

	private IEnumerator PlayVolcanoSequence()
	{
		StartCoroutine(debrisController.EruptionLoop());
		yield return new WaitForSeconds(lavaStartDelay);
		lavaObject.gameObject.SetActive(value: true);
		Vector3 targetPos = lavaInitialPos + Vector3.up * riseHeight;
		float elapsed = 0f;
		while (elapsed < riseDuration)
		{
			lavaObject.position = Vector3.Lerp(lavaInitialPos, targetPos, elapsed / riseDuration);
			elapsed += Time.deltaTime;
			yield return null;
		}
		lavaObject.position = targetPos;
		yield return new WaitForSeconds(0.5f);
		lavaController.playbackSpeed = lavaStartSpeed;
		lavaController.Play();
	}
}
