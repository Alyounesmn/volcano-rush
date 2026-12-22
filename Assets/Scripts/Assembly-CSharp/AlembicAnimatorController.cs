using UnityEngine;
using UnityEngine.Formats.Alembic.Importer;

[RequireComponent(typeof(AlembicStreamPlayer))]
[RequireComponent(typeof(Animator))]
public class AlembicAnimatorController : MonoBehaviour
{
	[Header("Playback Control")]
	public bool playAnimation;

	[Header("Settings")]
	public float startTime;

	public float playbackSpeed = 1f;

	public bool loop = true;

	private AlembicStreamPlayer alembic;

	private Animator animator;

	private float currentTime;

	private bool wasPlayingLastFrame;

	private void Awake()
	{
		alembic = GetComponent<AlembicStreamPlayer>();
		animator = GetComponent<Animator>();
		animator.enabled = false;
		currentTime = startTime;
		alembic.CurrentTime = currentTime;
	}

	private void Update()
	{
		if (playAnimation && !wasPlayingLastFrame)
		{
			StartPlayback();
		}
		else if (!playAnimation && wasPlayingLastFrame)
		{
			StopPlayback();
		}
		if (!playAnimation)
		{
			return;
		}
		currentTime += Time.deltaTime * playbackSpeed;
		if (currentTime > alembic.Duration)
		{
			if (loop)
			{
				currentTime = startTime;
			}
			else
			{
				playAnimation = false;
			}
		}
		alembic.CurrentTime = currentTime;
		wasPlayingLastFrame = playAnimation;
	}

	private void StartPlayback()
	{
		animator.enabled = true;
		currentTime = startTime;
		alembic.CurrentTime = currentTime;
		wasPlayingLastFrame = true;
	}

	private void StopPlayback()
	{
		animator.enabled = false;
		wasPlayingLastFrame = false;
	}

	public void Play()
	{
		playAnimation = true;
	}

	public void Pause()
	{
		playAnimation = false;
	}

	public void Stop()
	{
		playAnimation = false;
		currentTime = startTime;
		alembic.CurrentTime = currentTime;
	}

	public void Restart()
	{
		Stop();
		Play();
	}
}
