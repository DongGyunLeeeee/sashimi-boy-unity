using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SashimiBoy.Tests
{
    public sealed class Stage04MulletGameplayPlayModeTests
    {
        private const string MulletStage = "STAGE_04_MULLET";
        private const string MackerelStage = "STAGE_05_MACKEREL";
        private const string MulletScene = "Stage04_Mullet";

        private Component save;
        private Component flow;
        private Component controller;
        private object originalSave;
        private object originalAutoSave;
        private object originalValidationPath;

        private object Current => Get(save, "current");
        private object Progress => Get(Current, "dayWorld");
        private object Run => Call(controller, "get_Run");
        private object Clock => Get(controller, "clock");
        private object Assembly => Get(controller, "assembly");
        private object Phase => ((IList)Get(Get(controller, "chart"), "phases"))[Value<int>(Run, "Phase")];

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return SceneManager.LoadSceneAsync("Bootstrap");
            yield return null;
            save = Find("SaveManager");
            flow = Find("DayWorldFlow");
            Assert.That(save, Is.Not.Null);
            Assert.That(flow, Is.Not.Null);

            originalSave = Current;
            originalAutoSave = Get(save, "autoSaveOnChange");
            originalValidationPath = Get(save, "validationSavePath");
            Call(save, "ConfigureValidationProfile", "stage4-gameplay-" + Guid.NewGuid().ToString("N"));
            Set(save, "autoSaveOnChange", true);
            Set(save, "current", RuntimeReflection.InvokeStatic("SashimiBoy.SaveData", "CreateNew"));
            Set(Progress, "active", true);
            Set(Progress, "day", 4);
            Set(Progress, "nightsSlept", 3);
            Set(Progress, "beat", Enum.Parse(RuntimeReflection.RuntimeType("SashimiBoy.DayWorldBeat"), "Work"));
            ((IList)Get(Progress, "completedDialogues")).Add("4:seongho");
            Call(Current, "UnlockStage", MulletStage);
            Call(flow, "SetBusy", false);
            Call(Find("GameFlowManager"), "RequestStage", MulletStage);

            Assert.That(Application.CanStreamedLevelBeLoaded(MulletScene), Is.True);
            yield return SceneManager.LoadSceneAsync(MulletScene);
            yield return null;
            controller = Find("Stage03GameController");
            Assert.That(controller, Is.Not.Null);
            Assert.That(Value<bool>(controller, "IsMullet"), Is.True);
            Assert.That(Value<string>(controller, "FishDisplayName"), Is.EqualTo("숭어"));
            Assert.That(Value<bool>(controller, "Started"), Is.True);
        }

        [TearDown]
        public void TearDown()
        {
            if (controller != null) Call(Clock, "Stop");
            if (save != null)
            {
                Set(save, "current", originalSave);
                Set(save, "autoSaveOnChange", originalAutoSave);
                Set(save, "validationSavePath", originalValidationPath);
            }
            if (flow != null) Call(flow, "SetBusy", false);
        }

        [UnityTest]
        public IEnumerator AuthoredMullet_FailsAtBoundary_RetriesAndClearsWith24SlicesAndOnePlate()
        {
            Assert.That(((IList)Get(controller, "plateSlots")).Count, Is.EqualTo(24));
            Assert.That(((IList)Get(controller, "fillets")).Count, Is.EqualTo(2));

            PerformHits(Value<int>(Run, "RequiredHits") - 1);
            double firstDeadline = (double)Get(Phase, "endTimeMs");
            Call(controller, "TickAt", firstDeadline - 1d);
            Assert.That(Value<bool>(Run, "Failed"), Is.False);
            Call(controller, "TickAt", firstDeadline + 1d);
            Assert.That(Value<bool>(Run, "Failed"), Is.True);
            Assert.That(Value<bool>(Assembly, "HeadRemoved"), Is.False);
            Assert.That(CountMulletPlates(), Is.Zero);
            Assert.That(Call(controller, "RetryPhase"), Is.EqualTo(true));
            Assert.That(Value<bool>(Clock, "IsRunning"), Is.True);
            Assert.That(Value<double>(Clock, "SongTimeMs"), Is.LessThan(500d));

            int[] quotas = { 17, 23, 23, 1, 23, 26, 12, 12 };
            for (int phase = 0; phase < quotas.Length; phase++)
            {
                Assert.That(Value<int>(Run, "Phase"), Is.EqualTo(phase));
                Assert.That(Value<int>(Run, "RequiredHits"), Is.EqualTo(quotas[phase]));
                PerformHits(quotas[phase]);
                var deadline = (double)Get(Phase, "endTimeMs");
                Call(controller, "TickAt", deadline - 1d);
                Assert.That(Value<int>(Run, "Phase"), Is.EqualTo(phase));
                Call(controller, "TickAt", deadline + 1d);
                Assert.That(Value<int>(Run, "Phase"), Is.EqualTo(phase));
                Assert.That(Value<int>(controller, "PendingVisualCuts"), Is.EqualTo(1));

                Call(controller, "AdvancePresentation", 2f);
                Call(controller, "TickAt", deadline + 2d);
                Assert.That(Value<bool>(Clock, "IsRunning"), Is.True);
                if (phase == 3) Assert.That(Value<bool>(Assembly, "IsBackFacing"), Is.True);
                if (phase == 6) Assert.That(Value<int>(controller, "SpawnedSlices"), Is.EqualTo(12));
            }

            Assert.That(Value<bool>(Run, "Completed"), Is.True);
            Assert.That(Value<int>(controller, "SpawnedSlices"), Is.EqualTo(24));
            Assert.That(Value<int>(Assembly, "RemovedSkinCount"), Is.EqualTo(2));
            Assert.That(Value<int>(Assembly, "SeparatedWholeFilletCount"), Is.EqualTo(2));
            Assert.That(((Transform)Get(controller, "sliceRoot")).Cast<Transform>()
                .Count(piece => piece.name.StartsWith("Stage04_Slice_", StringComparison.Ordinal)), Is.EqualTo(24));

            yield return new WaitForSecondsRealtime(2.25f);
            Assert.That(Value<bool>(controller, "ResultShown"), Is.True);
            Assert.That(Value<bool>(controller, "ClearRecorded"), Is.True);
            Assert.That(((UnityEngine.UI.Text)Get(controller, "resultText")).text, Does.Contain("민재"));
            Assert.That(CountMulletPlates(), Is.EqualTo(1));
            Assert.That(Call(Current, "IsStageUnlocked", MackerelStage), Is.EqualTo(true));
            Assert.That(Get(Progress, "beat").ToString(), Is.EqualTo("AfterWorkConversation"));

            Call(controller, "ShowResult");
            Assert.That(CountMulletPlates(), Is.EqualTo(1));
            Call(controller, "ReturnToShop");
            float timeout = Time.realtimeSinceStartup + 25f;
            while (SceneManager.GetActiveScene().name != "FishShopDialogue" && Time.realtimeSinceStartup < timeout)
                yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("FishShopDialogue"));
            Assert.That(CountMulletPlates(), Is.EqualTo(1));
        }

        private int CountMulletPlates()
        {
            var fish = Enum.Parse(RuntimeReflection.RuntimeType("SashimiBoy.FishType"), "Mullet");
            return (int)Call(Current, "GetPlates", fish);
        }

        private void PerformHits(int count)
        {
            var times = (double[])Get(Phase, "noteTimesMs");
            for (int note = 0; note < count; note++)
            {
                Assert.That(Call(controller, "SubmitAt", times[note]), Is.EqualTo(true),
                    "Phase " + Value<int>(Run, "Phase") + ", note " + note);
                Call(controller, "AdvancePresentation", .5f);
            }
            Assert.That(Value<int>(controller, "PendingVisualCuts"), Is.Zero);
        }

        private static Component Find(string type) => RuntimeReflection.FindActiveComponent("SashimiBoy." + type);
        private static object Get(object target, string field) => RuntimeReflection.GetField(target, field);
        private static void Set(object target, string field, object value) => RuntimeReflection.SetField(target, field, value);
        private static object Call(object target, string method, params object[] args) =>
            RuntimeReflection.Invoke(target, method, args);
        private static T Value<T>(object target, string property) => (T)Call(target, "get_" + property);
    }
}
