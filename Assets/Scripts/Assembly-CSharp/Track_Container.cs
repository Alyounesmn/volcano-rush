using System.Collections.Generic;
using Cinemachine;
using EditorAttributes;
using UnityEngine;

public class Track_Container : MonoBehaviour
{
	public List<CinemachineSmoothPath> Track = new List<CinemachineSmoothPath>();

	[Button("Add Track", 18f, true)]
	public void AddTrack()
	{
		GameObject gameObject = new GameObject("Track" + Track.Count);
		gameObject.AddComponent<CinemachineSmoothPath>();
		gameObject.GetComponent<CinemachineSmoothPath>().m_Appearance.width = 0f;
		gameObject.transform.parent = base.transform;
		Track.Add(gameObject.GetComponent<CinemachineSmoothPath>());
	}
}
