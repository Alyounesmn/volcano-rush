using System;
using System.Collections.Generic;
using Cinemachine;

[Serializable]
public class path
{
	public List<tile> Tiles = new List<tile>();

	public CinemachineSmoothPath CameraTrack;
}
