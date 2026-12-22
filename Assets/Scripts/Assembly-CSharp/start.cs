using UnityEngine;

public class start : MonoBehaviour
{
	public ParticleSystem Buffparticle;

	public ParticleSystem Helpparticle;

	public ParticleSystem Abilityparticle;

	public ParticleSystem Debuffparticle;

	private void Buff()
	{
		Buffparticle.Play();
	}

	private void Help()
	{
		Helpparticle.Play();
	}

	private void Ability()
	{
		Abilityparticle.Play();
	}

	private void Debuff()
	{
		Debuffparticle.Play();
	}
}
