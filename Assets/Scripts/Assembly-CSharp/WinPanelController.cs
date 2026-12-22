using UnityEngine;

public class WinPanelController : MonoBehaviour
{
	public GameObject winPanel;

	[SerializeField]
	private MazeMiniGame miniGame;

	public void CloseWinPanel()
	{
		winPanel.SetActive(value: false);
		miniGame.Win();
	}
}
