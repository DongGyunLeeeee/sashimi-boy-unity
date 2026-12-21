using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace SashimiBoy.Tests
{
    public sealed class LateStageChartEditModeTests
    {
        private const string Authoring = "SashimiBoy.EditorTools.LateStageChartAuthoring";
        private const string Data = "Assets/_SashimiBoy/Data/Generated/";
        private static string Analysis(int stage) => File.ReadAllText($"Docs/Development/STAGE0{stage}_RHYTHM_ANALYSIS.json");
        private static string Music(int stage) => "Assets/_SashimiBoy/Audio/Music/" + (stage switch
        {
            6 => "Stage_06_Yellowtail/yellowtail.wav",
            7 => "Stage_07_RoughscaleSole/RoughscaleSole.wav",
            8 => "Stage_08_ConvictGrouper/ConvictGrouper.wav",
            _ => throw new ArgumentOutOfRangeException(nameof(stage))
        });
        private static string Generated(int stage) => $"{Data}Stage0{stage}PlayableChart.asset";
        private static object Field(object obj, string name) => RuntimeReflection.GetField(obj, name);
        private static IList Sections(object chart) => (IList)Field(chart, "phases");
        private static double[] Notes(object phase) => (double[])Field(phase, "noteTimesMs");
        private static ScriptableObject Compile(int stage, string text, AudioClip music) =>
            (ScriptableObject)RuntimeReflection.InvokeStatic(Authoring, "Compile", stage, text, music);

        private static ScriptableObject Saved(int stage)
        {
            var chart = AssetDatabase.LoadAssetAtPath<ScriptableObject>(Generated(stage));
            Assert.That(chart, Is.Not.Null);
            Assert.That(chart.GetType().FullName, Is.EqualTo("SashimiBoy.LateStageChart"));
            Assert.That(Field(chart, "stageNumber"), Is.EqualTo(stage));
            RuntimeReflection.Invoke(chart, "Validate");
            return chart;
        }

        [TestCase(6, 32385040, 168600, 140f, "Yellowtail", "STAGE_06_YELLOWTAIL",
            "c3823cf7fb16442a7f68d24f3789e705ff9c79dedafddb43986133b91e18d92a")]
        [TestCase(7, 33529360, 174560, 107.95f, "RoughscaleSole", "STAGE_07_ROUGHSCALE_SOLE",
            "0365268fb9402c70186fa915e598c8fa4a06593e8e46beabf73affd1306c4587")]
        [TestCase(8, 33206800, 172880, 96.45f, "ConvictGrouper", "STAGE_08_CONVICT_GROUPER",
            "c8c1224927fa4fa18a4d87a863318df802b5f9b0e71af4ff693ca10f0f745f70")]
        public void FullRecordingAndCatalogMatchCompiledChart(int stage, int bytes, int ms, float bpm,
            string fish, string id, string sha256)
        {
            var saved = Saved(stage);
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(Music(stage));
            Assert.That(clip, Is.Not.Null);
            Assert.That(new FileInfo(Music(stage)).Length, Is.EqualTo(bytes));
            Assert.That(FileHash(Music(stage)), Is.EqualTo(sha256));
            Assert.That(clip.frequency, Is.EqualTo(48000));
            Assert.That(clip.channels, Is.EqualTo(2));
            Assert.That(clip.length * 1000d, Is.EqualTo(ms).Within(10d));
            Assert.That(Field(saved, "music"), Is.EqualTo(clip));
            Assert.That(Field(saved, "sourceSha256"), Is.EqualTo(sha256));
            Assert.That(Field(saved, "bpm"), Is.EqualTo(bpm));

            var compiled = Compile(stage, Analysis(stage), clip);
            try
            {
                Assert.That(Field(saved, "beatTimesMs"), Is.EqualTo(Field(compiled, "beatTimesMs")));
                var expected = Sections(compiled);
                var actual = Sections(saved);
                Assert.That(actual.Count, Is.EqualTo(stage == 8 ? 11 : 14));
                for (int i = 0; i < actual.Count; i++)
                {
                    Assert.That(Notes(actual[i]), Is.EqualTo(Notes(expected[i])));
                    foreach (string key in new[] { "label", "endTimeMs", "requiredHits" })
                        Assert.That(Field(actual[i], key), Is.EqualTo(Field(expected[i], key)));
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(compiled); }

            var catalog = AssetDatabase.LoadAssetAtPath<ScriptableObject>($"{Data}Stage_0{stage}_{fish}.asset");
            string scene = $"Stage0{stage}_{fish}";
            Assert.That(Field(catalog, "stageId"), Is.EqualTo(id));
            Assert.That(Field(catalog, "bpm"), Is.EqualTo(bpm));
            Assert.That(Field(catalog, "sceneName"), Is.EqualTo(scene));
            Assert.That(Field(catalog, "implementedInPrototype"), Is.True);
            Assert.That(EditorBuildSettings.scenes.Count(s => s.enabled && s.path == $"Assets/_SashimiBoy/Scenes/{scene}.unity"),
                Is.EqualTo(1));
        }

        [TestCase(6, 393, 168600, 165185, 385, 1850)]
        [TestCase(7, 314, 174560, 170965, 500, 1645)]
        [TestCase(8, 277, 172880, 169610, 600, 2005)]
        public void PulsesAndOnsetsCoverEverySectionAndContinueThroughSwaps(int stage, int beatCount,
            int duration, int lastNote, int minimumInterval, int minimumTransition)
        {
            var chart = Saved(stage);
            var beats = (double[])Field(chart, "beatTimesMs");
            Assert.That(beats.Length, Is.EqualTo(beatCount));
            Assert.That(beats.First(), Is.InRange(0d, 600d));
            Assert.That(duration - beats.Last(), Is.InRange(0d, 600d));
            for (int i = 1; i < beats.Length; i++)
            {
                double gap = beats[i] - beats[i - 1];
                if (stage == 8) Assert.That(gap, Is.InRange(615d, 650d));
                else Assert.That(gap, Is.InRange(stage == 6 ? 420d : 530d, stage == 6 ? 440d : 570d));
                double half = beats[i - 1] + gap * .5d;
                Assert.That((float)RuntimeReflection.Invoke(chart, "BeatPhase01", half), Is.EqualTo(.5f).Within(.00001f));
            }

            var counts = stage switch
            {
                6 => new[] { 12, 14, 13, 13, 13, 14, 14, 15, 14, 13, 8, 8, 8, 8 },
                7 => new[] { 9, 15, 17, 20, 20, 2, 1, 2, 14, 16, 16, 10, 10, 17 },
                8 => new[] { 20, 15, 23, 20, 20, 17, 15, 8, 8, 8, 8 },
                _ => throw new ArgumentOutOfRangeException(nameof(stage))
            };
            double previous = 0, deadline = 0;
            var sections = Sections(chart);
            Assert.That(sections.Count, Is.EqualTo(counts.Length));
            for (int i = 0; i < counts.Length; i++)
            {
                var notes = Notes(sections[i]);
                Assert.That(notes.Length, Is.EqualTo(counts[i]));
                Assert.That(Field(sections[i], "requiredHits"), Is.EqualTo((int)Math.Ceiling(counts[i] * .7d)));
                Assert.That(notes[0] - deadline, Is.GreaterThanOrEqualTo(minimumTransition));
                Assert.That(beats.Any(t => t > deadline && t < notes[0]), Is.True);
                for (int j = 0; j < notes.Length; j++)
                {
                    Assert.That(notes[j] - previous, Is.GreaterThanOrEqualTo(minimumInterval));
                    if (j > 0) Assert.That(notes[j] - previous, Is.LessThanOrEqualTo(1800d));
                    Assert.That(beats.Min(t => Math.Abs(t - notes[j])), Is.LessThanOrEqualTo(48d));
                    previous = notes[j];
                }
                deadline = (double)Field(sections[i], "endTimeMs");
                Assert.That(deadline - previous, Is.EqualTo(1100d));
            }
            Assert.That(previous, Is.EqualTo(lastNote));
            Assert.That(duration - deadline, Is.GreaterThanOrEqualTo(2000d));
        }

        [TestCase(6)]
        [TestCase(7)]
        [TestCase(8)]
        public void ExactQuotaWorksButOneHitShortStopsEverySectionIncludingMincing(int stage)
        {
            var sections = Sections(Saved(stage));
            var counts = sections.Cast<object>().Select(s => Notes(s).Length).ToArray();
            var run = Activator.CreateInstance(RuntimeReflection.RuntimeType("SashimiBoy.Stage03RunState"));
            object Read(string name) => run.GetType().GetProperty(name).GetValue(run);
            bool Try(string action) => (bool)RuntimeReflection.Invoke(run, action);
            RuntimeReflection.Invoke(run, "ConfigureLateStage", stage, counts);

            // Last iteration has no failing section. Earlier ones each restart from zero.
            for (int failAt = 0; failAt <= counts.Length; failAt++)
            {
                for (int i = 0; i < counts.Length; i++)
                {
                    int quota = (int)Field(sections[i], "requiredHits");
                    Assert.That(Read("RequiredHits"), Is.EqualTo(quota));
                    int successes = i == failAt ? quota - 1 : quota;
                    for (int j = 0; j < successes; j++) Assert.That(Try("TryHit"), Is.True);
                    if (successes < counts[i]) Assert.That(Try("TryAdvance"), Is.False);
                    for (int j = successes; j < counts[i]; j++) Assert.That(Try("TryMiss"), Is.True);
                    if (i == failAt)
                    {
                        Assert.That(Try("TryAdvance"), Is.False, "Failed section " + i);
                        Assert.That(Read("Completed"), Is.False);
                        RuntimeReflection.Invoke(run, "Fail");
                        Assert.That(Try("RetryPhase"), Is.True);
                        Assert.That(Read("Phase"), Is.EqualTo(0));
                        Assert.That(Read("TotalSlices"), Is.EqualTo(0));
                        Assert.That(Read("Turned"), Is.False);
                        break;
                    }
                    Assert.That(Try("TryAdvance"), Is.True);
                    Assert.That(Read("Turned"), Is.EqualTo(stage == 7 && i >= 6));
                    Assert.That(Read("Completed"), Is.EqualTo(i == counts.Length - 1));
                    if (stage == 7 && i >= 10) Assert.That(Read("TotalSlices"), Is.EqualTo(24));
                }
            }
            Assert.That(Read("Slices"), Is.EqualTo(stage == 7 ? new[] { 12, 12 } : new[] { 6, 6, 6, 6 }));
        }

        [Test]
        public void GrouperKeepsJudgingAfterQuotaWithoutOverfillingThePlate()
        {
            var sections = Sections(Saved(8));
            var counts = sections.Cast<object>().Select(s => Notes(s).Length).ToArray();
            var run = Activator.CreateInstance(RuntimeReflection.RuntimeType("SashimiBoy.Stage03RunState"));
            RuntimeReflection.Invoke(run, "ConfigureLateStage", 8, counts);
            object Read(string name) => run.GetType().GetProperty(name).GetValue(run);
            bool Try(string action) => (bool)RuntimeReflection.Invoke(run, action);
            for (int i = 0; i < sections.Count; i++)
            {
                int quota = (int)Field(sections[i], "requiredHits");
                Assert.That(Read("CurrentSurface"), Is.EqualTo(i < 7 ? -1 : i - 7));
                for (int j = 0; j < quota; j++) Assert.That(Try("TryHit"), Is.True);
                Assert.That(Read("PhaseSatisfied"), Is.True);
                Assert.That(Try("TryAdvance"), Is.False);
                int expected = i < 7 ? 0 : 6 * (i - 6);
                Assert.That(Read("TotalSlices"), Is.EqualTo(expected));
                for (int j = quota; j < counts[i]; j++) Assert.That(Try("TryHit"), Is.True);
                Assert.That(Read("Hits"), Is.EqualTo(counts[i]));
                Assert.That(Read("TotalSlices"), Is.EqualTo(expected));
                Assert.That(Try("TryAdvance"), Is.True);
            }
            Assert.That(Read("Completed"), Is.True);
            Assert.That(Try("TryHit"), Is.False);
            Assert.That(Read("TotalSlices"), Is.EqualTo(24));
        }

        [TestCase(6, "note")]
        [TestCase(6, "tail")]
        [TestCase(6, "quota")]
        [TestCase(6, "stage")]
        [TestCase(7, "pulse")]
        [TestCase(7, "deadline")]
        [TestCase(7, "turn")]
        [TestCase(7, "label")]
        [TestCase(8, "note")]
        [TestCase(8, "pulse")]
        [TestCase(8, "quota")]
        [TestCase(8, "deadline")]
        [TestCase(8, "label")]
        public void RejectsChangedTimingAndActions(int stage, string defect)
        {
            var chart = Compile(stage, Analysis(stage), AssetDatabase.LoadAssetAtPath<AudioClip>(Music(stage)));
            try
            {
                var sections = Sections(chart);
                switch (defect)
                {
                    case "note": Notes(sections[0])[3] += 1; break;
                    case "tail": RuntimeReflection.SetField(sections[1], "endTimeMs", Notes(sections[1]).Last() + 1049d); break;
                    case "quota": RuntimeReflection.SetField(sections[10], "requiredHits", 5); break;
                    case "stage": RuntimeReflection.SetField(chart, "stageNumber", 7); break;
                    case "pulse": ((double[])Field(chart, "beatTimesMs"))[30] += 1; break;
                    case "deadline": RuntimeReflection.SetField(sections[4], "endTimeMs", Notes(sections[5])[0] - 1249d); break;
                    case "turn": RuntimeReflection.SetField(sections[6], "noteTimesMs", new[] { 87000d, 87500d }); break;
                    case "label": RuntimeReflection.SetField(sections[stage == 8 ? 4 : 12], "label", "척추 다지기"); break;
                    default: throw new ArgumentException(defect);
                }
                var error = Assert.Throws<TargetInvocationException>(() => RuntimeReflection.Invoke(chart, "Validate"));
                Assert.That(error.InnerException, Is.TypeOf<InvalidOperationException>());
            }
            finally { UnityEngine.Object.DestroyImmediate(chart); }
        }

        [TestCase(6, 7)]
        [TestCase(7, 6)]
        [TestCase(8, 7)]
        [TestCase(6, 8)]
        public void SourceAndAnalysisCannotBeInterchanged(int stage, int other)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(Music(stage));
            var wrongClip = AssetDatabase.LoadAssetAtPath<AudioClip>(Music(other));
            var invalidData = Assert.Throws<TargetInvocationException>(() => Compile(stage, Analysis(other), clip));
            Assert.That(invalidData.InnerException, Is.TypeOf<InvalidDataException>());
            var invalidClip = Assert.Throws<TargetInvocationException>(() => Compile(stage, Analysis(stage), wrongClip));
            Assert.That(invalidClip.InnerException, Is.TypeOf<InvalidOperationException>());
        }

        private static string FileHash(string path)
        {
            using (var input = File.OpenRead(path))
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "").ToLowerInvariant();
        }
    }
}
