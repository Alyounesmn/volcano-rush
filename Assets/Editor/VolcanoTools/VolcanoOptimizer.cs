// Volcano Rush - asset optimiser (Editor only).
//
// Why: the shipped build was ~3.7 GB. 1.7 GB of it were map meshes exported "unwelded"
// (every triangle had its own 3 vertices) with millions of triangles, and ~950 MB were
// uncompressed 4096px textures. This tool fixes that in place:
//   1. Meshes  : weld duplicate vertices, then simplify heavy meshes (QuadricSimplifier.cs).
//                The result is copied INTO the existing mesh asset, so GUID/fileID stay the
//                same and every scene/prefab reference keeps working.
//   2. Textures: cap size (2048, 1024 for cubemaps), DXT compression + Crunch.
//   3. Audio   : Vorbis compression, music streamed from disk instead of loaded in RAM.
//   4. Player  : strip unused mesh channels, vertex compression, low-end friendly quality.
//   5. Scene   : small props (plants, pebbles, wheat...) stop casting shadows and are culled
//                when tiny on screen (LODGroup); GPU instancing on materials.
//
// Run from the menu "Volcano Rush/Optimise All" or in batch mode:
//   Unity.exe -batchmode -quit -projectPath <project> -executeMethod VolcanoOptimizer.RunAll
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering;

public static class VolcanoOptimizer
{
    const string ReportPath = "C:/ESI/Volcano_Rush/reports/optimize_report.txt";

    // Meshes below this triangle count are only welded, never simplified.
    const int SimplifyAboveTris = 20000;
    // Target = BaseTris + Ratio * originalTris  (1.24M tris -> ~130k tris).
    const int BaseTris = 20000;
    const float Ratio = 0.09f;

    static readonly StringBuilder Log = new StringBuilder();

    [MenuItem("Volcano Rush/Optimise All")]
    public static void RunAll()
    {
        Log.Clear();
        Log.AppendLine("Volcano Rush optimiser - " + DateTime.Now);
        try
        {
            AssetDatabase.StartAssetEditing();
            OptimiseTextures();
            OptimiseAudio();
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }
        OptimiseMeshes();
        OptimisePlayerSettings();
        OptimiseMaterials();
        OptimiseScene("Assets/Scenes/Game Scene.unity");
        OptimiseLighting("Assets/Scenes/Game Scene.unity");
        AssetDatabase.SaveAssets();
        Write();
    }

    [MenuItem("Volcano Rush/Optimise Meshes Only")]
    public static void RunMeshes()
    {
        Log.Clear();
        OptimiseMeshes();
        AssetDatabase.SaveAssets();
        Write();
    }

    static void Write()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
        File.AppendAllText(ReportPath, Log.ToString()); // append: keep the history of every run
        Debug.Log("VolcanoOptimizer: report written to " + ReportPath);
    }

    // ------------------------------------------------------------------ meshes
    static void OptimiseMeshes()
    {
        Log.AppendLine("\n== Meshes");
        var guids = AssetDatabase.FindAssets("t:Mesh", new[] { "Assets/Mesh" });
        long trisBefore = 0, trisAfter = 0, vertsBefore = 0, vertsAfter = 0;
        int done = 0;
        foreach (var guid in guids)
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.EndsWith(".asset")) continue; // only standalone mesh assets (not FBX sub-assets)
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null || !mesh.isReadable) continue;

            int tris0 = TriCount(mesh), verts0 = mesh.vertexCount;
            trisBefore += tris0; vertsBefore += verts0;

            // Only heavy meshes are touched. Small props keep their original (hand-made) shading.
            // "Combined Mesh" assets are Unity static-batching output shared by many renderers.
            if (tris0 <= SimplifyAboveTris || mesh.name.StartsWith("Combined Mesh"))
            { trisAfter += tris0; vertsAfter += verts0; continue; }
            Debug.Log($"VolcanoOptimizer: simplifying {mesh.name} ({tris0:N0} tris)");

            Mesh result = Weld(mesh);
            int trisW = TriCount(result);
            if (trisW > SimplifyAboveTris)
            {
                int target = Mathf.Min(trisW, BaseTris + Mathf.RoundToInt(Ratio * trisW));
                result = Simplify(result, (float)target / trisW);
            }

            int tris1 = TriCount(result), verts1 = result.vertexCount;
            // Only replace if we actually saved something meaningful.
            if (verts1 < verts0 * 0.9f || tris1 < tris0 * 0.9f)
            {
                result.name = mesh.name;
                result.RecalculateBounds();
                result.UploadMeshData(false);
                EditorUtility.CopySerialized(result, mesh); // same asset -> same GUID/fileID
                EditorUtility.SetDirty(mesh);
                Log.AppendLine($"  {mesh.name,-28} tris {tris0,10:N0} -> {tris1,9:N0}   verts {verts0,10:N0} -> {verts1,9:N0}");
                trisAfter += tris1; vertsAfter += verts1;
                done++;
                // Save as we go so a crash does not lose everything, and free memory.
                if (done % 10 == 0) { AssetDatabase.SaveAssets(); Resources.UnloadUnusedAssets(); GC.Collect(); }
            }
            else { trisAfter += tris0; vertsAfter += verts0; }
            UnityEngine.Object.DestroyImmediate(result);
        }
        Log.AppendLine($"  TOTAL tris {trisBefore:N0} -> {trisAfter:N0}, verts {vertsBefore:N0} -> {vertsAfter:N0}, meshes changed {done}");
    }

    static int TriCount(Mesh m)
    {
        long n = 0;
        for (int i = 0; i < m.subMeshCount; i++) n += m.GetIndexCount(i);
        return (int)(n / 3);
    }

    // Merge vertices that share position, normal and UV0 (quantised). Unwelded meshes from the
    // GLB/SketchUp exports have 3 vertices per triangle; welding alone divides vertex count ~3-6x
    // and lets the simplifier see connected surfaces.
    static Mesh Weld(Mesh src)
    {
        var pos = src.vertices;
        var nrm = src.normals;
        var uv = src.uv;
        var uv2 = src.uv2;
        var col = src.colors32;
        var tan = src.tangents;
        bool hasN = nrm.Length == pos.Length, hasUV = uv.Length == pos.Length, hasUV2 = uv2.Length == pos.Length;
        bool hasC = col.Length == pos.Length, hasT = tan.Length == pos.Length;

        var map = new Dictionary<(int, int, int, int, int, int, int, int), int>(pos.Length / 3);
        var remap = new int[pos.Length];
        var nP = new List<Vector3>(); var nN = new List<Vector3>(); var nU = new List<Vector2>();
        var nU2 = new List<Vector2>(); var nC = new List<Color32>(); var nT = new List<Vector4>();
        const float qp = 10000f, qu = 10000f;
        for (int i = 0; i < pos.Length; i++)
        {
            var p = pos[i];
            var n = hasN ? nrm[i] : Vector3.zero;
            var u = hasUV ? uv[i] : Vector2.zero;
            // Normals are NOT part of the key: flat-shaded exports give every face its own
            // normal, which would keep all triangles disconnected. Normals are recomputed later.
            var key = (Mathf.RoundToInt(p.x * qp), Mathf.RoundToInt(p.y * qp), Mathf.RoundToInt(p.z * qp),
                       0, 0, 0,
                       Mathf.RoundToInt(u.x * qu), Mathf.RoundToInt(u.y * qu));
            if (!map.TryGetValue(key, out int idx))
            {
                idx = nP.Count;
                map[key] = idx;
                nP.Add(p);
                if (hasN) nN.Add(n);
                if (hasUV) nU.Add(u);
                if (hasUV2) nU2.Add(uv2[i]);
                if (hasC) nC.Add(col[i]);
                if (hasT) nT.Add(tan[i]);
            }
            remap[i] = idx;
        }

        var dst = new Mesh { indexFormat = nP.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        dst.SetVertices(nP);
        if (hasN) dst.SetNormals(nN);
        if (hasUV) dst.SetUVs(0, nU);
        if (hasUV2) dst.SetUVs(1, nU2);
        if (hasC) dst.SetColors(nC);
        if (hasT) dst.SetTangents(nT);
        dst.subMeshCount = src.subMeshCount;
        for (int s = 0; s < src.subMeshCount; s++)
        {
            var idx = src.GetIndices(s);
            for (int i = 0; i < idx.Length; i++) idx[i] = remap[idx[i]];
            dst.SetIndices(idx, src.GetTopology(s), s);
        }
        dst.bounds = src.bounds;
        return dst;
    }

    static Mesh Simplify(Mesh src, float quality)
    {
        // Borders and UV seams are preserved by QuadricSimplifier itself.
        var m =QuadricSimplifier.Simplify(src, Mathf.Max(100, Mathf.RoundToInt(TriCount(src) * Mathf.Clamp01(quality))));
        UnityEngine.Object.DestroyImmediate(src);
        return m;
    }

    // ---------------------------------------------------------------- lighting
    // Measured on Intel Iris Xe: two directional lights with soft shadows at "Ultra" doubled the
    // work (38.8M triangles/frame, 120 ms CPU). Shadows off alone gave 8 -> 17 FPS.
    [MenuItem("Volcano Rush/Optimise Lighting")]
    public static void RunLighting()
    {
        Log.Clear();
        OptimiseLighting("Assets/Scenes/Game Scene.unity");
        AssetDatabase.SaveAssets();
        Write();
    }

    // ------------------------------------------------------------------- sky
    // Enviro 3 (sky, clouds, fog) is a paid asset: its shaders are compiled in the build and
    // cannot be recovered (AssetRipper exports empty "dummy" shaders), so its full-screen effect
    // painted the whole screen white. Replace it with Unity's built-in procedural sky, the scene's
    // own sun light, a 3-colour ambient light and a light distance fog. Also cheaper on simple PCs.
    const string SkyMatPath = "Assets/Material/VolcanoRush_ProceduralSky.mat";

    [MenuItem("Volcano Rush/Replace Enviro Sky")]
    public static void RunSky()
    {
        Log.Clear();
        ReplaceEnviro("Assets/Scenes/Game Scene.unity", true);
        ReplaceEnviro("Assets/Scenes/Main Menu.unity", false);
        AssetDatabase.SaveAssets();
        Write();
    }

    static bool IsEnviroShader(Material m) =>
        m != null && m.shader != null && (m.shader.name.StartsWith("Enviro") || m.shader.name.StartsWith("Hidden/Enviro"));

    static void ReplaceEnviro(string scenePath, bool newSky)
    {
        Log.AppendLine("\n== Sky " + scenePath);
        var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

        int comps = 0, objs = 0;
        foreach (var b in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (b == null) continue;
            var t = b.GetType();
            if ((t.Namespace ?? "").StartsWith("Enviro") || t.Name.StartsWith("Enviro"))
            {
                if (b.enabled) { b.enabled = false; comps++; }
                Log.AppendLine($"  disabled {t.FullName} on '{b.gameObject.name}'");
            }
        }
        // Weather particles / lightning that use Enviro's (empty) shaders.
        foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (r.sharedMaterials.Any(IsEnviroShader) && r.gameObject.activeSelf)
            { r.gameObject.SetActive(false); objs++; Log.AppendLine($"  hid '{r.gameObject.name}' (Enviro shader)"); }

        if (newSky)
        {
            var sky = AssetDatabase.LoadAssetAtPath<Material>(SkyMatPath);
            if (sky == null)
            {
                sky = new Material(Shader.Find("Skybox/Procedural"));
                AssetDatabase.CreateAsset(sky, SkyMatPath);
            }
            sky.SetFloat("_SunDisk", 2);              // high quality sun disk
            sky.SetFloat("_SunSize", 0.035f);
            sky.SetFloat("_SunSizeConvergence", 6f);
            sky.SetFloat("_AtmosphereThickness", 0.9f);
            sky.SetColor("_SkyTint", new Color(0.50f, 0.56f, 0.66f));
            sky.SetColor("_GroundColor", new Color(0.36f, 0.33f, 0.30f));
            sky.SetFloat("_Exposure", 1.25f);
            EditorUtility.SetDirty(sky);
            RenderSettings.skybox = sky;

            Light sun = null;
            foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (l.type == LightType.Directional && (sun == null || l.name.Contains("Sun") || l.intensity > sun.intensity)) sun = l;
            if (sun != null)
            {
                RenderSettings.sun = sun;
                sun.gameObject.SetActive(true);
                sun.enabled = true;
                // Enviro drove the sun every frame; give it a pleasant fixed afternoon light.
                sun.color = new Color(1f, 0.95f, 0.86f);
                sun.intensity = Mathf.Clamp(sun.intensity, 1.1f, 1.4f);
                if (Vector3.Dot(sun.transform.forward, Vector3.down) < 0.35f)
                    sun.transform.rotation = Quaternion.Euler(50f, -35f, 0f);   // was below the horizon
                Log.AppendLine($"  sun '{sun.name}' intensity={sun.intensity} rot={sun.transform.eulerAngles}");
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.58f, 0.64f, 0.74f);
            RenderSettings.ambientEquatorColor = new Color(0.46f, 0.44f, 0.40f);
            RenderSettings.ambientGroundColor = new Color(0.22f, 0.20f, 0.17f);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;

            // Light haze far away only, scaled to the size of the map.
            var b = new Bounds();
            bool init = false;
            foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (r.bounds.size.magnitude < 20f) continue;
                if (!init) { b = r.bounds; init = true; } else b.Encapsulate(r.bounds);
            }
            float d = init ? b.size.magnitude : 1000f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.74f, 0.80f, 0.88f);
            RenderSettings.fogStartDistance = d * 0.9f;
            RenderSettings.fogEndDistance = d * 3f;
            Log.AppendLine($"  map size {d:F0} -> fog {RenderSettings.fogStartDistance:F0}..{RenderSettings.fogEndDistance:F0}");

            foreach (var cam in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (cam.targetTexture != null) continue;
                cam.clearFlags = CameraClearFlags.Skybox;
                if (cam.farClipPlane < d * 3f) cam.farClipPlane = d * 3f;
                Log.AppendLine($"  camera '{cam.name}' clear=Skybox far={cam.farClipPlane:F0}");
            }
        }
        Log.AppendLine($"  Enviro components disabled: {comps}, objects hidden: {objs}");
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    // Display + threading: native resolution, resizable window, multithreaded rendering
    // (the game is CPU-bound by ~3500 draw calls on simple PCs), nicer anti-aliasing on High+.
    [MenuItem("Volcano Rush/Optimise Player & Display")]
    public static void RunPlayer()
    {
        Log.Clear();
        Log.AppendLine("\n== Player & Display");
        PlayerSettings.defaultIsNativeResolution = true;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        PlayerSettings.graphicsJobs = true;
        Log.AppendLine($"  native resolution, FullScreenWindow, resizable, graphicsJobs={PlayerSettings.graphicsJobs}");

        var names = QualitySettings.names;
        int current = QualitySettings.GetQualityLevel();
        for (int i = 0; i < names.Length; i++)
        {
            QualitySettings.SetQualityLevel(i, false);
            switch (names[i])
            {
                case "High": QualitySettings.antiAliasing = 2; QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable; break;
                case "Very High":
                case "Ultra": QualitySettings.antiAliasing = 4; QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable; break;
                default: QualitySettings.antiAliasing = 0; break;
            }
            Log.AppendLine($"  {names[i],-10} MSAA={QualitySettings.antiAliasing} aniso={QualitySettings.anisotropicFiltering}");
        }
        QualitySettings.SetQualityLevel(current, false);
        AssetDatabase.SaveAssets();
        Write();
    }

    static void OptimiseLighting(string scenePath)
    {
        Log.AppendLine("\n== Lighting");
        // 1. Quality levels: only one per-pixel light everywhere, cheaper shadows.
        //    (index: 0 Very Low, 1 Low, 2 Medium, 3 High, 4 Very High, 5 Ultra)
        var names = QualitySettings.names;
        int current = QualitySettings.GetQualityLevel();
        for (int i = 0; i < names.Length; i++)
        {
            QualitySettings.SetQualityLevel(i, false);
            QualitySettings.pixelLightCount = 1;
            switch (names[i])
            {
                case "Very Low":
                case "Low":
                    QualitySettings.shadows = ShadowQuality.Disable; break;
                case "Medium":
                    QualitySettings.shadows = ShadowQuality.HardOnly;
                    QualitySettings.shadowResolution = ShadowResolution.Low;
                    QualitySettings.shadowCascades = 1;
                    QualitySettings.shadowDistance = 50; break;
                case "High":
                    QualitySettings.shadows = ShadowQuality.All;
                    QualitySettings.shadowResolution = ShadowResolution.Medium;
                    QualitySettings.shadowCascades = 2;
                    QualitySettings.shadowDistance = 80; break;
                default: // Very High / Ultra keep their look, but no second pixel light
                    break;
            }
            Log.AppendLine($"  {names[i],-10} pixelLights={QualitySettings.pixelLightCount} shadows={QualitySettings.shadows} cascades={QualitySettings.shadowCascades} dist={QualitySettings.shadowDistance}");
        }
        QualitySettings.SetQualityLevel(current, false);

        // Default quality for PC builds = High (AutoQuality.cs drops to Medium on integrated GPUs).
        var qsAsset = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0];
        var so = new SerializedObject(qsAsset);
        var map = so.FindProperty("m_PerPlatformDefaultQuality");
        for (int i = 0; i < map.arraySize; i++)
        {
            var e = map.GetArrayElementAtIndex(i);
            if (e.FindPropertyRelative("first").stringValue == "Standalone")
                e.FindPropertyRelative("second").intValue = Array.IndexOf(names, "High");
        }
        so.ApplyModifiedPropertiesWithoutUndo();

        // 2. Scene: only the main sun casts shadows; the weak fill light becomes a cheap vertex light.
        var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (l.type != LightType.Directional) continue;
            bool isSun = l.name.Contains("Sun");
            if (!isSun)
            {
                l.shadows = LightShadows.None;
                l.renderMode = LightRenderMode.ForceVertex;
            }
            Log.AppendLine($"  light '{l.name}' intensity={l.intensity} shadows={l.shadows} mode={l.renderMode}");
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    // --------------------------------------------------------------- materials
    static void OptimiseMaterials()
    {
        int n = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/Material" }))
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            if (m == null || m.enableInstancing) continue;
            m.enableInstancing = true; // ignored by shaders without instancing support
            EditorUtility.SetDirty(m);
            n++;
        }
        Log.AppendLine($"\n== Materials\n  GPU instancing enabled on {n} materials");
    }

    // ------------------------------------------------------------------- scene
    // Small, very repeated props (plants, pebbles, wheat, NPC crowds) cost a lot in shadow
    // passes and draw calls but are invisible from far away. Turn their shadows off and cull
    // them when they cover less than ~1.5% of the screen height.
    static void OptimiseScene(string scenePath)
    {
        Log.AppendLine("\n== Scene " + scenePath);
        var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        int shadowsOff = 0, lods = 0;
        foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;
            float size = r.bounds.size.magnitude;
            bool small = size < 3f && TriCount(mf.sharedMesh) < 4000;
            if (!small) continue;
            if (r.shadowCastingMode != ShadowCastingMode.Off) { r.shadowCastingMode = ShadowCastingMode.Off; shadowsOff++; }
            if (r.GetComponentInParent<LODGroup>() == null && r.GetComponent<LODGroup>() == null)
            {
                var g = r.gameObject.AddComponent<LODGroup>();
                g.SetLODs(new[] { new LOD(0.015f, new Renderer[] { r }) });
                g.RecalculateBounds();
                lods++;
            }
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Log.AppendLine($"  small props: shadows off {shadowsOff}, LOD culling added {lods}");
    }

    // ------------------------------------------------------------------- LODs
    // Trees, houses, rocks...: the overview cameras (intro, junctions) see thousands of them at
    // full detail (~15 M triangles). Give each one an LODGroup:
    //   LOD0 = original mesh while it is bigger than 8 % of the screen height,
    //   LOD1 = a copy simplified to ~25 % of its triangles (QuadricSimplifier) when smaller,
    //   culled below 0.6 % of the screen height (a few pixels).
    // One simplified mesh per distinct mesh, saved in Assets/Mesh/LOD. Safe to run again.
    [MenuItem("Volcano Rush/Add LODs to props")]
    public static void RunLods()
    {
        Log.Clear();
        const string scenePath = "Assets/Scenes/Game Scene.unity";
        Log.AppendLine("\n== LODs " + scenePath);
        var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        Directory.CreateDirectory("Assets/Mesh/LOD");
        var cache = new Dictionary<Mesh, Mesh>();
        int groups = 0, withLod1 = 0, animated = 0;
        long trisBefore = 0, trisLod1 = 0;
        foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (r.GetComponentInParent<LODGroup>(true) != null) continue;
            if ((r.gameObject.hideFlags & HideFlags.DontSave) != 0) continue;   // generated at runtime
            var mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;
            var mesh = mf.sharedMesh;
            int tris = TriCount(mesh);
            float size = r.bounds.size.magnitude;
            if (tris < 300 || size < 1.5f || size > 80f) continue;
            if (r.GetComponentInParent<Animator>(true) != null) { animated++; continue; } // cinematics, characters

            if (!cache.TryGetValue(mesh, out var low))
            {
                low = null;
                if (tris >= 600)
                {
                    var s = QuadricSimplifier.Simplify(mesh, Mathf.Max(150, tris / 4));
                    if (s != null && TriCount(s) < tris * 0.6f)
                    {
                        s.name = mesh.name + "_LOD1";
                        string safe = string.Concat(mesh.name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
                        string path = AssetDatabase.GenerateUniqueAssetPath($"Assets/Mesh/LOD/{safe}_LOD1.asset");
                        AssetDatabase.CreateAsset(s, path);
                        var so = new SerializedObject(s);               // GPU only: no CPU copy in the build
                        so.FindProperty("m_IsReadable").boolValue = false;
                        so.ApplyModifiedPropertiesWithoutUndo();
                        low = s;
                    }
                }
                cache[mesh] = low;
            }

            var g = r.gameObject.AddComponent<LODGroup>();
            if (low != null)
            {
                var child = new GameObject(r.gameObject.name + "_LOD1");
                child.transform.SetParent(r.transform, false);
                child.layer = r.gameObject.layer;
                GameObjectUtility.SetStaticEditorFlags(child, GameObjectUtility.GetStaticEditorFlags(r.gameObject));
                child.AddComponent<MeshFilter>().sharedMesh = low;
                var cr = child.AddComponent<MeshRenderer>();
                cr.sharedMaterials = r.sharedMaterials;
                cr.shadowCastingMode = r.shadowCastingMode;
                cr.receiveShadows = r.receiveShadows;
                g.SetLODs(new[] { new LOD(0.08f, new Renderer[] { r }), new LOD(0.006f, new Renderer[] { cr }) });
                withLod1++;
                trisLod1 += TriCount(low);
            }
            else
            {
                g.SetLODs(new[] { new LOD(0.006f, new Renderer[] { r }) });
                trisLod1 += tris;
            }
            g.RecalculateBounds();
            groups++;
            trisBefore += tris;
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Log.AppendLine($"  LODGroups added: {groups} ({withLod1} with a simplified LOD1, {cache.Values.Count(m => m != null)} distinct LOD1 meshes)");
        Log.AppendLine($"  skipped (animated): {animated}");
        Log.AppendLine($"  triangles of these props: full {trisBefore:N0} -> far away {trisLod1:N0}");
        Write();
    }

    // ---------------------------------------------------------------- textures
    static void OptimiseTextures()
    {
        Log.AppendLine("\n== Textures");
        int changed = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:Texture", new[] { "Assets" }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) continue;
            if (ti.textureType == TextureImporterType.GUI || path.Contains("/Editor/")) continue;
            // TextMeshPro font atlases must stay uncompressed and readable (dynamic glyphs).
            if (path.Contains(" Atlas") || path.Contains("SDF")) continue;

            bool isCube = ti.textureShape == TextureImporterShape.TextureCube;
            bool isSprite = ti.textureType == TextureImporterType.Sprite;
            int cap = isCube ? 1024 : isSprite ? 2048 : 2048;
            bool dirty = false;
            if (ti.maxTextureSize > cap) { ti.maxTextureSize = cap; dirty = true; }
            if (ti.textureCompression == TextureImporterCompression.Uncompressed && !isSprite)
            { ti.textureCompression = TextureImporterCompression.Compressed; dirty = true; }
            // Crunch shrinks the build a lot; skip sprites/UI (pixel art would get blurry).
            ti.GetSourceTextureWidthAndHeight(out int w, out int h);
            if (!isSprite && !ti.crunchedCompression && Mathf.Max(w, h) >= 1024)
            { ti.crunchedCompression = true; ti.compressionQuality = 50; dirty = true; }
            if (ti.isReadable && !path.Contains("/Resources/")) { ti.isReadable = false; dirty = true; }
            if (dirty) { ti.SaveAndReimport(); changed++; }
        }
        Log.AppendLine($"  importers changed: {changed}");
    }

    // ------------------------------------------------------------------- audio
    static void OptimiseAudio()
    {
        Log.AppendLine("\n== Audio");
        int changed = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets" }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            if (!(AssetImporter.GetAtPath(path) is AudioImporter ai)) continue;
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            var s = ai.defaultSampleSettings;
            bool longClip = clip != null && clip.length > 15f; // music / ambience
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = longClip ? 0.5f : 0.7f;
            s.loadType = longClip ? AudioClipLoadType.Streaming : AudioClipLoadType.CompressedInMemory;
            ai.defaultSampleSettings = s;
            ai.forceToMono = !longClip; // sound effects do not need stereo
            ai.SaveAndReimport();
            changed++;
        }
        Log.AppendLine($"  clips changed: {changed}");
    }

    // ------------------------------------------------------------ player/quality
    static void OptimisePlayerSettings()
    {
        Log.AppendLine("\n== Player / Quality");
        PlayerSettings.stripUnusedMeshComponents = true;
        PlayerSettings.gpuSkinning = true;
        EditorUserBuildSettings.SetPlatformSettings("Standalone", "CompressWithLz4HC", "true");
        PlayerSettings.SetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.Standalone, ManagedStrippingLevel.Low);

        // Default to a lighter quality level for low-end PCs: shadows closer, fewer pixel lights.
        var names = QualitySettings.names;
        Log.AppendLine("  quality levels: " + string.Join(", ", names));
        for (int i = 0; i < names.Length; i++)
        {
            QualitySettings.SetQualityLevel(i, false);
            QualitySettings.shadowDistance = Mathf.Min(QualitySettings.shadowDistance, 80f);
            QualitySettings.lodBias = Mathf.Min(QualitySettings.lodBias, 1f);
            QualitySettings.vSyncCount = 1; // caps FPS to the screen, avoids burning the GPU
        }
        Log.AppendLine("  strip mesh channels, LZ4HC build compression, shadows <= 80m, vsync on");
    }
}
