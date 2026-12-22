// Small quadric-error mesh simplifier (Editor only), written for Volcano Rush.
//
// Algorithm: Garland & Heckbert quadric error metric, in the fast iterative style of
// "Fast Quadric Mesh Simplification" (Sven Forstmann). Simplifications made here:
//   * Half-edge collapse: an edge (a,b) collapses onto a or b (the cheaper one). No new
//     vertex is invented, so UVs/colors of the kept vertex stay exact.
//   * Border vertices (on an edge used by one triangle) never move. After welding by
//     position+UV, UV seams and mesh outlines are borders, so textures do not smear and
//     islands/bridges keep their silhouette.
//   * Triangles keep their submesh index, so materials stay correct.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public static class QuadricSimplifier
{
    struct SymQ // symmetric 4x4 matrix stored as 10 doubles
    {
        public double m0, m1, m2, m3, m4, m5, m6, m7, m8, m9;
        public static SymQ Plane(double a, double b, double c, double d) => new SymQ
        {
            m0 = a * a, m1 = a * b, m2 = a * c, m3 = a * d,
            m4 = b * b, m5 = b * c, m6 = b * d,
            m7 = c * c, m8 = c * d,
            m9 = d * d
        };
        public void Add(in SymQ o)
        {
            m0 += o.m0; m1 += o.m1; m2 += o.m2; m3 += o.m3; m4 += o.m4;
            m5 += o.m5; m6 += o.m6; m7 += o.m7; m8 += o.m8; m9 += o.m9;
        }
        public double Error(Vector3 p)
        {
            double x = p.x, y = p.y, z = p.z;
            return m0 * x * x + 2 * m1 * x * y + 2 * m2 * x * z + 2 * m3 * x
                 + m4 * y * y + 2 * m5 * y * z + 2 * m6 * y
                 + m7 * z * z + 2 * m8 * z + m9;
        }
    }

    class Tri { public int v0, v1, v2, sub; public double e0, e1, e2, emin; public bool deleted, dirty; public Vector3 n; }
    struct Ref { public int tid, tvert; }

    /// <summary>Returns a simplified copy of <paramref name="src"/> with about targetTris triangles.</summary>
    public static Mesh Simplify(Mesh src, int targetTris, double aggressiveness = 7.0, int maxIterations = 100)
    {
        var pos = src.vertices;
        int vc = pos.Length;
        var Q = new SymQ[vc];
        var border = new bool[vc];
        var tstart = new int[vc];
        var tcount = new int[vc];
        var vdead = new bool[vc];

        var tris = new List<Tri>();
        for (int s = 0; s < src.subMeshCount; s++)
        {
            if (src.GetTopology(s) != MeshTopology.Triangles) continue;
            var idx = src.GetIndices(s);
            for (int i = 0; i < idx.Length; i += 3)
                tris.Add(new Tri { v0 = idx[i], v1 = idx[i + 1], v2 = idx[i + 2], sub = s });
        }
        int startCount = tris.Count;
        if (targetTris >= startCount) return UnityEngine.Object.Instantiate(src);

        var refs = new List<Ref>(startCount * 3);
        var deleted0 = new List<bool>();
        var deleted1 = new List<bool>();

        // --- initial quadrics and borders ---
        foreach (var t in tris)
        {
            Vector3 p0 = pos[t.v0], p1 = pos[t.v1], p2 = pos[t.v2];
            var n = Vector3.Cross(p1 - p0, p2 - p0);
            float len = n.magnitude;
            n = len > 1e-20f ? n / len : Vector3.up;
            t.n = n;
            var q = SymQ.Plane(n.x, n.y, n.z, -Vector3.Dot(n, p0));
            Q[t.v0].Add(q); Q[t.v1].Add(q); Q[t.v2].Add(q);
        }
        UpdateRefs(tris, refs, tstart, tcount, vc);
        MarkBorders(tris, refs, tstart, tcount, border, vc);
        foreach (var t in tris) ComputeTriError(t, pos, Q, border);

        int deletedTris = 0;
        for (int iter = 0; iter < maxIterations; iter++)
        {
            if (startCount - deletedTris <= targetTris) break;
            if (iter % 5 == 0) { Compact(tris); UpdateRefs(tris, refs, tstart, tcount, vc); }
            foreach (var t in tris) t.dirty = false;

            double threshold = 1e-9 * Math.Pow(iter + 3, aggressiveness);
            for (int ti = 0; ti < tris.Count; ti++)
            {
                var t = tris[ti];
                if (t.deleted || t.dirty || t.emin > threshold) continue;
                for (int j = 0; j < 3; j++)
                {
                    double ej = j == 0 ? t.e0 : j == 1 ? t.e1 : t.e2;
                    if (ej > threshold) continue;
                    int a = V(t, j), b = V(t, (j + 1) % 3);
                    if (border[a] || border[b]) continue;

                    // Half-edge collapse: keep 'keep', remove 'gone'.
                    var qab = Q[a]; qab.Add(Q[b]);
                    double ea = qab.Error(pos[a]), eb = qab.Error(pos[b]);
                    int keep = ea <= eb ? a : b, gone = keep == a ? b : a;
                    Vector3 p = pos[keep];

                    Flags(deleted0, tcount[gone]); Flags(deleted1, tcount[keep]);
                    if (Flipped(p, gone, keep, tris, refs, tstart, tcount, pos, deleted0)) continue;
                    if (Flipped(p, keep, gone, tris, refs, tstart, tcount, pos, deleted1)) continue;

                    Q[keep] = qab;
                    int tstartNew = refs.Count;
                    deletedTris += UpdateTris(keep, gone, tris, refs, tstart, tcount, deleted0, pos, Q, border);
                    deletedTris += UpdateTris(keep, keep, tris, refs, tstart, tcount, deleted1, pos, Q, border);
                    int added = refs.Count - tstartNew;
                    tstart[keep] = tstartNew;
                    tcount[keep] = added;
                    vdead[gone] = true;
                    break;
                }
                if (startCount - deletedTris <= targetTris) break;
            }
        }
        Compact(tris);
        return Build(src, tris);
    }

    static int V(Tri t, int j) => j == 0 ? t.v0 : j == 1 ? t.v1 : t.v2;
    static void SetV(Tri t, int j, int v) { if (j == 0) t.v0 = v; else if (j == 1) t.v1 = v; else t.v2 = v; }

    static void Flags(List<bool> l, int n) { l.Clear(); for (int i = 0; i < n; i++) l.Add(false); }

    static void ComputeTriError(Tri t, Vector3[] pos, SymQ[] Q, bool[] border)
    {
        t.e0 = EdgeError(t.v0, t.v1, pos, Q, border);
        t.e1 = EdgeError(t.v1, t.v2, pos, Q, border);
        t.e2 = EdgeError(t.v2, t.v0, pos, Q, border);
        t.emin = Math.Min(t.e0, Math.Min(t.e1, t.e2));
    }

    static double EdgeError(int a, int b, Vector3[] pos, SymQ[] Q, bool[] border)
    {
        if (border[a] || border[b]) return double.MaxValue;
        var q = Q[a]; q.Add(Q[b]);
        return Math.Min(q.Error(pos[a]), q.Error(pos[b]));
    }

    // Would moving vertex i0 (whose edge partner is i1) to p flip or degenerate any triangle?
    static bool Flipped(Vector3 p, int i0, int i1, List<Tri> tris, List<Ref> refs, int[] tstart, int[] tcount, Vector3[] pos, List<bool> deleted)
    {
        for (int k = 0; k < tcount[i0]; k++)
        {
            var r = refs[tstart[i0] + k];
            var t = tris[r.tid];
            if (t.deleted) continue;
            int s = r.tvert;
            int id1 = V(t, (s + 1) % 3), id2 = V(t, (s + 2) % 3);
            if (id1 == i1 || id2 == i1) { deleted[k] = true; continue; }
            Vector3 d1 = (pos[id1] - p), d2 = (pos[id2] - p);
            float l1 = d1.magnitude, l2 = d2.magnitude;
            if (l1 < 1e-12f || l2 < 1e-12f) return true;
            d1 /= l1; d2 /= l2;
            if (Mathf.Abs(Vector3.Dot(d1, d2)) > 0.999f) return true;
            var n = Vector3.Cross(d1, d2).normalized;
            deleted[k] = false;
            if (Vector3.Dot(n, t.n) < 0.2f) return true;
        }
        return false;
    }

    static int UpdateTris(int keep, int vtx, List<Tri> tris, List<Ref> refs, int[] tstart, int[] tcount, List<bool> deleted, Vector3[] pos, SymQ[] Q, bool[] border)
    {
        int removed = 0;
        for (int k = 0; k < tcount[vtx]; k++)
        {
            var r = refs[tstart[vtx] + k];
            var t = tris[r.tid];
            if (t.deleted) continue;
            if (deleted[k]) { t.deleted = true; removed++; continue; }
            SetV(t, r.tvert, keep);
            t.dirty = true;
            Vector3 p0 = pos[t.v0], p1 = pos[t.v1], p2 = pos[t.v2];
            var n = Vector3.Cross(p1 - p0, p2 - p0);
            float len = n.magnitude;
            if (len > 1e-20f) t.n = n / len;
            ComputeTriError(t, pos, Q, border);
            refs.Add(r);
        }
        return removed;
    }

    static void Compact(List<Tri> tris) => tris.RemoveAll(t => t.deleted);

    static void UpdateRefs(List<Tri> tris, List<Ref> refs, int[] tstart, int[] tcount, int vc)
    {
        Array.Clear(tcount, 0, vc);
        foreach (var t in tris) { tcount[t.v0]++; tcount[t.v1]++; tcount[t.v2]++; }
        int acc = 0;
        for (int i = 0; i < vc; i++) { tstart[i] = acc; acc += tcount[i]; tcount[i] = 0; }
        refs.Clear();
        for (int i = 0; i < acc; i++) refs.Add(default);
        for (int ti = 0; ti < tris.Count; ti++)
        {
            var t = tris[ti];
            for (int j = 0; j < 3; j++)
            {
                int v = V(t, j);
                refs[tstart[v] + tcount[v]] = new Ref { tid = ti, tvert = j };
                tcount[v]++;
            }
        }
    }

    // A vertex is on a border if one of its edges is used by exactly one triangle.
    static void MarkBorders(List<Tri> tris, List<Ref> refs, int[] tstart, int[] tcount, bool[] border, int vc)
    {
        var count = new Dictionary<int, int>();
        for (int v = 0; v < vc; v++)
        {
            if (tcount[v] == 0) continue;
            count.Clear();
            for (int k = 0; k < tcount[v]; k++)
            {
                var t = tris[refs[tstart[v] + k].tid];
                for (int j = 0; j < 3; j++)
                {
                    int o = V(t, j);
                    if (o == v) continue;
                    count[o] = count.TryGetValue(o, out int c) ? c + 1 : 1;
                }
            }
            foreach (var kv in count) if (kv.Value == 1) { border[v] = true; break; }
        }
    }

    static Mesh Build(Mesh src, List<Tri> tris)
    {
        // Keep only vertices still used, remap indices.
        int vc = src.vertexCount;
        var remap = new int[vc];
        for (int i = 0; i < vc; i++) remap[i] = -1;
        var order = new List<int>();
        foreach (var t in tris)
            foreach (var v in new[] { t.v0, t.v1, t.v2 })
                if (remap[v] < 0) { remap[v] = order.Count; order.Add(v); }

        var dst = new Mesh { indexFormat = order.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        var pos = src.vertices; var uv = src.uv; var uv2 = src.uv2; var col = src.colors32;
        dst.SetVertices(Pick(pos, order));
        if (uv.Length == vc) dst.SetUVs(0, Pick(uv, order));
        if (uv2.Length == vc) dst.SetUVs(1, Pick(uv2, order));
        if (col.Length == vc) dst.SetColors(Pick(col, order));

        dst.subMeshCount = src.subMeshCount;
        for (int s = 0; s < src.subMeshCount; s++)
        {
            var idx = new List<int>();
            foreach (var t in tris)
                if (t.sub == s) { idx.Add(remap[t.v0]); idx.Add(remap[t.v1]); idx.Add(remap[t.v2]); }
            dst.SetTriangles(idx, s, false);
        }
        dst.RecalculateNormals();
        if (src.tangents.Length == vc && uv.Length == vc) dst.RecalculateTangents();
        dst.RecalculateBounds();
        return dst;
    }

    static List<T> Pick<T>(T[] a, List<int> order)
    {
        var l = new List<T>(order.Count);
        foreach (var i in order) l.Add(a[i]);
        return l;
    }
}
