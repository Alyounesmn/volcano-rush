// Volcano Rush - builds the Question assets from questions_v2.txt, questions_v3.txt and questions_v4.txt (same folder).
// Batch:  Unity.exe -batchmode -quit -projectPath <project> -executeMethod QuizImporter.Import
// Output: Assets/Resources/questions/<category>/<category>_<level>_<nn>.asset
// (the game loads them with Resources.LoadAll("Questions/<category>")).
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class QuizImporter
{
    static readonly string[] Sources = { "Assets/Editor/VolcanoTools/Quiz/questions_v2.txt", "Assets/Editor/VolcanoTools/Quiz/questions_v3.txt",
                                        "Assets/Editor/VolcanoTools/Quiz/questions_v4.txt" };
    const string OutRoot = "Assets/Resources/questions";
    static readonly int[] Difficulty = { 2, 5, 8 };   // easy, medium, hard -> Question._difficulty

    [MenuItem("Volcano Rush/Import Questions")]
    public static void Import()
    {
        var lines = Sources.Where(File.Exists).SelectMany(File.ReadAllLines).Where(l => l.Trim().Length > 0 && !l.StartsWith("#")).ToArray();
        var counts = new System.Collections.Generic.Dictionary<string, int>();
        foreach (var line in lines)
        {
            var p = line.Split('|').Select(s => s.Trim()).ToArray();
            if (p.Length != 7) { Debug.LogError("QuizImporter: bad line: " + line); continue; }
            string cat = p[0];
            int level = int.Parse(p[1]);
            Directory.CreateDirectory($"{OutRoot}/{cat}");
            counts[cat] = counts.TryGetValue(cat, out var c) ? c + 1 : 1;
            if (p.Skip(3).Any(a => a.Length == 0) || p.Skip(3).Distinct().Count() != 4) { Debug.LogError("QuizImporter: empty or repeated answer: " + line); continue; }

            // Shuffle the 4 answers with a fixed seed: same result at every import.
            var answers = new[] { p[3], p[4], p[5], p[6] };
            var rng = new System.Random(p[2].GetHashCode() & 0x7fffffff);
            var order = Enumerable.Range(0, 4).OrderBy(_ => rng.Next()).ToArray();
            var shuffled = order.Select(i => answers[i]).ToArray();
            int right = System.Array.IndexOf(order, 0);

            var q = Question.Create(p[2], shuffled, right, Difficulty[level], NormalQuizManager.TimerForLevel(level));
            string path = $"{OutRoot}/{cat}/{cat}_{level}_{counts[cat]:00}.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(q, path);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("QuizImporter: " + string.Join(", ", counts.Select(kv => $"{kv.Key}={kv.Value}")));
    }
}
