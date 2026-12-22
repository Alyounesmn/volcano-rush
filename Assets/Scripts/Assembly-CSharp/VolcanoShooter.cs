using System.Collections;
using UnityEngine;

public class VolcanoShooter : MonoBehaviour
{
	[Header("Fireball Settings")]
	public GameObject fireballPrefab;

	public float shootForce = 20f;

	public float spreadAngle = 30f;

	public Vector2 fireballCountRange = new Vector2(3f, 7f);

	[Header("Spawn Area")]
	public Transform firePoint;

	public float discRadius = 2f;

	[Header("Eruption Settings")]
	public float eruptionDuration = 5f;

	public Vector2 burstIntervalRange = new Vector2(0.3f, 1f);

	[Header("Cooldown Between Eruptions")]
	public Vector2 cooldownRange = new Vector2(3f, 6f);

	[Header("Audio Effect")]
	public bool playEruptionSound = true;

	private AudioSource audioSource;

	private void Start()
	{
		audioSource = GetComponent<AudioSource>();
		StartCoroutine(EruptionLoop());
	}

	private IEnumerator EruptionLoop()
	{
		while (true)
		{
			yield return StartCoroutine(Erupt());
			float seconds = Random.Range(cooldownRange.x, cooldownRange.y);
			yield return new WaitForSeconds(seconds);
		}
	}

	private IEnumerator Erupt()
	{
		float endTime = Time.time + eruptionDuration;
		Debug.Log("\ud83c\udf0b Eruption started!");
		if (playEruptionSound && audioSource != null)
		{
			audioSource.Play();
		}
		while (Time.time < endTime)
		{
			ShootBurst();
			float seconds = Random.Range(burstIntervalRange.x, burstIntervalRange.y);
			yield return new WaitForSeconds(seconds);
		}
		Debug.Log("\ud83c\udf0b Eruption ended!");
	}

	private void ShootBurst()
	{
		int num = Random.Range((int)fireballCountRange.x, (int)fireballCountRange.y + 1);
		for (int i = 0; i < num; i++)
		{
			Vector2 vector = Random.insideUnitCircle * discRadius;
			Vector3 position = firePoint.position + new Vector3(vector.x, 0f, vector.y);
			Rigidbody component = Object.Instantiate(fireballPrefab, position, Quaternion.identity).GetComponent<Rigidbody>();
			if (component != null)
			{
				Vector3 up = Vector3.up;
				Vector3 vector2 = Quaternion.Euler(Random.Range(0f - spreadAngle, spreadAngle), Random.Range(0f - spreadAngle, spreadAngle), 0f) * up;
				float num2 = Random.Range(shootForce * 0.8f, shootForce * 1.2f);
				component.AddForce(vector2.normalized * num2, ForceMode.Impulse);
			}
		}
	}
}
