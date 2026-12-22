using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;

namespace SashimiBoy.EditorTools
{
    public static class Stage05ChartAuthoring
    {
        public const string ChartPath = "Assets/_SashimiBoy/Data/Generated/Stage05PlayableChart.asset";
        public const string MusicPath = "Assets/_SashimiBoy/Audio/Music/Stage_05_Mackerel/Mackerel.wav";
        public const string DefinitionPath = "Assets/_SashimiBoy/Data/Generated/Stage_05_Mackerel.asset";
        public const string AnalysisPath = "Docs/Development/STAGE05_RHYTHM_ANALYSIS.json";

        [Serializable]
        private sealed class Input
        {
            public int issue, analysisVersion, sourceDurationMs;
            public float bpm;
            public long sourceBytes;
            public string sourceSha256, scheduleSha256, tempoMapSha256;
            public double[] beatTimesMs;
            public Stage03PhaseChart[] phases;
        }

        public static Stage05Chart BuildChart()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play mode first.");
            using (var stream = File.OpenRead(MusicPath))
            using (var sha = SHA256.Create())
                if (stream.Length != Stage05Chart.SourceBytes ||
                    BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant() != Stage05Chart.MackerelSourceSha256)
                    throw new InvalidDataException("Mackerel.wav must match the original recording.");

            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(MusicPath);
            var compiled = Compile(File.ReadAllText(AnalysisPath), clip);
            compiled.name = Path.GetFileNameWithoutExtension(ChartPath);
            try
            {
                var saved = AssetDatabase.LoadAssetAtPath<Stage05Chart>(ChartPath);
                if (saved == null)
                {
                    if (File.Exists(ChartPath)) throw new InvalidDataException("Stage5 chart path already contains a different asset.");
                    AssetDatabase.CreateAsset(compiled, ChartPath);
                    saved = compiled;
                    compiled = null;
                }
                else
                {
                    EditorUtility.CopySerialized(compiled, saved);
                    EditorUtility.SetDirty(saved);
                }
                saved.Validate();
                AssetDatabase.SaveAssetIfDirty(saved);
                return saved;
            }
            finally { if (compiled != null) UnityEngine.Object.DestroyImmediate(compiled); }
        }

        public static Stage05Chart Compile(string json, AudioClip clip)
        {
            var input = JsonUtility.FromJson<Input>(json);
            if (input == null || input.issue != 94 || input.analysisVersion != Stage05Chart.AnalysisVersion ||
                input.sourceSha256 != Stage05Chart.MackerelSourceSha256 || input.sourceBytes != Stage05Chart.SourceBytes ||
                input.sourceDurationMs != Stage05Chart.SourceDurationSeconds * 1000d || input.bpm != Stage05Chart.NominalBpm ||
                input.scheduleSha256 != Stage05Chart.ScheduleSha256 || input.tempoMapSha256 != Stage05Chart.TempoMapSha256 ||
                input.beatTimesMs == null || input.beatTimesMs.Length == 0)
                throw new InvalidDataException("Invalid Stage5 source, version or beat map.");

            var chart = ScriptableObject.CreateInstance<Stage05Chart>();
            try
            {
                chart.music = clip;
                chart.sourceSha256 = input.sourceSha256;
                chart.analysisVersion = input.analysisVersion;
                chart.bpm = input.bpm;
                chart.phases = input.phases;
                chart.beatTimesMs = input.beatTimesMs;
                chart.firstGridBeatSeconds = chart.beatTimesMs[0] / 1000d;
                chart.Validate();
                return chart;
            }
            catch { UnityEngine.Object.DestroyImmediate(chart); throw; }
        }

        public static void RegisterScene(string scenePath)
        {
            if (scenePath != "Assets/_SashimiBoy/Scenes/Stage05_Mackerel.unity" ||
                AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) == null)
                throw new InvalidDataException("Save the Stage5 workstation before registering its route.");

            var definition = AssetDatabase.LoadAssetAtPath<StageDefinition>(DefinitionPath);
            if (definition == null || definition.stageId != SashimiBoyConstants.StageIds.Mackerel)
                throw new InvalidDataException("Missing Stage5 catalog entry.");
            definition.sceneName = Path.GetFileNameWithoutExtension(scenePath);
            definition.bpm = Stage05Chart.NominalBpm;
            definition.implementedInPrototype = true;
            EditorUtility.SetDirty(definition);
            AssetDatabase.SaveAssetIfDirty(definition);

            var scenes = EditorBuildSettings.scenes.ToList();
            var existing = scenes.SingleOrDefault(scene => scene.path == scenePath);
            if (existing == null) scenes.Add(new EditorBuildSettingsScene(scenePath, true));
            else if (existing.enabled) return;
            else existing.enabled = true;
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
