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
    // Load the built workstation, then drive its inputs at authored times. The
    // AudioSource keeps running, but these tests do not wait for an entire song.
    public sealed class LateStageGameplayPlayModeTests
    {
        private Component save, flow, game, controller;
        private object originalSave, originalAuto, originalPath, originalStage, originalLocation;
        private float originalScale;
        private bool captured;
        private int stage;
        private string Id => stage == 6 ? "STAGE_06_YELLOWTAIL" : stage == 7 ? "STAGE_07_ROUGHSCALE_SOLE" : "STAGE_08_CONVICT_GROUPER";
        private int Sections => stage == 8 ? 11 : 14;
        private object Current => Get(save, "current");
        private object Progress => Get(Current, "dayWorld");
        private object Run => Call(controller, "get_Run");
        private object Clock => Get(controller, "clock");
        private object Cooking => Get(controller, "cooking");
        private object Parts => Call(controller, "get_LateAssembly");
        private int Phase => Value<int>(Run, "Phase");
        private object Section => ((IList)Get(Get(controller, "chart"), "phases"))[Phase];
        private object Step(int index) => ((IList)Get(Parts, "steps"))[index];
        private Transform Target(int index) => (Transform)Get(Step(index), "target");
        private double[] Times => (double[])Get(Section, "noteTimesMs");
        private double Deadline => (double)Get(Section, "endTimeMs");
        private int Quota => Value<int>(Run, "RequiredHits");
        private int Slices => Value<int>(controller, "SpawnedSlices");
        private int Plates => (int)Call(Current, "GetPlates", Enum.Parse(RuntimeReflection.RuntimeType("SashimiBoy.FishType"),
            stage == 6 ? "Yellowtail" : stage == 7 ? "RoughscaleSole" : "ConvictGrouper"));

        private IEnumerator Begin(int number)
        {
            stage = number;
            originalScale = Time.timeScale;
            Time.timeScale = 1f;
            yield return SceneManager.LoadSceneAsync("Bootstrap");
            yield return null;
            save = Find("SaveManager");
            flow = Find("DayWorldFlow");
            game = Find("GameFlowManager");
            originalSave = Current;
            originalAuto = Get(save, "autoSaveOnChange");
            originalPath = Get(save, "validationSavePath");
            originalStage = Get(game, "pendingStageId");
            originalLocation = Get(game, "currentLocation");
            captured = true;
            Call(save, "ConfigureValidationProfile", $"stage{stage}-gameplay-{Guid.NewGuid():N}");
            Set(save, "autoSaveOnChange", true);
            Set(save, "current", RuntimeReflection.InvokeStatic("SashimiBoy.SaveData", "CreateNew"));
            Set(Progress, "active", true);
            Set(Progress, "day", stage);
            Set(Progress, "nightsSlept", stage - 1);
            Set(Progress, "beat", Enum.Parse(RuntimeReflection.RuntimeType("SashimiBoy.DayWorldBeat"), "Work"));
            Set(Progress, "checkpointScene", "FishShopDialogue");
            Set(Progress, "checkpointSpawn", "StageReturn");
            if (stage == 7) ((IList)Get(Progress, "completedDialogues")).Add("7:seongho");
            if (stage == 8) ((IList)Get(Progress, "completedDialogues")).Add("8:junseok");
            Call(Current, "UnlockStage", Id);
            Call(flow, "SetBusy", false);
            Call(game, "RequestStage", Id);
            Assert.That(Value<string>(game, "PendingStageId"), Is.EqualTo(Id));
            Call(save, "Save");

            string scene = stage == 6 ? "Stage06_Yellowtail" : stage == 7 ? "Stage07_RoughscaleSole" : "Stage08_ConvictGrouper";
            Assert.That(Application.CanStreamedLevelBeLoaded(scene), Is.True);
            yield return SceneManager.LoadSceneAsync(scene);
            yield return null;
            controller = Find("Stage03GameController");
            Assert.That(controller, Is.Not.Null);
            Assert.That(Find("DayWorldStageBridge"), Is.Null);
            Assert.That(Get(Parts, "stageNumber"), Is.EqualTo(stage));
            Assert.That(Value<string>(controller, "FishDisplayName"), Is.EqualTo(stage == 6 ? "방어" : stage == 7 ? "줄가자미" : "능성어"));
            Assert.That(((AudioSource)Get(Clock, "audioSource")).clip, Is.EqualTo(Get(Get(controller, "chart"), "music")));
            Assert.That(Value<bool>(controller, "Started"), Is.True);
            Assert.That(((IList)Get(controller, "fillets")).Count, Is.EqualTo(stage == 7 ? 2 : 4));
            Assert.That(((IList)Get(controller, "plateSlots")).Count, Is.EqualTo(24));
            string[] targets = stage == 8
                ? new[] { "Whole", "Scaled", "Headless", "Fillet", "FilletB", "SkinlessFillet", "SkinlessFilletB",
                    "HalfFillet", "HalfFilletB", "HalfFilletC", "HalfFilletD" }
                : stage == 6
                ? new[] { "Whole", "Whole", "Whole", "Head", "Jawless", "Headless", "Jaw", "Tailless", "Tailless",
                    "Fillet", "Belly", "Upper", "Lower", "Center" }
                : new[] { "Whole", "Whole", "Headless", "Tailless", "Skinless", "Finless", "Finless", "Finless",
                    "HeadFillet", "HeadFillet", "TailFillet", "Spine", "RightFin", "LeftFin" };
            Assert.That(Enumerable.Range(0, Sections).Select(i => Target(i).name).ToArray(), Is.EqualTo(targets));
            string[] transfers = stage == 8
                ? new[] { "Scaled", "Head Headless", "Spine Fillet FilletB", "Skin SkinlessFillet",
                    "SkinB SkinlessFilletB", "HalfFillet HalfFilletB", "HalfFilletC HalfFilletD" }
                : stage == 6
                ? new[] { "", "Guts1 Guts2", "Head Headless", "Jawless Jaw", "BareHead Cheek Cheek2", "Tailless Tail",
                    "JawMeat", "Spine Ribs", "Skin Fillet", "Belly Upper Lower Center" }
                : new[] { "Guts1", "Head Headless", "Tailless Tail", "Skinless BellySkin BackSkin",
                    "Finless RightFin LeftFin", "", "", "Spine HeadFillet TailFillet", "Ribs" };
            for (int i = 0; i < transfers.Length; i++)
            {
                var outputs = (Transform[])Get(Step(i), "outputs");
                Assert.That(string.Join(" ", outputs.Select(t => t.name)), Is.EqualTo(transfers[i]), "Section " + i);
            }
            AssertStart();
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
                Set(game, "pendingStageId", originalStage);
                Set(game, "currentLocation", originalLocation);
            }
            if (flow != null) Call(flow, "SetBusy", false);
            captured = false;
            Time.timeScale = originalScale;
        }

        private void AssertStart()
        {
            Assert.That(Phase, Is.Zero);
            Assert.That(Value<bool>(Clock, "IsRunning"), Is.True);
            Assert.That(Value<double>(controller, "NextNoteMs"), Is.EqualTo(stage == 6 ? 3625d : stage == 7 ? 2930d : 2610d));
            Assert.That(Value<int>(controller, "Score"), Is.Zero);
            Assert.That(Value<int>(controller, "PendingVisualCuts"), Is.Zero);
            Assert.That(Value<int>(Parts, "CompletedSteps"), Is.Zero);
            Assert.That(Value<int>(Parts, "MincedParts"), Is.Zero);
            Assert.That(Value<bool>(Parts, "BackFacing"), Is.False);
            Assert.That(Value<bool>(Parts, "Moving"), Is.False);
            Assert.That(Value<bool>(Run, "Turned"), Is.False);
            Assert.That(Slices, Is.Zero);
            Assert.That(Plates, Is.Zero);
            AssertVisible(Target(0));
            foreach (object surface in (IList)Get(controller, "fillets"))
                Assert.That(Value<int>(surface, "CutCount"), Is.Zero);
            if (stage == 6) Assert.That(((LineRenderer)Get(Parts, "wire")).enabled, Is.True);
            else if (stage == 8)
            {
                AssertVisible((Transform)Get(Parts, "scaler"));
                var blade = (Transform)Get(Cooking, "knifeRoot");
                Assert.That(blade.GetComponentsInChildren<Renderer>(true).All(r => r.forceRenderingOff), Is.True);
                foreach (int phase in Enumerable.Range(1, Sections - 1))
                    Assert.That(Target(phase).gameObject.activeSelf, Is.False);
            }
            else
            {
                Assert.That(((LineRenderer[])Get(Parts, "incisions")).Any(line => line.enabled), Is.False);
                foreach (int phase in new[] { 11, 12, 13 })
                    Assert.That(Target(phase).gameObject.activeSelf, Is.False);
            }
        }

        [UnityTest]
        public IEnumerator YellowtailUsesFourPortionsAndAwardsOneMixedPlate()
        {
            yield return Begin(6);
            yield return CompleteSong();
        }

        [UnityTest]
        public IEnumerator SoleNeedsBothSidesTwoFilletsAndThreeMincedParts()
        {
            yield return Begin(7);
            yield return CompleteSong();
        }

        [UnityTest]
        public IEnumerator GrouperProcessesBothFilletsAndFourHalvesBeforeOnePlate()
        {
            yield return Begin(8);
            yield return CompleteSong();
        }

        [UnityTest]
        public IEnumerator GrouperPausesDuringSkinTransferAndAbortsWithoutReward()
        {
            yield return Begin(8);
            for (int i = 0; i < 3; i++) FinishSection();
            Hit(Quota);
            Call(controller, "TickAt", Deadline + 1d);
            Call(controller, "AdvancePresentation", .15f);
            var skin = ((Transform[])Get(Step(3), "outputs"))[0];
            AssertVisible(skin);
            Vector3 point = skin.position;
            Call(controller, "TogglePause");
            double paused = Value<double>(Clock, "SongTimeMs");
            Call(controller, "AdvancePresentation", 1f);
            yield return null;
            Assert.That(skin.position, Is.EqualTo(point));
            Assert.That(Value<double>(Clock, "SongTimeMs"), Is.EqualTo(paused));
            Assert.That(Call(controller, "SubmitAt", Deadline + 2d), Is.EqualTo(false));
            Call(controller, "TogglePause");
            Call(controller, "AdvancePresentation", 1f);
            Call(controller, "TickAt", Deadline + 2d);
            Assert.That(Phase, Is.EqualTo(4));
            Assert.That(skin.gameObject.activeSelf, Is.False);
            AssertVisible(Target(4));
            Call(controller, "TogglePause");
            Call(controller, "ReturnToShop");
            float timeout = Time.realtimeSinceStartup + 15f;
            while (SceneManager.GetActiveScene().name != "FishShopDialogue" && Time.realtimeSinceStartup < timeout)
                yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("FishShopDialogue"));
            yield return null;
            Call(save, "LoadOrCreate");
            Assert.That(Get(Progress, "beat").ToString(), Is.EqualTo("Work"));
            Assert.That(Get(Progress, "checkpointScene"), Is.EqualTo("FishShopDialogue"));
            Assert.That(Plates, Is.Zero);
            Assert.That(Call(Current, "IsStageCleared", Id), Is.EqualTo(false));
        }

        [UnityTest]
        public IEnumerator GrouperFailureDuringScalingPeelingOrFinalHalfRestoresOriginalTools()
        {
            yield return Begin(8);
            foreach (int failed in new[] { 0, 4, 10 })
            {
                for (int i = 0; i < failed; i++) FinishSection();
                Hit(Quota - 1);
                if (failed == 10) Assert.That(Slices, Is.EqualTo(23));
                AssertFailedAndRetry();
            }
            yield return null;
            var root = (Transform)Get(controller, "sliceRoot");
            Assert.That(root.Cast<Transform>().Any(t => t.name.StartsWith("Stage08_Slice_", StringComparison.Ordinal)), Is.False);
            Call(save, "LoadOrCreate");
            Assert.That(Plates, Is.Zero);
            Assert.That(Call(Current, "IsStageCleared", Id), Is.EqualTo(false));
            Assert.That(Get(Progress, "beat").ToString(), Is.EqualTo("Work"));
        }

        private IEnumerator CompleteSong()
        {
            object start = Get(Clock, "startDspTime");
            for (int i = 0; i < Sections; i++)
            {
                Assert.That(Phase, Is.EqualTo(i));
                FinishSection(allNotes: true);
                Assert.That(Get(Clock, "startDspTime"), Is.EqualTo(start), "Music restarted after section " + i);
                Assert.That(Value<bool>(Clock, "IsRunning"), Is.True);
                Assert.That(Value<bool>(Run, "Turned"), Is.EqualTo(stage == 7 && i >= 6));
                Assert.That(Value<bool>(Parts, "BackFacing"), Is.EqualTo(stage == 7 && i >= 6));
                Assert.That(Value<int>(Parts, "MincedParts"), Is.EqualTo(stage == 7 ? Math.Max(0, i - 10) : 0));
                if (stage == 7 && i >= 10) Assert.That(Slices, Is.EqualTo(24));
                Assert.That(Value<bool>(Run, "Completed"), Is.EqualTo(i == Sections - 1));
                Assert.That(Plates, Is.Zero);
            }
            Assert.That(Value<int>(controller, "MissCount"), Is.Zero);
            Assert.That(Value<int>(controller, "MaxCombo"), Is.EqualTo(stage == 6 ? 167 : stage == 7 ? 169 : 162));
            Assert.That(Slices, Is.EqualTo(24));
            var spawned = ((IList)Get(controller, "slices")).Cast<GameObject>().ToArray();
            var variants = (GameObject[])Get(Parts, "servings");
            Assert.That(variants.Length, Is.EqualTo(stage == 6 ? 5 : stage == 7 ? 2 : 1));
            foreach (var slice in spawned) AssertVisible(slice.transform);
            Mesh MeshOf(GameObject go) => go.GetComponentInChildren<MeshFilter>(true).sharedMesh;
            CollectionAssert.AreEquivalent(variants.Select(MeshOf).ToArray(), spawned.Select(MeshOf).Distinct().ToArray());

            float timeout = Time.realtimeSinceStartup + 10f;
            while (!Value<bool>(controller, "ResultShown") && Time.realtimeSinceStartup < timeout) yield return null;
            Assert.That(Value<bool>(controller, "ResultShown"), Is.True);
            Assert.That(Value<bool>(controller, "ClearRecorded"), Is.True);
            Assert.That(((UnityEngine.UI.Text)Get(controller, "resultText")).text, Does.Contain(stage == 7 ? "재훈" : "철수"));
            Assert.That(Plates, Is.EqualTo(1));
            Call(controller, "ShowResult");
            Assert.That(Plates, Is.EqualTo(1));
            string path = Value<string>(save, "SavePath");
            Assert.That(path, Does.Contain("Logs"));
            Assert.That(File.Exists(path), Is.True);
            Call(save, "LoadOrCreate");
            Assert.That(Plates, Is.EqualTo(1));
            Assert.That(Call(Current, "IsStageCleared", Id), Is.EqualTo(true));
            Assert.That(Get(Progress, "checkpointScene"), Is.EqualTo("FishShopDialogue"));
            Assert.That(Get(Progress, "beat").ToString(), Is.EqualTo(stage == 7 ? "EveningConversation" : "AfterWorkConversation"));
            Assert.That(RuntimeReflection.InvokeStatic("SashimiBoy.DayWorldRules", "RequiredNpc", Current),
                Is.EqualTo(stage == 7 ? "jaehoon" : "cheolsu"));
        }

        [UnityTest]
        public IEnumerator FailedWireRestartsAndPausingFreezesBothGutsInTransit()
        {
            yield return Begin(6);
            Hit(Quota - 1);
            AssertFailedAndRetry();
            FinishSection();
            Assert.That(((LineRenderer)Get(Parts, "wire")).enabled, Is.False);
            Hit(Quota);
            Call(controller, "TickAt", Deadline + 1d);
            Call(controller, "AdvancePresentation", .15f);
            var guts = (Transform[])Get(Step(1), "outputs");
            Assert.That(guts.Length, Is.EqualTo(2));
            foreach (var piece in guts) AssertVisible(piece);
            var positions = guts.Select(t => t.position).ToArray();
            Assert.That(Value<bool>(Parts, "Moving"), Is.True);
            Call(controller, "TogglePause");
            var frozen = Value<double>(Clock, "SongTimeMs");
            Assert.That(Value<bool>(Clock, "IsRunning"), Is.False);
            Call(controller, "AdvancePresentation", 2f);
            Assert.That(Call(controller, "SubmitAt", Deadline + 2d), Is.EqualTo(false));
            yield return null;
            Assert.That(Value<double>(Clock, "SongTimeMs"), Is.EqualTo(frozen));
            Assert.That(guts.Select(t => t.position).ToArray(), Is.EqualTo(positions));
            Assert.That(Value<bool>(Parts, "Moving"), Is.True);
            Call(controller, "TogglePause");
            Assert.That(Value<bool>(Clock, "IsRunning"), Is.True);
            Call(controller, "AdvancePresentation", .8f);
            Call(controller, "TickAt", Deadline + 2d);
            Assert.That(Phase, Is.EqualTo(2));
            Assert.That(guts.All(t => !t.gameObject.activeSelf), Is.True);
            AssertVisible(Target(2));
            Assert.That(Plates, Is.Zero);
        }

        [UnityTest]
        public IEnumerator FailedIncisionsTurnOrLastMinceCannotGiveAPlateAndRetryResetsEverything()
        {
            yield return Begin(7);
            foreach (int failed in new[] { 5, 6, 7, 13 })
            {
                for (int i = 0; i < failed; i++) FinishSection();
                Assert.That(Phase, Is.EqualTo(failed));
                Hit(Quota - 1);
                if (failed == 13)
                {
                    Assert.That(Slices, Is.EqualTo(24));
                    Assert.That(Value<int>(Parts, "MincedParts"), Is.EqualTo(2));
                }
                AssertFailedAndRetry();
            }
            yield return null; // Destroyed plate pieces leave the scene at frame end.
            var root = (Transform)Get(controller, "sliceRoot");
            Assert.That(root.Cast<Transform>().Any(t => t.name.StartsWith("Stage07_Slice_", StringComparison.Ordinal)), Is.False);
            Call(save, "LoadOrCreate");
            Assert.That(Plates, Is.Zero);
            Assert.That(Call(Current, "IsStageCleared", Id), Is.EqualTo(false));
            Assert.That(Get(Progress, "checkpointScene"), Is.EqualTo("FishShopDialogue"));
            Assert.That(Get(Progress, "beat").ToString(), Is.EqualTo("Work"));
        }

        private void AssertFailedAndRetry()
        {
            int phase = Phase;
            Call(controller, "TickAt", Deadline - 1d);
            Assert.That(Value<bool>(Run, "Failed"), Is.False);
            Call(controller, "TickAt", Deadline + 1d);
            Assert.That(Value<bool>(Run, "Failed"), Is.True);
            Assert.That(Phase, Is.EqualTo(phase));
            Assert.That(Value<int>(Parts, "CompletedSteps"), Is.EqualTo(phase));
            Assert.That(Value<bool>(Clock, "IsRunning"), Is.False);
            Assert.That(Value<bool>(controller, "ClearRecorded"), Is.False);
            Assert.That(Plates, Is.Zero);
            Assert.That(Call(controller, "RetryPhase"), Is.EqualTo(true));
            AssertStart();
        }

        private void Hit(int count)
        {
            var times = Times;
            int phase = Phase;
            bool scoring = stage == 7 && (phase == 5 || phase == 7);
            var lines = (LineRenderer[])Get(Parts, "incisions");
            var fragments = (Transform[])Get(Step(phase), "fragments");
            for (int i = 0; i < count; i++)
            {
                var expected = Value<Vector3>(controller, "NextWorkContactPoint");
                Assert.That(Call(controller, "SubmitAt", times[i]), Is.EqualTo(true), $"Section {phase}, note {i}");
                Assert.That(Value<Vector3>(Cooking, "CurrentContactPoint"), Is.EqualTo(expected));
                var line = scoring ? lines[(phase == 5 ? 0 : 2) + i] : null;
                if (scoring) Assert.That(line.enabled, Is.False);
                int motion = Value<int>(Cooking, "MotionPhase");
                float duration = (float)RuntimeReflection.InvokeStatic("SashimiBoy.Stage03CookingView", "DurationForPhase", motion);
                // Bracket the contact callback to avoid relying on a rounded float
                // product equalling a potentially extended-precision threshold.
                float contactTime = duration * (float)Get(Cooking, "ContactFraction");
                Call(controller, "AdvancePresentation", contactTime - .0001f);
                Assert.That(Value<bool>(Cooking, "ContactDelivered"), Is.False, $"Early contact {phase}/{i}");
                Call(controller, "AdvancePresentation", .0002f);
                Assert.That(Value<bool>(Cooking, "ContactDelivered"), Is.True,
                    $"Contact missing at section {phase}, note {i}, motion {motion}, progress {Value<float>(Cooking, "MotionProgress01")}, failed {Value<bool>(Run, "Failed")}");
                var contact = ((Transform)Get(Cooking, "contact")).position;
                if (motion == 3 || motion == 8) Assert.That(contact.y, Is.GreaterThan(expected.y + .05f));
                else Assert.That(Vector3.Distance(contact, expected), Is.LessThan(.001f));
                if (stage == 8 && phase == 0)
                {
                    var scaler = (Transform)Get(Parts, "scaler");
                    Vector3 grip = ((Transform)Get(Cooking, "grip")).position;
                    Assert.That(Vector3.Distance(scaler.TransformPoint((Vector3)Get(Parts, "scalerGrip")), grip), Is.LessThan(.001f));
                    // The target is sampled on the fish surface. Measure the
                    // rendered tool at the contact callback, independently of its marker.
                    var vertices = scaler.GetComponent<MeshFilter>().sharedMesh.vertices;
                    var pose = scaler.localToWorldMatrix;
                    float distance = float.PositiveInfinity, lowest = float.PositiveInfinity;
                    foreach (var vertex in vertices)
                    {
                        var world = pose.MultiplyPoint3x4(vertex);
                        distance = Mathf.Min(distance, Vector3.Distance(world, expected));
                        lowest = Mathf.Min(lowest, world.y);
                    }
                    Assert.That(distance, Is.LessThan(.0001f), $"Scaler missed the fish on hit {i + 1}");
                    Assert.That(lowest, Is.EqualTo(expected.y).Within(.0001f), "Grip or back below tooth");
                    Assert.That(Vector3.Distance(scaler.TransformPoint((Vector3)Get(Parts, "scalerContact")), expected), Is.LessThan(.001f));
                }
                if (stage == 8 && (phase == 3 || phase == 4))
                {
                    var knife = (Transform)Get(Cooking, "knifeRoot");
                    Assert.That(Mathf.Abs(Vector3.Dot(knife.up, Vector3.up)), Is.LessThan(.25f));
                }
                if (scoring)
                {
                    Assert.That(line.enabled, Is.True);
                    Assert.That(line.gameObject.activeInHierarchy, Is.True);
                    var mark = line.transform.TransformPoint(line.GetPosition(1));
                    Assert.That(Vector3.Distance(mark, expected), Is.LessThan(.005f));
                }
                Call(controller, "AdvancePresentation", .32f);
                Assert.That(Value<int>(controller, "PendingVisualCuts"), Is.Zero);
                if (fragments.Length > 0)
                {
                    int moved = fragments.Count(p => Quaternion.Angle(Quaternion.identity, p.localRotation) > 1f);
                    Assert.That(moved, Is.EqualTo(Math.Min(i + 1, Quota)), "One visible fragment per earned strike");
                }
                Assert.That(Value<int>(Parts, "CompletedSteps"), Is.EqualTo(phase));
            }
            Assert.That(Value<bool>(Run, "Failed"), Is.False);
        }

        private void FinishSection(bool allNotes = false)
        {
            int phase = Phase;
            var step = Step(phase);
            var target = Target(phase);
            var outputs = (Transform[])Get(step, "outputs");
            var fragments = (Transform[])Get(step, "fragments");
            int owner = Value<int>(Run, "CurrentSurface");
            int pieces = stage == 7 ? 12 : 6;
            bool turn = stage == 7 && phase == 6;
            var pose = target.localRotation;
            AssertVisible(target);
            if (stage == 7 && phase >= 11)
            {
                Assert.That(Quota, Is.EqualTo(phase == 13 ? 12 : 7));
                Assert.That(fragments.Length, Is.EqualTo(Quota));
                Assert.That(((Vector3[])Get(step, "contacts")).Length, Is.EqualTo(Quota));
                Assert.That(target.GetComponent<MeshRenderer>().enabled, Is.False);
                foreach (var fragment in fragments) AssertVisible(fragment);
            }
            Hit(allNotes ? Times.Length : Quota);
            double deadline = Deadline;
            Call(controller, "TickAt", deadline - 1d);
            Assert.That(Phase, Is.EqualTo(phase));
            Assert.That(Value<int>(Parts, "CompletedSteps"), Is.EqualTo(phase));
            Assert.That(Value<bool>(Parts, "Moving"), Is.False);
            AssertVisible(target);
            if (turn) Assert.That(Value<bool>(Parts, "BackFacing"), Is.False);
            if (owner >= 0) Assert.That(Slices, Is.EqualTo((owner + 1) * pieces - 1));

            Call(controller, "TickAt", deadline + 1d);
            Assert.That(Value<int>(controller, "PendingVisualCuts"), Is.EqualTo(1));
            bool lift = stage == 7 && (phase == 5 || phase == 7 || phase >= 11);
            Assert.That(Value<int>(Cooking, "MotionPhase"), Is.EqualTo(lift ? 8 : (int)Get(step, "stroke")));
            Call(controller, "AdvancePresentation", .05f);
            Assert.That(Value<int>(Parts, "CompletedSteps"), Is.EqualTo(phase));
            Call(controller, "AdvancePresentation", .07f);
            Assert.That(Value<bool>(Cooking, "ContactDelivered"), Is.True);
            Assert.That(Value<int>(Parts, "CompletedSteps"), Is.EqualTo(phase + 1));
            foreach (var output in outputs) AssertVisible(output);
            if (outputs.Length > 0 || turn || fragments.Length > 0)
            {
                Assert.That(Value<bool>(Parts, "Moving"), Is.True);
                Call(controller, "TickAt", deadline + 121d);
                Assert.That(Phase, Is.EqualTo(phase));
            }
            if (owner >= 0)
            {
                var surface = ((IList)Get(controller, "fillets"))[owner];
                Assert.That(Value<int>(surface, "CutCount"), Is.EqualTo(pieces));
                Assert.That(Value<bool>(surface, "IsEmpty"), Is.True);
                Assert.That(Slices, Is.EqualTo((owner + 1) * pieces));
            }
            if (stage == 8 && (phase == 1 || (phase >= 5 && phase <= 8)))
                CheckGrouperTransfer(phase, outputs);
            else
                Call(controller, "AdvancePresentation", .8f);
            Call(controller, "TickAt", deadline + 921d);
            Assert.That(Value<bool>(Run, "Failed"), Is.False);
            Assert.That(Phase, Is.EqualTo(phase + 1));
            Assert.That(Value<bool>(Parts, "Moving"), Is.False);
            if (turn) Assert.That(Quaternion.Angle(pose, target.localRotation), Is.EqualTo(180f).Within(.01f));
            if (phase < Sections - 1) AssertVisible(Target(phase + 1));
            if (stage == 8)
            {
                Assert.That(((Transform)Get(Parts, "scaler")).gameObject.activeSelf, Is.False);
                if (phase == 0) AssertVisible((Transform)Get(Cooking, "knifeRoot"));
                if (phase == 6)
                {
                    var halves = Enumerable.Range(7, 4).Select(Target).ToArray();
                    foreach (var half in halves) AssertVisible(half);
                    Assert.That(halves.Select(h => h.localPosition).Distinct().Count(), Is.EqualTo(4));
                }
            }
            if (!(bool)Get(step, "keepTarget")) Assert.That(target.gameObject.activeSelf, Is.False);
            foreach (var output in outputs)
            {
                bool retained = Enumerable.Range(phase + 1, Sections - 1 - phase).Any(index => Target(index) == output);
                Assert.That(output.gameObject.activeInHierarchy, Is.EqualTo(retained), output.name);
            }
        }

        private void CheckGrouperTransfer(int phase, Transform[] outputs)
        {
            // Include pieces waiting on either side and the next one coming
            // back onto the board. Completed portions no longer have a mesh.
            var ordered = phase switch
            {
                1 => new[] {outputs[1], outputs[0]}, // body, head along +Z
                5 => new[] {Target(6), Target(7), Target(8)},
                6 => new[] {Target(10), Target(9), Target(7), Target(8)},
                7 => new[] {Target(10), Target(9), Target(8)},
                8 => new[] {Target(10), Target(9)},
                _ => throw new ArgumentOutOfRangeException(nameof(phase))
            };
            var board = ordered[0].parent;
            var axis = phase == 1 ? board.forward : board.right;
            var extentAxis = new Vector3(Mathf.Abs(axis.x), Mathf.Abs(axis.y), Mathf.Abs(axis.z));
            var renderers = ordered.Select(t => t.GetComponent<MeshRenderer>()).ToArray();
            int samples = 0;
            for (int frame = 0; frame < 80; frame++)
            {
                if (Value<bool>(Parts, "Moving"))
                {
                    samples++;
                    float last = float.NegativeInfinity;
                    foreach (var renderer in renderers)
                    {
                        Assert.That(renderer.enabled && renderer.gameObject.activeInHierarchy, Is.True);
                        var bounds = renderer.bounds;
                        float centre = Vector3.Dot(bounds.center, axis);
                        float radius = Vector3.Dot(bounds.extents, extentAxis);
                        Assert.That(centre - radius, Is.GreaterThanOrEqualTo(last - .00001f),
                            $"Section {phase + 1}, sample {frame}, overlap at {renderer.name}");
                        last = centre + radius;
                    }
                }
                Call(controller, "AdvancePresentation", .01f);
            }
            Assert.That(samples, Is.GreaterThan(40), "Expected to observe the transfer in motion.");
        }

        private static void AssertVisible(Transform item)
        {
            Assert.That(item.gameObject.activeInHierarchy, Is.True, item.name);
            Assert.That(item.GetComponentsInChildren<MeshRenderer>().Any(r => r.enabled && !r.forceRenderingOff),
                Is.True, item.name);
        }

        private static Component Find(string type) => RuntimeReflection.FindActiveComponent("SashimiBoy." + type);
        private static object Get(object target, string field) => RuntimeReflection.GetField(target, field);
        private static void Set(object target, string field, object value) => RuntimeReflection.SetField(target, field, value);
        private static object Call(object target, string method, params object[] args) =>
            RuntimeReflection.Invoke(target, method, args);
        private static T Value<T>(object target, string property) => (T)Call(target, "get_" + property);
    }
}
