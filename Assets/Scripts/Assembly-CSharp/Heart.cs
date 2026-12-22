using System.Collections;
using UnityEngine;

public class Heart : MonoBehaviour
{
	private Animations_Handler Animation_Handler;

	[SerializeField]
	private float baseGlowInterval = 10f;

	[SerializeField]
	private float randomFactor = 2f;

	private float glowTimer;

	private void Start()
	{
		Animation_Handler = GetComponent<Animations_Handler>();
		Animation_Handler.ChangeAnimationState("Add");
		ResetGlowTimer();
	}

	private void Update()
	{
		UpdateGlowTimer();
	}

	private void UpdateGlowTimer()
	{
		glowTimer -= Time.deltaTime;
		if (glowTimer <= 0f)
		{
			Animation_Handler.ChangeAnimationState("Glow");
			ResetGlowTimer();
		}
	}

	private void ResetGlowTimer()
	{
		glowTimer = baseGlowInterval + Random.Range(0f - randomFactor, randomFactor);
	}

	public void DestroyHeart()
	{
		base.gameObject.SetActive(value: true);
		StartCoroutine(DestroyHeartCoroutine());
	}

	private IEnumerator DestroyHeartCoroutine()
	{
		Animation_Handler.ChangeAnimationState("Destroy");
		yield return new WaitForSeconds(Animation_Handler.GetAnimationLength("Destroy"));
		Object.Destroy(base.gameObject);
	}
}
