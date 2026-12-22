// Editor-only diagnostic tool for Volcano Rush.
// Run from command line:
//   Unity.exe -batchmode -quit -projectPath <Simulation> -executeMethod VerifyScene.Run
// It opens every scene in Build Settings and writes a report listing:
//   - missing prefabs, missing scripts, missing meshes / materials (broken references)
//   - heaviest meshes (triangles, vertices, source asset)
//   - heaviest textures used by the scenes (size, format, import max size)
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class VerifyScene
{
    const string ReportPath = "C:/ESI/Volcano_Rush/reports/recovered_scene_check.txt";

    public static void Run()
    {
        var sb = new StringBuilder();
        foreach (var s in EditorBuildSettings.scenes)
        {
            if (!s.enabled) continue;
            ReportScene(s.path, sb);
        }
        Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
        File.WriteAllText(ReportPath, sb.ToString());
        Debug.Log("VerifyScene: report written to " + ReportPath);
    }

    static void ReportScene(string path, StringBuilder sb)
    {
        var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        sb.AppendLine("==================== " + path);

        // Every GameObject, including inactive ones.
        var all = Resources.FindObjectsOfTypeAll<GameObject>()
            .Where(g => g.scene == scene).ToList();
        sb.AppendLine("GameObjects: " + all.Count);

        // ---- 1. Broken references ----
        int missingScripts = 0, missingPrefabs = 0, missingMeshes = 0, missingMats = 0;
        var broken = new List<string>();
        foreach (var go in all)
        {
            int ms = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
            if (ms > 0) { missingScripts += ms; broken.Add("missing script x" + ms + " : " + PathOf(go)); }

            if (PrefabUtility.IsPrefabAssetMissing(go) && PrefabUtility.IsOutermostPrefabInstanceRoot(go))
            { missingPrefabs++; broken.Add("missing prefab : " + PathOf(go)); }

            var mf = go.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh == null) { missingMeshes++; broken.Add("missing mesh : " + PathOf(go)); }

            var r = go.GetComponent<Renderer>();
            if (r != null && r.sharedMaterials.Any(m => m == null)) { missingMats++; broken.Add("missing material : " + PathOf(go)); }
        }
        sb.AppendLine($"Missing scripts={missingScripts} prefabs={missingPrefabs} meshes={missingMeshes} materials={missingMats}");
        foreach (var b in broken.Take(60)) sb.AppendLine("  " + b);

        // ---- 2. Heaviest meshes ----
        var meshes = new Dictionary<Mesh, int>(); // mesh -> number of uses
        foreach (var go in all)
        {
            Mesh m = null;
            var mf = go.GetComponent<MeshFilter>();
            if (mf != null) m = mf.sharedMesh;
            var smr = go.GetComponent<SkinnedMeshRenderer>();
            if (smr != null) m = smr.sharedMesh;
            if (m == null) continue;
            meshes[m] = meshes.TryGetValue(m, out var n) ? n + 1 : 1;
        }
        long totalTris = 0;
        sb.AppendLine("Meshes (unique): " + meshes.Count);
        var rows = meshes.Select(kv => new
        {
            mesh = kv.Key, uses = kv.Value,
            tris = TriCount(kv.Key),
            src = AssetDatabase.GetAssetPath(kv.Key)
        }).OrderByDescending(x => (long)x.tris * x.uses).ToList();
        foreach (var x in rows) totalTris += (long)x.tris * x.uses;
        sb.AppendLine("Total triangles drawn (all instances): " + totalTris.ToString("N0"));
        foreach (var x in rows.Take(30))
            sb.AppendLine($"  {x.tris,12:N0} tris  {x.mesh.vertexCount,10:N0} verts  x{x.uses,-3} {x.mesh.name}  <- {x.src}");

        // ---- 3. Heaviest textures the scene depends on ----
        var deps = AssetDatabase.GetDependencies(path, true);
        var texRows = new List<(long bytes, string line)>();
        foreach (var d in deps)
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(d);
            if (tex == null) continue;
            long bytes = UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(tex);
            var ti = AssetImporter.GetAtPath(d) as TextureImporter;
            string imp = ti == null ? "embedded" : $"max={ti.maxTextureSize} comp={ti.textureCompression} crunch={ti.crunchedCompression}";
            texRows.Add((bytes, $"  {bytes / 1e6,8:F1} MB  {tex.width}x{tex.height} {tex.format}  {imp}  {d}"));
        }
        sb.AppendLine("Textures: " + texRows.Count + "  total " + (texRows.Sum(t => t.bytes) / 1e6).ToString("F0") + " MB");
        foreach (var t in texRows.OrderByDescending(t => t.bytes).Take(30)) sb.AppendLine(t.line);

        // Big model files the scene depends on.
        sb.AppendLine("Model files used:");
        foreach (var d in deps.Where(d => d.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase)
                                       || d.EndsWith(".obj", System.StringComparison.OrdinalIgnoreCase)
                                       || d.EndsWith(".blend", System.StringComparison.OrdinalIgnoreCase)))
            sb.AppendLine($"  {new FileInfo(d).Length / 1e6,8:F1} MB  {d}");
        sb.AppendLine();
    }

    static int TriCount(Mesh m)
    {
        long n = 0;
        for (int i = 0; i < m.subMeshCount; i++) n += m.GetIndexCount(i);
        return (int)(n / 3);
    }

    static string PathOf(GameObject go)
    {
        var p = go.name;
        var t = go.transform.parent;
        while (t != null) { p = t.name + "/" + p; t = t.parent; }
        return p;
    }
}
