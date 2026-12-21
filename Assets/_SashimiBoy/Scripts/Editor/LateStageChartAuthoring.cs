using System;
using System.IO;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;

namespace SashimiBoy.EditorTools
{
    public static class LateStageChartAuthoring
    {
        private const string Data = "Assets/_SashimiBoy/Data/Generated/";
        private static string Fish(int stage) => stage switch
        {
            6 => "Yellowtail",
            7 => "RoughscaleSole",
            8 => "ConvictGrouper",
            _ => throw new ArgumentOutOfRangeException(nameof(stage))
        };

        public static string ChartPath(int stage) => $"{Data}Stage0{stage}PlayableChart.asset";
        public static string MusicPath(int stage) =>
            $"Assets/_SashimiBoy/Audio/Music/Stage_0{stage}_{Fish(stage)}/{LateStageChart.Source(stage).name}.wav";

        [Serializable]
        private sealed class Input
        {
            public int issue, stageNumber, analysisVersion, sourceDurationMs, sourceBytes;
            public float bpm;
            public string sourceSha256, scheduleSha256, tempoMapSha256;
            public double[] beatTimesMs;
            public Stage03PhaseChart[] phases;
        }

        public static LateStageChart Compile(int stage, string json, AudioClip clip)
        {
            var source = LateStageChart.Source(stage);
            var input = JsonUtility.FromJson<Input>(json);
            if (input == null || input.issue != (stage == 8 ? 98 : 96) || input.stageNumber != stage || input.analysisVersion != 1 ||
                input.sourceSha256 != source.sha256 || input.sourceBytes != source.bytes ||
                input.sourceDurationMs != source.durationMs || input.bpm != source.bpm ||
                input.scheduleSha256 != source.schedule || input.tempoMapSha256 != source.beats ||
                input.beatTimesMs == null || input.beatTimesMs.Length == 0)
                throw new InvalidDataException($"Invalid Stage{stage} source or analysis.");

            var chart = ScriptableObject.CreateInstance<LateStageChart>();
            try
            {
                chart.stageNumber = stage;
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

        public static LateStageChart Build(int stage)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play mode first.");
            var source = LateStageChart.Source(stage);
            string music = MusicPath(stage);
            using (var stream = File.OpenRead(music))
            using (var sha = SHA256.Create())
                if (stream.Length != source.bytes ||
                    BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant() != source.sha256)
                    throw new InvalidDataException($"Stage{stage} requires the unchanged original {source.name}.wav.");

            var definition = AssetDatabase.LoadAssetAtPath<StageDefinition>($"{Data}Stage_0{stage}_{Fish(stage)}.asset");
            string id = stage switch
            {
                6 => SashimiBoyConstants.StageIds.Yellowtail,
                7 => SashimiBoyConstants.StageIds.RoughscaleSole,
                8 => SashimiBoyConstants.StageIds.ConvictGrouper,
                _ => throw new ArgumentOutOfRangeException(nameof(stage))
            };
            if (definition == null || definition.stageId != id || definition.order != stage)
                throw new InvalidDataException($"Missing or incorrect Stage{stage} catalog entry.");

            string path = ChartPath(stage);
            string json = File.ReadAllText($"Docs/Development/STAGE0{stage}_RHYTHM_ANALYSIS.json");
            var compiled = Compile(stage, json, AssetDatabase.LoadAssetAtPath<AudioClip>(music));
            try
            {
                compiled.name = Path.GetFileNameWithoutExtension(path);
                var saved = AssetDatabase.LoadAssetAtPath<LateStageChart>(path);
                if (saved == null)
                {
                    if (File.Exists(path)) throw new InvalidDataException($"Another asset occupies {path}.");
                    AssetDatabase.CreateAsset(compiled, path);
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

                string sceneName = $"Stage0{stage}_{Fish(stage)}";
                if (definition.sceneName != sceneName || definition.bpm != saved.bpm || !definition.implementedInPrototype)
                {
                    definition.sceneName = sceneName;
                    definition.bpm = saved.bpm;
                    definition.implementedInPrototype = true;
                    EditorUtility.SetDirty(definition);
                    AssetDatabase.SaveAssetIfDirty(definition);
                }
                return saved;
            }
            finally { if (compiled != null) UnityEngine.Object.DestroyImmediate(compiled); }
        }
    }
}
