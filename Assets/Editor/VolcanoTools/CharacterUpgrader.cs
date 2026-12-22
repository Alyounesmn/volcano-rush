using System.Collections.Generic;
using System.Linq;
using System.Text;
using Unity.Collections;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// Volcano Rush - ULTRA characters (editor side).
//
// Build() makes a refined copy of every mesh of the 4 heroes (Knight, Witch, Jester, Werewolf) and saves
// it in Assets/Resources/ultra/. The blocky "construction blocks" style is kept: the shapes and the
// silhouettes do not change. What changes:
//  1. Bevels: every sharp edge (more than 30 degrees between two faces) gets a thin band whose normals
//     turn from one face to the other, like a rounded edge on a toy block. The light now catches the
//     edges (the triangle is inset by a fixed width, 1% of the character's height, and the band around
//     the inset triangle carries the bent normals).
//  2. Smooth facets: edges that were split but are almost flat (under 30 degrees, low-poly curves such as
//     the hat or the head) are smoothed; edges that were already smooth stay as they were.
//  3. Ambient occlusion: for every vertex, 40 rays against the whole character (in its bind pose) give
//     how hidden it is (under the hat, between the legs, under the armour plates). Stored in the vertex
//     colour alpha.
//  4. Rest position (uv3): the position of the vertex in the bind pose, divided by the character's height,
//     so the shader can add a fine material grain that does not swim while the character moves.
// CharacterLook (runtime) swaps the meshes and the materials on High and Ultra quality; Low and Medium
// keep the original ones. Run again with:  Unity.exe -batchmode -quit -executeMethod CharacterUpgrader.Build
public static class CharacterUpgrader
{
	public static readonly string[] Prefabs = { "Assets/GameObject/knight.prefab", "Assets/GameObject/witch.prefab", "Assets/GameObject/jester.prefab", "Assets/GameObject/werewolf.prefab" };

	private const string OutDir = "Assets/Resources/ultra";

	private const float BevelOfHeight = 0.01f;      // bevel width = 1% of the character's height

	private const float HardAngle = 30f;            // degrees

	private const int AoRays = 40;

	private const float AoDistance = 0.15f;         // of the character's height

	// Hits closer than this (of the character's height) are ignored: the small grooves of the low-poly muscles
	// (Werewolf) would otherwise turn into dark stripes. Larger hollows (armpits, between the legs, under the hat)
	// keep their occlusion.
	private const float AoSkip = 0.02f;

	public static string Key(Mesh m)
	{
		return Sanitize(m.name) + "_" + m.vertexCount;
	}

	private static string Sanitize(string s)
	{
		StringBuilder sb = new StringBuilder();
		foreach (char c in s)
		{
			sb.Append(char.IsLetterOrDigit(c) ? c : '_');
		}
		return sb.ToString();
	}

	public static void Build()
	{
		if (!AssetDatabase.IsValidFolder(OutDir))
		{
			AssetDatabase.CreateFolder("Assets/Resources", "ultra");
		}
		StringBuilder log = new StringBuilder();
		foreach (string path in Prefabs)
		{
			GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
			GameObject go = Object.Instantiate(prefab);
			go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
			try
			{
				BuildCharacter(go, path, log);
			}
			finally
			{
				Object.DestroyImmediate(go);
			}
		}
		AssetDatabase.SaveAssets();
		AssetDatabase.Refresh();
		Debug.Log("CharacterUpgrader: done\n" + log);
	}

	private class Part
	{
		public Renderer r;

		public Mesh src;

		public Matrix4x4 bind;      // mesh space -> character space (bind pose, character height = 10)
	}

	private static void BuildCharacter(GameObject go, string path, StringBuilder log)
	{
		Renderer[] rs = go.GetComponentsInChildren<Renderer>(true).Where((Renderer r) => !(r is ParticleSystemRenderer)).ToArray();
		Bounds b = rs[0].bounds;
		foreach (Renderer r in rs)
		{
			b.Encapsulate(r.bounds);
		}
		float worldH = b.size.y;
		SkinnedMeshRenderer main = go.GetComponentsInChildren<SkinnedMeshRenderer>(true).OrderByDescending((SkinnedMeshRenderer s) => s.bones.Length).FirstOrDefault();
		// Everything is measured in a space where the character is 10 units tall (good for the physics).
		float k = 10f / worldH;
		Matrix4x4 toChar = Matrix4x4.Scale(Vector3.one * k) * Matrix4x4.Translate(-new Vector3(b.center.x, b.min.y, b.center.z));
		List<Part> parts = new List<Part>();
		foreach (Renderer r in rs)
		{
			Mesh m = r is SkinnedMeshRenderer smr ? smr.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
			if (m == null)
			{
				continue;
			}
			parts.Add(new Part { r = r, src = m, bind = toChar * BindMatrix(r, main) });
		}
		// The occluder for the ambient occlusion: all the original meshes together, bind pose.
		List<Vector3> ov = new List<Vector3>();
		List<int> ot = new List<int>();
		foreach (Part p in parts)
		{
			Vector3[] v = p.src.vertices;
			int baseIndex = ov.Count;
			foreach (Vector3 x in v)
			{
				ov.Add(p.bind.MultiplyPoint3x4(x));
			}
			for (int s = 0; s < p.src.subMeshCount; s++)
			{
				if (p.src.GetTopology(s) != MeshTopology.Triangles)
				{
					continue;
				}
				foreach (int i in p.src.GetTriangles(s))
				{
					ot.Add(baseIndex + i);
				}
			}
		}
		Mesh occ = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
		occ.SetVertices(ov);
		occ.SetTriangles(ot, 0);
		GameObject occGo = new GameObject("AO occluder");
		MeshCollider mc = occGo.AddComponent<MeshCollider>();
		mc.sharedMesh = occ;
		Physics.SyncTransforms();
		bool oldBack = Physics.queriesHitBackfaces;
		Physics.queriesHitBackfaces = true;      // thin parts (capes, hat brims) hide from both sides
		try
		{
			foreach (Part p in parts)
			{
				float scale = p.bind.lossyScale.x;
				float bevel = BevelOfHeight * 10f / Mathf.Max(1e-8f, scale);   // in mesh units
				Mesh dst = Refine(p.src, bevel, out int inset, out int hard);
				if (dst == null)
				{
					log.AppendLine($"  {p.src.name}: skipped (not triangles)");
					continue;
				}
				BakeAo(dst, p.bind);
				string file = OutDir + "/" + Key(p.src) + ".asset";
				AssetDatabase.DeleteAsset(file);
				AssetDatabase.CreateAsset(dst, file);
				// Not readable from scripts in the game: only the GPU copy is kept in memory.
				SerializedObject so = new SerializedObject(dst);
				so.FindProperty("m_IsReadable").boolValue = false;
				so.ApplyModifiedPropertiesWithoutUndo();
				int t0 = Tris(p.src);
				int t1 = Tris(dst);
				log.AppendLine($"  {path} {p.src.name}: {t0} -> {t1} triangles ({inset} bevelled, {hard} hard edges), {p.src.vertexCount} -> {dst.vertexCount} vertices -> {file}, {LastAo}");
			}
		}
		finally
		{
			Physics.queriesHitBackfaces = oldBack;
			Object.DestroyImmediate(occGo);
			Object.DestroyImmediate(occ);
		}
	}

	private static int Tris(Mesh m)
	{
		int n = 0;
		for (int s = 0; s < m.subMeshCount; s++)
		{
			n += (int)m.GetIndexCount(s) / 3;
		}
		return n;
	}

	// Mesh space -> world, in the bind pose (T-pose) for skinned meshes and the meshes held by their bones.
	private static Matrix4x4 BindMatrix(Renderer r, SkinnedMeshRenderer main)
	{
		if (r is SkinnedMeshRenderer smr)
		{
			return smr.transform.localToWorldMatrix;
		}
		if (main != null)
		{
			Transform[] bones = main.bones;
			Matrix4x4[] bp = main.sharedMesh.bindposes;
			for (Transform t = r.transform.parent; t != null; t = t.parent)
			{
				int i = System.Array.IndexOf(bones, t);
				if (i >= 0 && i < bp.Length)
				{
					Matrix4x4 boneBind = main.transform.localToWorldMatrix * bp[i].inverse;
					return boneBind * (t.worldToLocalMatrix * r.transform.localToWorldMatrix);
				}
			}
		}
		return r.transform.localToWorldMatrix;
	}

	// ======================================================================
	// Bevels and smoothing
	// ======================================================================

	private static Mesh Refine(Mesh src, float bevel, out int insetCount, out int hardCount)
	{
		insetCount = 0;
		hardCount = 0;
		for (int s = 0; s < src.subMeshCount; s++)
		{
			if (src.GetTopology(s) != MeshTopology.Triangles)
			{
				return null;
			}
		}
		Vector3[] V = src.vertices;
		Vector3[] N = src.normals;
		if (N == null || N.Length != V.Length)
		{
			Mesh tmp = Object.Instantiate(src);
			tmp.RecalculateNormals();
			N = tmp.normals;
			Object.DestroyImmediate(tmp);
		}
		Vector2[] UV = src.uv;
		bool hasUv = UV != null && UV.Length == V.Length;
		BoneWeight[] BW = src.boneWeights;
		bool hasBw = BW != null && BW.Length == V.Length;
		Color[] C = src.colors;
		bool hasC = C != null && C.Length == V.Length;
		int subCount = src.subMeshCount;
		List<int> triV = new List<int>();
		List<int> triS = new List<int>();
		for (int s = 0; s < subCount; s++)
		{
			int[] t = src.GetTriangles(s);
			for (int i = 0; i + 2 < t.Length; i += 3)
			{
				triV.Add(t[i]);
				triV.Add(t[i + 1]);
				triV.Add(t[i + 2]);
				triS.Add(s);
			}
		}
		int T = triS.Count;
		// Weld the positions (the mesh is split along hard edges and UV seams).
		float diag = Mathf.Max(1e-6f, src.bounds.size.magnitude);
		float eps = diag * 2e-5f;
		Dictionary<Vector3Int, int> cell = new Dictionary<Vector3Int, int>();
		int[] pid = new int[V.Length];
		for (int i = 0; i < V.Length; i++)
		{
			Vector3Int key = new Vector3Int(Mathf.RoundToInt(V[i].x / eps), Mathf.RoundToInt(V[i].y / eps), Mathf.RoundToInt(V[i].z / eps));
			if (!cell.TryGetValue(key, out int id))
			{
				id = cell.Count;
				cell[key] = id;
			}
			pid[i] = id;
		}
		Vector3[] fn = new Vector3[T];
		float[] area = new float[T];
		float[] ang = new float[T * 3];
		bool[] bad = new bool[T];
		for (int t = 0; t < T; t++)
		{
			Vector3 a = V[triV[t * 3]];
			Vector3 b = V[triV[t * 3 + 1]];
			Vector3 c = V[triV[t * 3 + 2]];
			Vector3 cr = Vector3.Cross(b - a, c - a);
			area[t] = cr.magnitude * 0.5f;
			bad[t] = area[t] < diag * diag * 1e-12f || pid[triV[t * 3]] == pid[triV[t * 3 + 1]] || pid[triV[t * 3 + 1]] == pid[triV[t * 3 + 2]] || pid[triV[t * 3]] == pid[triV[t * 3 + 2]];
			fn[t] = bad[t] ? Vector3.up : cr / (area[t] * 2f);
			ang[t * 3] = Vector3.Angle(b - a, c - a) * Mathf.Deg2Rad;
			ang[t * 3 + 1] = Vector3.Angle(c - b, a - b) * Mathf.Deg2Rad;
			ang[t * 3 + 2] = Vector3.Angle(a - c, b - c) * Mathf.Deg2Rad;
		}
		// Edges between welded positions.
		Dictionary<long, List<int>> edges = new Dictionary<long, List<int>>();
		for (int t = 0; t < T; t++)
		{
			if (bad[t])
			{
				continue;
			}
			for (int e = 0; e < 3; e++)
			{
				long key = EdgeKey(pid[triV[t * 3 + e]], pid[triV[t * 3 + (e + 1) % 3]]);
				if (!edges.TryGetValue(key, out List<int> list))
				{
					list = new List<int>(2);
					edges[key] = list;
				}
				list.Add(t * 3 + e);
			}
		}
		// Soft edges join the corners around a position into smoothing groups.
		int[] parent = new int[T * 3];
		for (int i = 0; i < parent.Length; i++)
		{
			parent[i] = i;
		}
		int[] neighbour = Enumerable.Repeat(-1, T * 3).ToArray();     // triangle across each edge (if hard)
		float cosHard = Mathf.Cos(HardAngle * Mathf.Deg2Rad);
		foreach (List<int> list in edges.Values)
		{
			if (list.Count != 2)
			{
				continue;
			}
			int e1 = list[0];
			int e2 = list[1];
			int t1 = e1 / 3;
			int t2 = e2 / 3;
			int pa = pid[triV[e1]];
			int pb = pid[triV[t1 * 3 + (e1 % 3 + 1) % 3]];
			int c1a = Corner(t1, pa, triV, pid);
			int c1b = Corner(t1, pb, triV, pid);
			int c2a = Corner(t2, pa, triV, pid);
			int c2b = Corner(t2, pb, triV, pid);
			if (c1a < 0 || c1b < 0 || c2a < 0 || c2b < 0)
			{
				continue;
			}
			bool wasSmooth = Vector3.Dot(N[triV[c1a]], N[triV[c2a]]) > 0.9995f && Vector3.Dot(N[triV[c1b]], N[triV[c2b]]) > 0.9995f;
			bool flat = Vector3.Dot(fn[t1], fn[t2]) > cosHard;
			if (wasSmooth || flat)
			{
				Union(parent, c1a, c2a);
				Union(parent, c1b, c2b);
			}
			else
			{
				neighbour[e1] = t2;
				neighbour[e2] = t1;
				hardCount++;
			}
		}
		// Normal of every smoothing group (angle-weighted average of the original normals).
		Dictionary<int, Vector3> group = new Dictionary<int, Vector3>();
		for (int c = 0; c < T * 3; c++)
		{
			if (bad[c / 3])
			{
				continue;
			}
			int root = Find(parent, c);
			group.TryGetValue(root, out Vector3 sum);
			group[root] = sum + N[triV[c]].normalized * Mathf.Max(1e-4f, ang[c]);
		}
		Vector3[] cn = new Vector3[T * 3];
		for (int c = 0; c < T * 3; c++)
		{
			cn[c] = bad[c / 3] ? N[triV[c]] : group[Find(parent, c)].normalized;
		}
		// Output.
		List<Vector3> oV = new List<Vector3>();
		List<Vector3> oN = new List<Vector3>();
		List<Vector2> oUv = new List<Vector2>();
		List<BoneWeight> oBw = new List<BoneWeight>();
		List<Color> oC = new List<Color>();
		List<int>[] oT = new List<int>[subCount];
		for (int s = 0; s < subCount; s++)
		{
			oT[s] = new List<int>();
		}
		Dictionary<(int, int, int, int), int> reuse = new Dictionary<(int, int, int, int), int>();
		int Corner3(int src0, Vector3 n)
		{
			(int, int, int, int) key = (src0, Mathf.RoundToInt(n.x * 2000f), Mathf.RoundToInt(n.y * 2000f), Mathf.RoundToInt(n.z * 2000f));
			if (reuse.TryGetValue(key, out int idx))
			{
				return idx;
			}
			idx = oV.Count;
			oV.Add(V[src0]);
			oN.Add(n);
			oUv.Add(hasUv ? UV[src0] : Vector2.zero);
			oBw.Add(hasBw ? BW[src0] : default(BoneWeight));
			oC.Add(hasC ? C[src0] : Color.white);
			reuse[key] = idx;
			return idx;
		}
		int Inner(int t, Vector3 bary)
		{
			int i0 = triV[t * 3];
			int i1 = triV[t * 3 + 1];
			int i2 = triV[t * 3 + 2];
			int idx = oV.Count;
			oV.Add(V[i0] * bary.x + V[i1] * bary.y + V[i2] * bary.z);
			oN.Add((cn[t * 3] * bary.x + cn[t * 3 + 1] * bary.y + cn[t * 3 + 2] * bary.z).normalized);
			oUv.Add(hasUv ? UV[i0] * bary.x + UV[i1] * bary.y + UV[i2] * bary.z : Vector2.zero);
			oBw.Add(hasBw ? Blend(BW[i0], BW[i1], BW[i2], bary) : default(BoneWeight));
			oC.Add(hasC ? C[i0] * bary.x + C[i1] * bary.y + C[i2] * bary.z : Color.white);
			return idx;
		}
		for (int t = 0; t < T; t++)
		{
			List<int> tl = oT[triS[t]];
			bool hasHard = neighbour[t * 3] >= 0 || neighbour[t * 3 + 1] >= 0 || neighbour[t * 3 + 2] >= 0;
			Vector3 a = V[triV[t * 3]];
			Vector3 b = V[triV[t * 3 + 1]];
			Vector3 c = V[triV[t * 3 + 2]];
			float la = (b - c).magnitude;
			float lb = (c - a).magnitude;
			float lc = (a - b).magnitude;
			float per = la + lb + lc;
			float inradius = per > 0f ? 2f * area[t] / per : 0f;
			if (bad[t] || !hasHard || inradius < bevel * 0.35f)
			{
				for (int k = 0; k < 3; k++)
				{
					tl.Add(Corner3(triV[t * 3 + k], cn[t * 3 + k]));
				}
				continue;
			}
			insetCount++;
			// Inset triangle: scaled around the incentre, so each side moves inwards by the same width.
			Vector3 inc = new Vector3(la, lb, lc) / per;
			float s = Mathf.Max(0.25f, 1f - bevel / inradius);
			int[] inner = new int[3];
			for (int k = 0; k < 3; k++)
			{
				Vector3 e = k == 0 ? new Vector3(1f, 0f, 0f) : (k == 1 ? new Vector3(0f, 1f, 0f) : new Vector3(0f, 0f, 1f));
				inner[k] = Inner(t, e * s + inc * (1f - s));
			}
			tl.Add(inner[0]);
			tl.Add(inner[1]);
			tl.Add(inner[2]);
			// One band per side; on a hard side the outer normals are half-way to the next face.
			for (int k = 0; k < 3; k++)
			{
				int k2 = (k + 1) % 3;
				int nb = neighbour[t * 3 + k];
				Vector3 ni = cn[t * 3 + k];
				Vector3 nj = cn[t * 3 + k2];
				if (nb >= 0)
				{
					int ci = Corner(nb, pid[triV[t * 3 + k]], triV, pid);
					int cj = Corner(nb, pid[triV[t * 3 + k2]], triV, pid);
					if (ci >= 0 && cj >= 0)
					{
						ni = (ni + cn[ci]).normalized;
						nj = (nj + cn[cj]).normalized;
					}
				}
				int oi = Corner3(triV[t * 3 + k], ni);
				int oj = Corner3(triV[t * 3 + k2], nj);
				tl.Add(oi);
				tl.Add(oj);
				tl.Add(inner[k2]);
				tl.Add(oi);
				tl.Add(inner[k2]);
				tl.Add(inner[k]);
			}
		}
		Mesh dst = new Mesh { name = src.name + "_ultra" };
		dst.indexFormat = oV.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
		dst.SetVertices(oV);
		dst.SetNormals(oN);
		if (hasUv)
		{
			dst.SetUVs(0, oUv);
		}
		dst.SetColors(oC);
		dst.subMeshCount = subCount;
		for (int s = 0; s < subCount; s++)
		{
			dst.SetTriangles(oT[s], s, calculateBounds: false);
		}
		if (hasBw)
		{
			dst.boneWeights = oBw.ToArray();
			dst.bindposes = src.bindposes;
		}
		dst.RecalculateBounds();
		return dst;
	}

	private static long EdgeKey(int a, int b)
	{
		return a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
	}

	private static int Corner(int t, int p, List<int> triV, int[] pid)
	{
		for (int k = 0; k < 3; k++)
		{
			if (pid[triV[t * 3 + k]] == p)
			{
				return t * 3 + k;
			}
		}
		return -1;
	}

	private static int Find(int[] parent, int x)
	{
		while (parent[x] != x)
		{
			parent[x] = parent[parent[x]];
			x = parent[x];
		}
		return x;
	}

	private static void Union(int[] parent, int a, int b)
	{
		a = Find(parent, a);
		b = Find(parent, b);
		if (a != b)
		{
			parent[b] = a;
		}
	}

	private static BoneWeight Blend(BoneWeight a, BoneWeight b, BoneWeight c, Vector3 bary)
	{
		Dictionary<int, float> w = new Dictionary<int, float>();
		void Add(BoneWeight x, float f)
		{
			void One(int i, float v)
			{
				if (v > 0f)
				{
					w.TryGetValue(i, out float o);
					w[i] = o + v * f;
				}
			}
			One(x.boneIndex0, x.weight0);
			One(x.boneIndex1, x.weight1);
			One(x.boneIndex2, x.weight2);
			One(x.boneIndex3, x.weight3);
		}
		Add(a, bary.x);
		Add(b, bary.y);
		Add(c, bary.z);
		KeyValuePair<int, float>[] top = w.OrderByDescending((KeyValuePair<int, float> kv) => kv.Value).Take(4).ToArray();
		float sum = top.Sum((KeyValuePair<int, float> kv) => kv.Value);
		if (sum <= 0f)
		{
			return a;
		}
		BoneWeight r = default(BoneWeight);
		if (top.Length > 0) { r.boneIndex0 = top[0].Key; r.weight0 = top[0].Value / sum; }
		if (top.Length > 1) { r.boneIndex1 = top[1].Key; r.weight1 = top[1].Value / sum; }
		if (top.Length > 2) { r.boneIndex2 = top[2].Key; r.weight2 = top[2].Value / sum; }
		if (top.Length > 3) { r.boneIndex3 = top[3].Key; r.weight3 = top[3].Value / sum; }
		return r;
	}

	// ======================================================================
	// Ambient occlusion and rest position
	// ======================================================================

	private static string LastAo = "";

	private static void BakeAo(Mesh m, Matrix4x4 bind)
	{
		Vector3[] v = m.vertices;
		Vector3[] n = m.normals;
		Color[] col = m.colors;
		Matrix4x4 nrm = bind.inverse.transpose;
		// Directions spread over the hemisphere (Fibonacci), more of them near the normal (cosine weighted).
		Vector3[] dirs = new Vector3[AoRays];
		for (int i = 0; i < AoRays; i++)
		{
			float u = (i + 0.5f) / AoRays;
			float r = Mathf.Sqrt(u);
			float phi = i * 2.39996323f;
			dirs[i] = new Vector3(r * Mathf.Cos(phi), Mathf.Sqrt(1f - u), r * Mathf.Sin(phi));
		}
		int count = v.Length * AoRays;
		NativeArray<RaycastCommand> cmds = new NativeArray<RaycastCommand>(count, Allocator.TempJob);
		NativeArray<RaycastHit> hits = new NativeArray<RaycastHit>(count, Allocator.TempJob);
		Vector3[] pos = new Vector3[v.Length];
		QueryParameters qp = new QueryParameters(~0, false, QueryTriggerInteraction.Ignore, true);
		for (int i = 0; i < v.Length; i++)
		{
			Vector3 p = bind.MultiplyPoint3x4(v[i]);
			Vector3 nn = nrm.MultiplyVector(n[i]).normalized;
			pos[i] = p;
			Quaternion q = Quaternion.FromToRotation(Vector3.up, nn);
			Vector3 start = p + nn * 0.03f;
			for (int j = 0; j < AoRays; j++)
			{
				Vector3 d = q * dirs[j];
				cmds[i * AoRays + j] = new RaycastCommand(start + d * (AoSkip * 10f), d, qp, (AoDistance - AoSkip) * 10f);
			}
		}
		RaycastCommand.ScheduleBatch(cmds, hits, 256, 1).Complete();
		Vector3[] rest = new Vector3[v.Length];
		float aoSum = 0f;
		int aoDark = 0;
		for (int i = 0; i < v.Length; i++)
		{
			float occ = 0f;
			for (int j = 0; j < AoRays; j++)
			{
				RaycastHit h = hits[i * AoRays + j];
				if (h.colliderInstanceID != 0)
				{
					occ += 1f - Mathf.Clamp01((h.distance + AoSkip * 10f) / (AoDistance * 10f));
				}
			}
			occ /= AoRays;
			Color c = col.Length == v.Length ? col[i] : Color.white;
			c.a = Mathf.Clamp(1f - occ * 1.6f, 0.2f, 1f);
			col[i] = c;
			aoSum += c.a;
			if (c.a < 0.6f)
			{
				aoDark++;
			}
			rest[i] = pos[i] / 10f;       // character height = 1
		}
		cmds.Dispose();
		hits.Dispose();
		LastAo = $"AO mean {aoSum / Mathf.Max(1, v.Length):0.00}, {100f * aoDark / Mathf.Max(1, v.Length):0.0}% of vertices under 0.6";
		m.colors = col;
		m.SetUVs(3, rest);
	}

	// ======================================================================
	// Report
	// ======================================================================

	public static void Report()
	{
		StringBuilder sb = new StringBuilder();
		foreach (string path in Prefabs)
		{
			GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
			GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
			go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
			Bounds b = new Bounds();
			bool first = true;
			foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
			{
				if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
			}
			sb.AppendLine($"== {path} scale={go.transform.localScale} bounds size={b.size} center={b.center}");
			foreach (MonoBehaviour mb in go.GetComponentsInChildren<MonoBehaviour>(true)) sb.AppendLine($"   script {mb.GetType().Name} on {mb.name}");
			foreach (Animator a in go.GetComponentsInChildren<Animator>(true))
			{
				sb.AppendLine($"   animator on {a.name} avatar={a.avatar} ctrl={a.runtimeAnimatorController}");
				AnimatorController ac = a.runtimeAnimatorController as AnimatorController;
				if (ac != null)
					foreach (var layer in ac.layers)
						sb.AppendLine("     states: " + string.Join(", ", layer.stateMachine.states.Select(s => s.state.name + "(" + (s.state.motion != null ? (s.state.motion is AnimationClip c ? c.length.ToString("0.00") + "s" + (c.isLooping ? " loop" : "") : "tree") : "-") + ")")));
			}
			foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
			{
				Mesh m = r is SkinnedMeshRenderer smr ? smr.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
				string kind = r.GetType().Name;
				if (m == null) { sb.AppendLine($"   {kind} {r.name}: no mesh"); continue; }
				sb.AppendLine($"   {kind} {r.name} mesh={m.name} key={Key(m)} v={m.vertexCount} t={Tris(m)} sub={m.subMeshCount} bw={m.boneWeights.Length > 0} lossy={r.transform.lossyScale.x:0.00000} bsize={r.bounds.size}");
				foreach (Material mat in r.sharedMaterials)
				{
					if (mat == null) { sb.AppendLine("      mat null"); continue; }
					Color c = mat.HasProperty("_Color") ? mat.color : Color.magenta;
					sb.AppendLine($"      mat {mat.name} color=#{ColorUtility.ToHtmlStringRGB(c)} gloss={(mat.HasProperty("_Glossiness") ? mat.GetFloat("_Glossiness") : -1):0.00}");
				}
			}
			Object.DestroyImmediate(go);
		}
		System.IO.File.WriteAllText("C:/ESI/Volcano_Rush/_tests/char_report.txt", sb.ToString());
		Debug.Log("CharacterUpgrader: report written");
	}
}
