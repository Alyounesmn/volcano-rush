using UnityEngine;

public class Animations_Handler : MonoBehaviour
{
	private Animator animator;

	private string current_state;

	private void Awake()
	{
		animator = GetComponent<Animator>();
	}

	private void OnEnable()
	{
		current_state = "";
	}

	public void ChangeAnimationState(string newState)
	{
		if (!(newState == current_state))
		{
			// v4: short cross-fade between animations (idle, walk, jump, win...) instead of an instant cut.
			int hash = Animator.StringToHash(newState);
			if (animator.HasState(0, hash) && !string.IsNullOrEmpty(current_state))
			{
				animator.CrossFadeInFixedTime(hash, 0.12f, 0);
			}
			else
			{
				animator.Play(newState);
			}
			current_state = newState;
		}
	}

	public bool IsAnimationPlaying(string StateName)
	{
		if (animator.GetCurrentAnimatorStateInfo(0).IsName(StateName) && animator.GetCurrentAnimatorStateInfo(0).normalizedTime < animator.GetCurrentAnimatorStateInfo(0).length)
		{
			return true;
		}
		return false;
	}

	public float GetAnimationLength(string StateName)
	{
		AnimationClip[] animationClips = animator.runtimeAnimatorController.animationClips;
		foreach (AnimationClip animationClip in animationClips)
		{
			if (animationClip.name == StateName)
			{
				return animationClip.length;
			}
		}
		Debug.LogWarning("Animation state '" + StateName + "' not found.");
		return 0f;
	}
}
