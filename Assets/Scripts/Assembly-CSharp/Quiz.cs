using UnityEngine;
using UnityEngine.Events;

public abstract class Quiz : MonoBehaviour
{
	public Player player;

	public UnityEvent EndQuiz;

	public GameObject TilePrefab;

	public abstract void StartQuiz();

	public abstract void EndQuizGame();
}
