using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;

namespace SashimiBoy.EditorTools
{
    public static class Stage04ChartAuthoring
    {
        public const string ChartPath = "Assets/_SashimiBoy/Data/Generated/Stage04PlayableChart.asset";
        public const string MusicPath = "Assets/_SashimiBoy/Audio/Music/Stage_04_Mullet/mullet.wav";
        public const string AnalysisPath = "Docs/Development/STAGE04_RHYTHM_ANALYSIS.json";
        [Serializable] private sealed class Anchor { public int eighthIndex; public double timeMs; public double eighthPeriodMs; }
        [Serializable] private sealed class Input
        {
            public float bpm; public int analysisVersion; public string sourceSha256;
            public double sourceDurationSeconds; public long sourceBytes;
            public Stage03PhaseChart[] phases; public Anchor[] tempoAnchors; public double[] beatTimesMs;
        }

        // No scene loading or regeneration. The scene authoring owner binds the
        // returned derived asset to the unchanged Stage03Chart serialized field.
        public static Stage04Chart BuildChart()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play mode first.");
            if (new FileInfo(MusicPath).Length != Stage04Chart.SourceBytes || FileHash(MusicPath) != Stage04Chart.MulletSourceSha256)
                throw new InvalidDataException("Stage4 WAV is not the exact approved raw source.");
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(MusicPath);
            var compiled = Compile(File.ReadAllText(AnalysisPath), clip);
            compiled.name = Path.GetFileNameWithoutExtension(ChartPath);
            try
            {
                var existing = AssetDatabase.LoadAssetAtPath<Stage04Chart>(ChartPath);
                if (existing == null)
                {
                    if (File.Exists(ChartPath)) throw new InvalidOperationException("Refusing to replace a different chart asset type.");
                    AssetDatabase.CreateAsset(compiled, ChartPath); existing = compiled; compiled = null;
                }
                else
                {
                    EditorUtility.CopySerialized(compiled, existing);
                    existing.Validate(); EditorUtility.SetDirty(existing);
                }
                AssetDatabase.SaveAssets(); return existing;
            }
            finally { if (compiled != null) UnityEngine.Object.DestroyImmediate(compiled); }
        }

        // Side-effect-free asset compilation entry for focused EditMode checks.
        public static Stage04Chart Compile(string json, AudioClip music)
        {
            var input = JsonUtility.FromJson<Input>(json);
            if (input == null || input.sourceSha256 != Stage04Chart.MulletSourceSha256 ||
                input.sourceBytes != Stage04Chart.SourceBytes || input.sourceDurationSeconds != Stage04Chart.SourceDurationSeconds ||
                input.analysisVersion != Stage04Chart.AnalysisVersion || input.bpm != Stage04Chart.NominalBpm)
                throw new InvalidDataException("Unapproved Stage4 analysis/source header.");
            double[] beats = CompileTempoMap(input.tempoAnchors);
            if (input.beatTimesMs == null || !input.beatTimesMs.SequenceEqual(beats))
                throw new InvalidDataException("Stored Stage4 map differs from deterministic anchor compilation.");
            var chart = ScriptableObject.CreateInstance<Stage04Chart>();
            try
            {
                chart.bpm = input.bpm; chart.analysisVersion = input.analysisVersion; chart.sourceSha256 = input.sourceSha256;
                chart.phases = input.phases; chart.music = music; chart.beatTimesMs = beats; chart.firstGridBeatSeconds = beats[0] / 1000d;
                chart.Validate(); return chart;
            }
            catch { UnityEngine.Object.DestroyImmediate(chart); throw; }
        }

        private static double[] CompileTempoMap(Anchor[] anchors)
        {
            if (anchors == null || anchors.Length != 8) throw new InvalidDataException("Eight measured Stage4 tempo anchors required.");
            for (int i = 0; i < anchors.Length; i++)
                if (anchors[i] == null || !Finite(anchors[i].timeMs) || !Finite(anchors[i].eighthPeriodMs) ||
                    anchors[i].eighthPeriodMs < 250d || anchors[i].eighthPeriodMs > 325d || anchors[i].timeMs < 0 ||
                    anchors[i].eighthIndex < -1000 || anchors[i].eighthIndex > 1000 ||
                    anchors[i].timeMs >= Stage04Chart.SourceDurationSeconds * 1000d ||
                    (i > 0 && (anchors[i].eighthIndex <= anchors[i - 1].eighthIndex || anchors[i].timeMs <= anchors[i - 1].timeMs)))
                    throw new InvalidDataException("Invalid Stage4 measured tempo anchor.");
            var first = anchors[0]; var last = anchors[anchors.Length - 1];
            int from = first.eighthIndex + (int)Math.Ceiling(-first.timeMs / first.eighthPeriodMs);
            int to = last.eighthIndex + (int)Math.Floor((Stage04Chart.SourceDurationSeconds * 1000d - last.timeMs) / last.eighthPeriodMs);
            if (to - from < 600 || to - from > 800) throw new InvalidDataException("Invalid Stage4 pulse count.");
            var result = new List<double>();
            for (int pulse = from; pulse <= to; pulse++)
            {
                // Consistent odd eighth parity across every phase and gap.
                if ((pulse & 1) == 0) continue;
                double time;
                if (pulse <= first.eighthIndex) time = first.timeMs + (pulse - first.eighthIndex) * first.eighthPeriodMs;
                else if (pulse >= last.eighthIndex) time = last.timeMs + (pulse - last.eighthIndex) * last.eighthPeriodMs;
                else
                {
                    int next = 1; while (anchors[next].eighthIndex < pulse) next++;
                    var a = anchors[next - 1]; var b = anchors[next];
                    time = a.timeMs + (b.timeMs - a.timeMs) * (pulse - a.eighthIndex) / (b.eighthIndex - a.eighthIndex);
                }
                result.Add(Math.Round(time, 3, MidpointRounding.AwayFromZero));
            }
            return result.ToArray();
        }
        private static bool Finite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
        private static string FileHash(string path)
        {
            using (var input = File.OpenRead(path)) using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "").ToLowerInvariant();
        }
    }
}
