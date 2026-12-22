using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SashimiBoy.Tests
{
    // Exercise the actual scene and controller. Drive the input clock at authored
    // timestamps so each run can check a full song without waiting three minutes.
    public sealed class Stage05MackerelGameplayPlayModeTests
    {
        private const string Stage = "STAGE_05_MACKEREL";
        private const string Shop = "FishShopDialogue";
        private const string Work = "Stage05_Mackerel";
        private static readonly int[] Quotas = { 13, 14, 17, 21, 1, 26, 12, 12 };
        private Component save, flow, controller;
        private object originalSave, originalAuto, originalPath;
        private float originalScale;
        private bool captured;

        private object Current => Get(save, "current");
        private object Progress => Get(Current, "dayWorld");
        private object Run => Call(controller, "get_Run");
        private object Clock => Get(controller, "clock");
        private object Assembly => Get(controller, "assembly");
        private object Parts => Call(Assembly, "get_Mackerel");
        private object Phase => ((IList)Get(Get(controller, "chart"), "phases"))[Value<int>(Run, "Phase")];
        private double Deadline => (double)Get(Phase, "endTimeMs");
        private int Plates => (int)Call(Current, "GetPlates", Enum.Parse(RuntimeReflection.RuntimeType("SashimiBoy.FishType"), "Mackerel"));
        private int BodyState => Convert.ToInt32(Call(Assembly, "get_BodyState"));

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            originalScale = Time.timeScale;
            Time.timeScale = 1f;
            yield return SceneManager.LoadSceneAsync("Bootstrap");
            yield return null;
            save = Find("SaveManager");
            flow = Find("DayWorldFlow");
            originalSave = Current;
            originalAuto = Get(save, "autoSaveOnChange");
            originalPath = Get(save, "validationSavePath");
            captured = true;
            Call(save, "ConfigureValidationProfile", "stage5-gameplay-" + Guid.NewGuid().ToString("N"));
            Set(save, "autoSaveOnChange", true);
            Set(save, "current", RuntimeReflection.InvokeStatic("SashimiBoy.SaveData", "CreateNew"));
            Set(Progress, "active", true);
            Set(Progress, "day", 5);
            Set(Progress, "nightsSlept", 4);
            Set(Progress, "beat", Enum.Parse(RuntimeReflection.RuntimeType("SashimiBoy.DayWorldBeat"), "Work"));
            Set(Progress, "checkpointScene", Shop);
            Set(Progress, "checkpointSpawn", "StageReturn");
            ((IList)Get(Progress, "completedDialogues")).Add("5:jaehoon");
            Call(Current, "UnlockStage", Stage);
            Call(flow, "SetBusy", false);
            Call(Find("GameFlowManager"), "RequestStage", Stage);
            Call(save, "Save");

            Assert.That(Application.CanStreamedLevelBeLoaded(Work), Is.True);
            yield return SceneManager.LoadSceneAsync(Work);
            yield return null;
            controller = Find("Stage03GameController");
            Assert.That(controller, Is.Not.Null);
            Assert.That(Value<bool>(controller, "IsMackerel"), Is.True);
            Assert.That(Value<string>(controller, "FishDisplayName"), Is.EqualTo("고등어"));
            Assert.That(Value<bool>(controller, "Started"), Is.True);
            Assert.That(Value<int>(Run, "TurnPhase"), Is.EqualTo(4));
            Assert.That(Parts, Is.Not.Null);
            Assert.That(BodyState, Is.Zero);
            Assert.That(Find("DayWorldStageBridge"), Is.Null);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (controller != null) Call(Clock, "Stop");
            yield return SceneManager.LoadSceneAsync("Bootstrap");
            yield return null;
            if (captured && save != null)
            {
                Set(save, "current", originalSave);
                Set(save, "autoSaveOnChange", originalAuto);
                Set(save, "validationSavePath", originalPath);
            }
            if (flow != null) Call(flow, "SetBusy", false);
            Time.timeScale = originalScale;
        }

        [UnityTest]
        public IEnumerator ShortQuotaAndMissedTurnFailOnlyAtDeadlineAndRetryRestoresWholeFish()
        {
            HitNotes(Quotas[0] - 1);
            FailAndRestart(0);
            for (int phase = 0; phase < 4; phase++) FinishSection(phase);
            Assert.That(Value<bool>(Parts, "BothStored"), Is.True);
            Assert.That(Value<int>(Assembly, "SeparatedWholeFilletCount"), Is.EqualTo(1));
            Assert.That(Value<bool>(Assembly, "IsBackFacing"), Is.False);
            Assert.That(Value<double>(controller, "NextNoteMs"), Is.EqualTo(98150d));
            Assert.That(Call(Assembly, "TrySeparateWholeFillet", 1), Is.EqualTo(false));
            FailAndRestart(4);
            Assert.That(Value<bool>(Get(Parts, "tail"), "IsDetached"), Is.False);
            Assert.That(Value<bool>(Get(Parts, "guts"), "IsDetached"), Is.False);
            Assert.That(Value<int>(Assembly, "SeparatedWholeFilletCount"), Is.Zero);
            Assert.That(Value<double>(controller, "NextNoteMs"), Is.EqualTo(3060d));
            Call(save, "LoadOrCreate");
            Assert.That(Get(Progress, "checkpointScene"), Is.EqualTo(Shop));
            Assert.That(Get(Progress, "beat").ToString(), Is.EqualTo("Work"));
            Assert.That(Plates, Is.Zero);
            yield return null;
        }

        private void FailAndRestart(int phase)
        {
            Call(controller, "TickAt", Deadline - 1d);
            Assert.That(Value<bool>(Run, "Failed"), Is.False);
            Call(controller, "TickAt", Deadline + 1d);
            Assert.That(Value<bool>(Run, "Failed"), Is.True);
            Assert.That(Value<int>(Run, "Phase"), Is.EqualTo(phase));
            Assert.That(Value<bool>(Assembly, "IsBackFacing"), Is.False);
            Assert.That(Value<bool>(Clock, "IsRunning"), Is.False);
            Assert.That(Plates, Is.Zero);
            Assert.That(Call(controller, "RetryPhase"), Is.EqualTo(true));
            Assert.That(Value<int>(Run, "Phase"), Is.Zero);
            Assert.That(Value<int>(controller, "Score"), Is.Zero);
            Assert.That(Value<int>(controller, "SpawnedSlices"), Is.Zero);
            Assert.That(Value<bool>(Clock, "IsRunning"), Is.True);
            Assert.That(Value<double>(Clock, "SongTimeMs"), Is.LessThan(500d));
            Assert.That(BodyState, Is.Zero);
            Assert.That(Value<bool>(Assembly, "HeadRemoved"), Is.False);
        }

        [UnityTest]
        public IEnumerator PauseStopsPendingSeparationAndTheClockUntilResume()
        {
            HitNotes(Quotas[0]);
            Call(controller, "TickAt", Deadline + 1d);
            Assert.That(Value<int>(controller, "PendingVisualCuts"), Is.EqualTo(1));
            Call(controller, "TogglePause");
            Assert.That(Value<bool>(controller, "Paused"), Is.True);
            Assert.That(Value<bool>(Clock, "IsRunning"), Is.False);
            var frozen = Value<double>(Clock, "SongTimeMs");
            Call(controller, "AdvancePresentation", 2f);
            Assert.That(Call(controller, "SubmitAt", 25840d), Is.EqualTo(false));
            yield return null;
            Assert.That(Value<double>(Clock, "SongTimeMs"), Is.EqualTo(frozen));
            Assert.That(Value<bool>(Assembly, "HeadRemoved"), Is.False);
            Assert.That(Value<int>(controller, "PendingVisualCuts"), Is.EqualTo(1));
            Call(controller, "TogglePause");
            Assert.That(Value<bool>(Clock, "IsRunning"), Is.True);
            Call(controller, "AdvancePresentation", 2f);
            Call(controller, "TickAt", Deadline + 2d);
            Assert.That(Value<int>(Run, "Phase"), Is.EqualTo(1));
            Assert.That(Value<bool>(Assembly, "HeadRemoved"), Is.True);
            Assert.That(Value<bool>(Get(Parts, "tail"), "IsDetached"), Is.False);
        }

        [UnityTest]
        public IEnumerator CompleteBothSidesAndSaveOnePlateBeforeReturningToJunseok()
        {
            var start = Get(Clock, "startDspTime");
            var pivot = (Transform)Get(Assembly, "bodyPivot");
            var originalPose = pivot.localRotation;
            Assert.That(((IList)Get(controller, "plateSlots")).Count, Is.EqualTo(24));
            Assert.That(((IList)Get(Assembly, "wholeFillets")).Count, Is.EqualTo(2));
            for (int phase = 0; phase < Quotas.Length; phase++)
            {
                FinishSection(phase);
                Assert.That(Get(Clock, "startDspTime"), Is.EqualTo(start), "Music restarted on section " + phase);
                Assert.That(Value<bool>(Clock, "IsRunning"), Is.True);
                Assert.That(Value<int>(Assembly, "RemovedSkinCount"), Is.Zero);
                Assert.That(Value<bool>(Assembly, "IsBackFacing"), Is.EqualTo(phase >= 4));
                Assert.That(Value<bool>(Run, "Turned"), Is.EqualTo(phase >= 4));
                Assert.That(Value<int>(Assembly, "SeparatedWholeFilletCount"), Is.EqualTo(phase < 3 ? 0 : phase < 5 ? 1 : 2));
                if (phase == 0) Assert.That(Value<bool>(Get(Assembly, "head"), "IsStored"), Is.True);
                if (phase == 1) AssertDiscarded("tail");
                if (phase == 2) AssertDiscarded("guts");
                if (phase == 4) Assert.That(Quaternion.Angle(originalPose, pivot.localRotation), Is.EqualTo(180f).Within(.01f));
                if (phase == 5) Assert.That(Value<bool>(Assembly, "HasBody"), Is.False);
                if (phase >= 6)
                {
                    var surface = ((IList)Get(controller, "fillets"))[phase - 6];
                    Assert.That(Value<int>(surface, "CutCount"), Is.EqualTo(12));
                    Assert.That(Value<bool>(surface, "IsEmpty"), Is.True);
                    Assert.That(Value<int>(controller, "SpawnedSlices"), Is.EqualTo((phase - 5) * 12));
                }
            }
            Assert.That(Value<bool>(Run, "Completed"), Is.True);
            Assert.That(Value<int>(Run, "TotalSlices"), Is.EqualTo(24));
            Assert.That(((Transform)Get(controller, "sliceRoot")).Cast<Transform>()
                .Count(piece => piece.name.StartsWith("Stage05_Slice_", StringComparison.Ordinal)), Is.EqualTo(24));
            Assert.That(Plates, Is.Zero);
            yield return new WaitForSecondsRealtime(2.25f);
            Assert.That(Value<bool>(controller, "ResultShown"), Is.True);
            Assert.That(Value<bool>(controller, "ClearRecorded"), Is.True);
            Assert.That(((UnityEngine.UI.Text)Get(controller, "resultText")).text, Does.Contain("준석"));
            Assert.That(Plates, Is.EqualTo(1));
            Call(controller, "ShowResult");
            Assert.That(Plates, Is.EqualTo(1));
            string path = (string)Call(save, "get_SavePath");
            Assert.That(path, Does.Contain("Logs"));
            Assert.That(File.Exists(path), Is.True);
            Call(save, "LoadOrCreate");
            Assert.That(Plates, Is.EqualTo(1));
            Assert.That(Call(Current, "IsStageCleared", Stage), Is.EqualTo(true));
            Assert.That(Call(Current, "IsStageUnlocked", "STAGE_06_YELLOWTAIL"), Is.EqualTo(true));
            Assert.That(Get(Progress, "checkpointScene"), Is.EqualTo(Shop));
            Assert.That(Get(Progress, "beat").ToString(), Is.EqualTo("AfterWorkConversation"));
            Assert.That(RuntimeReflection.InvokeStatic("SashimiBoy.DayWorldRules", "RequiredNpc", Current), Is.EqualTo("junseok"));
            Call(controller, "ReturnToShop");
            float timeout = Time.realtimeSinceStartup + 25f;
            while (SceneManager.GetActiveScene().name != Shop && Time.realtimeSinceStartup < timeout) yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(Shop));
            yield return new WaitForSecondsRealtime(.4f);
            var npcs = Resources.FindObjectsOfTypeAll(RuntimeReflection.RuntimeType("SashimiBoy.DayWorldNpc"))
                .Cast<Component>().Where(n => n.gameObject.scene == SceneManager.GetActiveScene() && n.gameObject.activeInHierarchy);
            var junseok = npcs.Single(n => (string)Get(n, "npcId") == "junseok");
            Assert.That(Value<bool>(junseok, "IsAvailable"), Is.True);
            Assert.That(npcs.Any(n => (string)Get(n, "npcId") == "jaehoon"), Is.False);
            Assert.That(Plates, Is.EqualTo(1));
        }

        private void FinishSection(int phase)
        {
            Assert.That(Value<int>(Run, "Phase"), Is.EqualTo(phase));
            Assert.That(Value<int>(Run, "RequiredHits"), Is.EqualTo(Quotas[phase]));
            int state = BodyState;
            HitNotes(Quotas[phase]);
            double deadline = Deadline;
            Call(controller, "TickAt", deadline - 1d);
            Assert.That(Value<int>(Run, "Phase"), Is.EqualTo(phase));
            Assert.That(BodyState, Is.EqualTo(state));
            if (phase >= 6) Assert.That(Value<int>(controller, "SpawnedSlices"), Is.EqualTo((phase - 6) * 12 + 11));
            Call(controller, "TickAt", deadline + 1d);
            Assert.That(Value<int>(controller, "PendingVisualCuts"), Is.EqualTo(1));
            if (phase < 6)
            {
                var cooking = Get(controller, "cooking");
                var pivot = (Transform)Get(Assembly, "bodyPivot");
                var before = pivot.worldToLocalMatrix;
                int motion = new[] { 0, 0, 1, 2, 3, 5 }[phase];
                Assert.That(Value<int>(cooking, "MotionPhase"), Is.EqualTo(motion));
                float duration = (float)RuntimeReflection.InvokeStatic("SashimiBoy.Stage03CookingView", "DurationForPhase", motion);
                Call(controller, "AdvancePresentation", duration * (float)Get(cooking, "ContactFraction"));
                Assert.That(Value<bool>(cooking, "ContactDelivered"), Is.True);
                Assert.That(BodyState, Is.EqualTo(new[] { 1, 2, 3, 4, 4, 5 }[phase]));
                if (phase <= 1)
                {
                    Vector3 point = before.MultiplyPoint3x4(((Transform)Get(cooking, "contact")).position);
                    Vector3 anchor = (Vector3)Get(Parts, phase == 0 ? "neckContact" : "tailContact");
                    Assert.That(point.z, Is.EqualTo(anchor.z).Within(.0001f));
                    Assert.That(point.y, Is.EqualTo(anchor.y).Within(.0001f));
                }
                if (phase == 4) Assert.That(Value<bool>(Assembly, "IsTurningOver"), Is.True);
            }
            Call(controller, "AdvancePresentation", 2f);
            Call(controller, "TickAt", deadline + 2d);
            Assert.That(Value<bool>(Run, "Failed"), Is.False);
            Assert.That(Value<int>(Run, "Phase"), Is.EqualTo(phase + 1));
        }

        private void AssertDiscarded(string field)
        {
            var part = (Component)Get(Parts, field);
            Assert.That(Value<bool>(part, "IsStored"), Is.True);
            Assert.That(part.transform.parent, Is.EqualTo(Get(part, "storageAnchor")));
            Assert.That(part.gameObject.activeSelf, Is.False);
        }

        private void HitNotes(int count)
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
