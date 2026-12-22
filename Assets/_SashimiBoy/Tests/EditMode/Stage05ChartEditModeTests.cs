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
    public sealed class Stage05ChartEditModeTests
    {
        private const string Generator = "SashimiBoy.EditorTools.Stage05ChartAuthoring";
        private const string Analysis = "Docs/Development/STAGE05_RHYTHM_ANALYSIS.json";
        private const string Music = "Assets/_SashimiBoy/Audio/Music/Stage_05_Mackerel/Mackerel.wav";
        private const string Generated = "Assets/_SashimiBoy/Data/Generated/Stage05PlayableChart.asset";
        private const string Definition = "Assets/_SashimiBoy/Data/Generated/Stage_05_Mackerel.asset";
        private const string SourceHash = "d9785dd9e441c215588aca5d1a16abaf9c838fff0ce1b207d726f1f0407f615d";
        private ScriptableObject chart;
        private AudioClip clip;
        private string json;

        private static object Get(object obj, string field) => RuntimeReflection.GetField(obj, field);
        private static void Set(object obj, string field, object value) => RuntimeReflection.SetField(obj, field, value);
        private IList Phases => (IList)Get(chart, "phases");
        private static double[] Notes(object phase) => (double[])Get(phase, "noteTimesMs");
        private static void Validate(object obj) => RuntimeReflection.Invoke(obj, "Validate");
        private static ScriptableObject Compile(string text, AudioClip music) =>
            (ScriptableObject)RuntimeReflection.InvokeStatic(Generator, "Compile", text, music);

        [SetUp]
        public void SetUp()
        {
            clip = AssetDatabase.LoadAssetAtPath<AudioClip>(Music);
            Assert.That(clip, Is.Not.Null);
            json = File.ReadAllText(Analysis);
            chart = Compile(json, clip);
        }

        [TearDown]
        public void TearDown()
        {
            if (chart != null) UnityEngine.Object.DestroyImmediate(chart);
        }

        [Test]
        public void FullLengthSourceAndCatalogMatchTheGeneratedChart()
        {
            Assert.That(new FileInfo(Music).Length, Is.EqualTo(37799440L));
            Assert.That(FileHash(Music), Is.EqualTo(SourceHash));
            Assert.That(clip.length, Is.EqualTo(196.8f).Within(.01f));
            Assert.That(clip.frequency, Is.EqualTo(48000));
            Assert.That(clip.channels, Is.EqualTo(2));
            Assert.That(Get(chart, "bpm"), Is.EqualTo(69.05f));
            Assert.That(Get(chart, "sourceSha256"), Is.EqualTo(SourceHash));

            var saved = AssetDatabase.LoadAssetAtPath(Generated, RuntimeReflection.RuntimeType("SashimiBoy.Stage05Chart"));
            Assert.That(saved, Is.Not.Null);
            Assert.DoesNotThrow(() => Validate(saved));
            Assert.That(Get(saved, "music"), Is.EqualTo(clip));
            Assert.That(Get(saved, "beatTimesMs"), Is.EqualTo(Get(chart, "beatTimesMs")));
            var phases = (IList)Get(saved, "phases");
            for (int i = 0; i < Phases.Count; i++)
            {
                Assert.That(Notes(phases[i]), Is.EqualTo(Notes(Phases[i])));
                Assert.That(Get(phases[i], "endTimeMs"), Is.EqualTo(Get(Phases[i], "endTimeMs")));
                Assert.That(Get(phases[i], "requiredHits"), Is.EqualTo(Get(Phases[i], "requiredHits")));
            }
            var catalog = AssetDatabase.LoadAssetAtPath<ScriptableObject>(Definition);
            Assert.That(Get(catalog, "stageId"), Is.EqualTo("STAGE_05_MACKEREL"));
            Assert.That(Get(catalog, "bpm"), Is.EqualTo(Get(saved, "bpm")));
            Assert.That(Get(catalog, "sceneName"), Is.EqualTo("Stage05_Mackerel"));
            Assert.That(EditorBuildSettings.scenes.Count(s => s.enabled && s.path == "Assets/_SashimiBoy/Scenes/Stage05_Mackerel.unity"), Is.EqualTo(1));
        }

        [Test]
        public void FlipFollowsTheFirstFilletAndBothSlicingGatesRequireTwelveHits()
        {
            int[] counts = { 18, 20, 24, 30, 1, 36, 16, 16 };
            int[] quotas = { 13, 14, 17, 21, 1, 26, 12, 12 };
            double previous = 0, deadline = 0;
            Assert.That(Phases.Count, Is.EqualTo(8));
            for (int i = 0; i < Phases.Count; i++)
            {
                var notes = Notes(Phases[i]);
                Assert.That(notes.Length, Is.EqualTo(counts[i]));
                Assert.That(Get(Phases[i], "requiredHits"), Is.EqualTo(quotas[i]));
                Assert.That(notes.First() - previous, Is.GreaterThanOrEqualTo(1250d));
                Assert.That(notes.First() - deadline, Is.GreaterThanOrEqualTo(250d));
                foreach (var time in notes)
                {
                    Assert.That(time - previous, Is.GreaterThanOrEqualTo(410d));
                    previous = time;
                }
                deadline = (double)Get(Phases[i], "endTimeMs");
                Assert.That(deadline - previous, Is.EqualTo(1100d));
            }
            Assert.That(Notes(Phases[4]), Is.EqualTo(new[] { 98150d }));
            Assert.That(Get(Phases[4], "label"), Does.Contain("뒤집기"));
            Assert.That(previous, Is.EqualTo(191895d));
            Assert.That(196800d - deadline, Is.GreaterThan(3000d));
        }

        [Test]
        public void ContinuousPulseMapCoversTheWholeTrackIncludingSectionTransitions()
        {
            var beats = (double[])Get(chart, "beatTimesMs");
            Assert.That(beats.Length, Is.EqualTo(226));
            Assert.That(beats[0], Is.InRange(0d, 950d));
            Assert.That(196800d - beats.Last(), Is.InRange(0d, 950d));
            for (int i = 1; i < beats.Length; i++)
            {
                Assert.That(beats[i] - beats[i - 1], Is.InRange(800d, 950d));
                if (i % 15 != 0) continue;
                var half = (beats[i] + beats[i - 1]) * .5d;
                Assert.That((float)RuntimeReflection.Invoke(chart, "BeatPhase01", half), Is.EqualTo(.5f).Within(.00001f));
            }
            for (int i = 1; i < Phases.Count; i++)
            {
                double last = Notes(Phases[i - 1]).Last(), first = Notes(Phases[i]).First();
                Assert.That(beats.Any(t => t > last && t < first), Is.True, "Section gap " + i);
            }
        }

        [TestCase("note")]
        [TestCase("beat")]
        [TestCase("tail")]
        [TestCase("gate")]
        [TestCase("turn")]
        [TestCase("label")]
        [TestCase("invalid-time")]
        [TestCase("first-beat")]
        public void RejectsScheduleAndMapDrift(string defect)
        {
            switch (defect)
            {
                case "note": Notes(Phases[2])[2] += 1; break;
                case "beat": ((double[])Get(chart, "beatTimesMs"))[12] += 1; break;
                case "tail": Set(Phases[5], "endTimeMs", Notes(Phases[5]).Last() + 999); break;
                case "gate": Set(Phases[6], "requiredHits", 11); break;
                case "turn": Set(Phases[4], "noteTimesMs", new[] { 98150d, 98700d }); break;
                case "label": Set(Phases[3], "label", "Space 뒤집기"); break;
                case "invalid-time": Notes(Phases[1])[3] = double.NaN; break;
                case "first-beat": Set(chart, "firstGridBeatSeconds", double.NaN); break;
            }
            var failure = Assert.Throws<TargetInvocationException>(() => Validate(chart));
            Assert.That(failure.InnerException, Is.TypeOf<InvalidOperationException>());
        }

        [Test]
        public void CompilerRejectsMismatchedAnalysisAndTruncatedAudioWithoutSavingChanges()
        {
            string before = FileHash(Generated);
            var mismatch = Assert.Throws<TargetInvocationException>(() => Compile(json.Replace(SourceHash, new string('0', 64)), clip));
            Assert.That(mismatch.InnerException, Is.TypeOf<InvalidDataException>());
            var shortClip = AudioClip.Create("Issue94 truncated clip", 4800, 2, 48000, false);
            try
            {
                var truncated = Assert.Throws<TargetInvocationException>(() => Compile(json, shortClip));
                Assert.That(truncated.InnerException, Is.TypeOf<InvalidOperationException>());
            }
            finally { UnityEngine.Object.DestroyImmediate(shortClip); }
            Assert.That(FileHash(Generated), Is.EqualTo(before));
        }

        [Test]
        public void MulletTimingRemainsUnchanged()
        {
            Assert.That(FileHash("Docs/Development/STAGE04_RHYTHM_ANALYSIS.json"), Is.EqualTo("097b1cd65043108b0daa85e576e164244d549d7c0edd9cc08c9b42e480d9be87"));
            Assert.That(FileHash("Assets/_SashimiBoy/Data/Generated/Stage04PlayableChart.asset"), Is.EqualTo("6593eab243b803c58369f9c21871f1e1259a82db04f81ffc48453d8a50b3ee45"));
        }

        private static string FileHash(string path)
        {
            using (var input = File.OpenRead(path))
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "").ToLowerInvariant();
        }
    }
}
