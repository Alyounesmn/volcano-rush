using System.Collections.Generic;
using System.Linq;
using Cinemachine;
using UnityEngine;
using UnityEngine.Splines;

public class PathSystem : MonoBehaviour
{
	public List<path> Paths;

	public SplineContainer splineContainer;

	public Track_Container trackContainer;

	[Header("Remove from Linkknots")]
	public SplineKnotIndex knotToRemove;

	[Header("Add Link Knot")]
	public SplineKnotIndex sourceKnotToLink;

	public SplineKnotIndex targetKnotToLink;

	public void RemoveFromLinkknots(SplineKnotIndex knotToRemove)
	{
		if (splineContainer == null)
		{
			Debug.LogWarning("SplineContainer is not assigned.");
			return;
		}
		KnotLinkCollection knotLinkCollection = splineContainer.KnotLinkCollection;
		if (knotLinkCollection.TryGetKnotLinks(knotToRemove, out var linkedKnots))
		{
			foreach (SplineKnotIndex item in linkedKnots)
			{
				_ = item;
				knotLinkCollection.Unlink(knotToRemove);
			}
			return;
		}
		Debug.LogWarning("No links found for the given knot.");
	}

	public void AddLinkKnot(SplineKnotIndex sourceKnot, SplineKnotIndex targetKnot)
	{
		if (splineContainer == null)
		{
			Debug.LogWarning("SplineContainer is not assigned.");
			return;
		}
		splineContainer.KnotLinkCollection.Link(sourceKnot, targetKnot);
		Spline spline = splineContainer.Splines[sourceKnot.Spline];
		splineContainer.Splines[targetKnot.Spline].SetKnot(value: spline.Knots.ElementAt(sourceKnot.Knot), index: targetKnot.Knot);
	}

	public void RectifyTiles()
	{
		Paths = new List<path>();
		foreach (Transform item in base.transform)
		{
			if (!item.name.StartsWith("Path"))
			{
				continue;
			}
			path path2 = new path();
			foreach (Transform item2 in item)
			{
				tile component = item2.GetComponent<tile>();
				if (component != null)
				{
					path2.Tiles.Add(component);
				}
			}
			string n = "Track" + item.name.Substring(4);
			Transform transform2 = base.transform.Find(n);
			if (transform2 != null)
			{
				CinemachineSmoothPath component2 = transform2.GetComponent<CinemachineSmoothPath>();
				path2.CameraTrack = component2;
			}
			else
			{
				Debug.LogWarning("No track found for " + item.name);
			}
			Paths.Add(path2);
		}
	}

	public void instantiateTiles()
	{
		Paths = new List<path>();
		GameObject gameObject = new GameObject("Temporary Prefab");
		int num = 0;
		gameObject.AddComponent<tile>();
		foreach (Spline spline in splineContainer.Splines)
		{
			GameObject gameObject2 = new GameObject("Path" + num);
			int num2 = 0;
			gameObject2.transform.parent = base.transform;
			path path2 = new path();
			foreach (BezierKnot knot in spline.Knots)
			{
				GameObject gameObject3 = Object.Instantiate(gameObject, GetKnotPosition(splineContainer, knot), knot.Rotation);
				gameObject3.name = "Tile" + num2;
				num2++;
				gameObject3.transform.parent = gameObject2.transform;
				path2.Tiles.Add(gameObject3.GetComponent<tile>());
			}
			path2.CameraTrack = trackContainer.Track[num];
			Paths.Add(path2);
			num++;
		}
		Object.DestroyImmediate(gameObject);
	}

	public Vector3 GetKnotPosition(SplineContainer container, BezierKnot knot)
	{
		return container.transform.TransformPoint(knot.Position);
	}

	public void PlaceAllTilesOnKnots()
	{
		if (splineContainer == null || Paths == null)
		{
			Debug.LogWarning("SplineContainer or Paths is not assigned.");
			return;
		}
		for (int i = 0; i < Paths.Count; i++)
		{
			if (i >= splineContainer.Splines.Count)
			{
				Debug.LogWarning($"No spline for path index {i}");
				continue;
			}
			Spline spline = splineContainer.Splines[i];
			path path2 = Paths[i];
			for (int j = 0; j < path2.Tiles.Count; j++)
			{
				if (j >= spline.Knots.Count())
				{
					Debug.LogWarning($"Not enough knots in spline {i} for tile {j}");
					continue;
				}
				BezierKnot bezierKnot = spline.Knots.ElementAt(j);
				tile obj = path2.Tiles[j];
				obj.transform.position = splineContainer.transform.TransformPoint(bezierKnot.Position);
				obj.transform.rotation = bezierKnot.Rotation;
			}
		}
	}
}
