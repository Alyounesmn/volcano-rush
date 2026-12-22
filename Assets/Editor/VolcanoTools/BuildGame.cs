// Volcano Rush - Windows build script (Editor only).
// Batch mode:
//   Unity.exe -batchmode -quit -projectPath <project> -executeMethod BuildGame.BuildWindows
// Output: C:/ESI/Volcano_Rush/build_optimized/Volcano.exe
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class BuildGame
{
    const string OutDir = "C:/ESI/Volcano_Rush/build_optimized";

    [MenuItem("Volcano Rush/Build Windows")]
    public static void BuildWindows()
    {
        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        // Empty the output folder (not the folder itself: it may be open in a terminal/Explorer).
        if (Directory.Exists(OutDir))
        {
            // Keep Players.json: it holds the players' profiles (names, elo) created in the game.
            foreach (var f in Directory.GetFiles(OutDir))
                if (Path.GetFileName(f) != "Players.json") File.Delete(f);
            foreach (var d in Directory.GetDirectories(OutDir)) Directory.Delete(d, true);
        }

        var options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = OutDir + "/Volcano.exe",
            target = BuildTarget.StandaloneWindows64,
            // LZ4HC: smaller files on disk, still fast to load.
            options = BuildOptions.CompressWithLz4HC
        };
        BuildReport report = BuildPipeline.BuildPlayer(options);
        var s = report.summary;
        Debug.Log($"BuildGame: {s.result} size={s.totalSize / 1e6:F0} MB errors={s.totalErrors} time={s.totalTime}");
        if (s.result != BuildResult.Succeeded) EditorApplication.Exit(1);
    }
}
