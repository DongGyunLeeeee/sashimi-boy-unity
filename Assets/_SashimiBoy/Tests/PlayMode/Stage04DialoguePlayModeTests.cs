using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace SashimiBoy.Tests
{
    public sealed class Stage04DialoguePlayModeTests
    {
        private Component save, flow, actor, rig, runner;
        private object originalSave, originalAuto, originalPath;
        private float originalTimeScale, horizontalSensitivity, verticalSensitivity, moveSpeed;
        private bool saveCaptured, controlsCaptured;
        private CursorLockMode originalCursorLock;
        private bool originalCursorVisible;
        private string profilePath, baselineJson, defaultPath;
        private byte[] profileBytes, defaultBytes;
        private bool defaultExisted;
        private readonly Dictionary<GameObject, bool> npcActivity = new Dictionary<GameObject, bool>();

        private static object Get(object target, string name) => RuntimeReflection.GetField(target, name);
        private static void Set(object target, string name, object value) => RuntimeReflection.SetField(target, name, value);
        private static object Call(object target, string method, params object[] arguments) => RuntimeReflection.Invoke(target, method, arguments);
        private static Component Find(string type) => RuntimeReflection.FindActiveComponent("SashimiBoy." + type);
        private static object Beat(string name) => Enum.Parse(RuntimeReflection.RuntimeType("SashimiBoy.DayWorldBeat"), name);
        private object Current => Get(save, "current");

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            originalTimeScale = Time.timeScale;
            originalCursorLock = Cursor.lockState;
            originalCursorVisible = Cursor.visible;
            Time.timeScale = 1f;
            defaultPath = Path.Combine(Application.persistentDataPath, "sashimi_boy_save.json");
            defaultExisted = File.Exists(defaultPath);
            defaultBytes = defaultExisted ? File.ReadAllBytes(defaultPath) : null;
            yield return SceneManager.LoadSceneAsync("Bootstrap");
            yield return null;
            save = Find("SaveManager"); flow = Find("DayWorldFlow");
            Assert.That(save, Is.Not.Null); Assert.That(flow, Is.Not.Null);
            originalSave = Current; originalAuto = Get(save, "autoSaveOnChange"); originalPath = Get(save, "validationSavePath");
            saveCaptured = true;
            // Configure isolation before loading a world scene: SceneLoaded may commit a checkpoint.
            Call(save, "ConfigureValidationProfile", "stage4-dialogue-" + Guid.NewGuid().ToString("N"));
            Set(save, "autoSaveOnChange", false);
            Set(save, "current", RuntimeReflection.InvokeStatic("SashimiBoy.SaveData", "CreateNew"));
            var progress = Get(Current, "dayWorld");
            Set(progress, "active", true); Set(progress, "day", 3); Set(progress, "beat", Beat("Complete"));
            Set(progress, "nightsSlept", 3); Set(progress, "pendingStageClear", 3);
            foreach (string id in new[] { "STAGE_01_SALMON", "STAGE_02_ROCKFISH", "STAGE_03_SOLE" })
            { Call(Current, "UnlockStage", id); Call(Current, "MarkStageCleared", id); }
            // Existing Stage3 clear already records Mullet as next; this does not unlock Day4 gameplay.
            Call(Current, "UnlockStage", "STAGE_04_MULLET"); Set(Current, "currentStageId", "STAGE_04_MULLET");
            foreach (string id in new[] { "SamplePackDrumKit", "DawSoftware", "Plugin" })
            { ((IList)Get(Current, "ownedEquipmentIds")).Add(id); ((IList)Get(progress, "placedEquipment")).Add(id); }
            foreach (int day in new[] { 1, 2, 3 }) ((IList)Get(progress, "practicedDays")).Add(day);
            foreach (string id in new[] { "1:misuk", "1:cheolsu", "2:seongho", "2:minjae", "3:junseok", "3:cheolsu", "3:jaehoon" })
                ((IList)Get(progress, "completedDialogues")).Add(id);
            Call(flow, "SetBusy", false);
            yield return SceneManager.LoadSceneAsync("Street");
            yield return new WaitForSecondsRealtime(.35f);
            actor = Find("SimpleTopDownPlayerController"); rig = Find("KevinFirstPersonCameraRig");
            Assert.That(actor, Is.Not.Null); Assert.That(rig, Is.Not.Null);
            horizontalSensitivity = (float)Get(rig, "horizontalSensitivity");
            verticalSensitivity = (float)Get(rig, "verticalSensitivity"); moveSpeed = (float)Get(actor, "moveSpeed");
            controlsCaptured = true;
            Set(rig, "horizontalSensitivity", 0f); Set(rig, "verticalSensitivity", 0f); Set(actor, "moveSpeed", 0f);
            Call(rig, "RestoreStageEntryView", 0f, 0f);
            profilePath = (string)Call(save, "get_SavePath");
            Assert.That(Path.GetFullPath(profilePath), Is.Not.EqualTo(Path.GetFullPath(defaultPath)));
            Assert.That(File.Exists(profilePath), Is.False, "Use a fresh validation profile.");
            Call(save, "Save");
            profileBytes = File.ReadAllBytes(profilePath);
            // Snapshot after normal scene-entry checkpoint handling, not before it.
            baselineJson = JsonUtility.ToJson(Current);
        }

        [TearDown]
        public void TearDown()
        {
            try
            {
                if (runner != null && (bool)Call(runner, "get_IsRunning")) Call(runner, "Cancel");
                foreach (var state in npcActivity) if (state.Key != null) state.Key.SetActive(state.Value);
                if (controlsCaptured && rig != null && actor != null)
                {
                    Set(rig, "horizontalSensitivity", horizontalSensitivity); Set(rig, "verticalSensitivity", verticalSensitivity);
                    Set(actor, "moveSpeed", moveSpeed);
                }
            }
            finally
            {
                if (saveCaptured && save != null)
                { Set(save, "current", originalSave); Set(save, "autoSaveOnChange", originalAuto); Set(save, "validationSavePath", originalPath); }
                if (flow != null) Call(flow, "SetBusy", false);
                Time.timeScale = originalTimeScale; Cursor.lockState = originalCursorLock; Cursor.visible = originalCursorVisible;
            }
            Assert.That(File.Exists(defaultPath), Is.EqualTo(defaultExisted), "Never create/delete the user save.");
            if (defaultExisted) Assert.That(File.ReadAllBytes(defaultPath), Is.EqualTo(defaultBytes), "Never modify the user save.");
        }

        [UnityTest]
        public IEnumerator PreparedStage4Encounters_UseExistingDialogueLifecycle_WithoutExposingOrChangingCompletedDay3()
        {
            var rows = new[] {
                new[] { "seongho", "seongho_day4", "Work" },
                new[] { "minjae", "minjae_day4", "AfterWorkConversation" },
                new[] { "misuk", "misuk_day4", "EveningConversation" }
            };
            foreach (var row in rows)
            {
                var npc = Resources.FindObjectsOfTypeAll(RuntimeReflection.RuntimeType("SashimiBoy.DayWorldNpc"))
                    .Cast<Component>().Single(item => item.gameObject.scene == SceneManager.GetActiveScene() && (string)Get(item, "npcId") == row[0]);
                runner = (Component)Get(npc, "runner");
                Assert.That(runner, Is.Not.Null);
                Assert.That(Call(npc, "get_IsAvailable"), Is.EqualTo(false), "Prepared Day4 content must not enter the normal Day3 route.");
                Call(npc, "Interact", actor.gameObject);
                Assert.That(Call(runner, "get_IsRunning"), Is.EqualTo(false));
                npcActivity[npc.gameObject] = npc.gameObject.activeSelf;
                npc.gameObject.SetActive(true); // Test-only access to the existing actor, not a Day4 world unlock.
                PlaceActorFacing(npc);
                yield return null;
                var pose = new ConversationPose(actor.gameObject, rig);
                var expected = (IList)RuntimeReflection.InvokeStatic("SashimiBoy.DayWorldScenario", "Lines", row[1]);
                Assert.That(expected.Count, Is.GreaterThan(0), row[1]);
                using (var events = new RunnerEvents(runner))
                {
                    // Bypass only the dormant availability gate. The same private production body owns presentation/release.
                    Call(npc, "BeginConversation", actor.gameObject, 4, Beat(row[2]));
                    AssertConversationRunning(expected);
                    Assert.That(events.started, Is.EqualTo(1));
                    yield return null;
                    Call(runner, "Cancel");
                    Assert.That(events.cancelled, Is.EqualTo(1)); Assert.That(events.finished, Is.Zero);
                    yield return new WaitForSecondsRealtime(.35f);
                    AssertConversationReleased(pose);
                    AssertSaveUnchanged();

                    Call(npc, "BeginConversation", actor.gameObject, 4, Beat(row[2]));
                    AssertConversationRunning(expected);
                    Assert.That(events.started, Is.EqualTo(2));
                    int remaining = expected.Count + 1;
                    while ((bool)Call(runner, "get_IsRunning") && remaining-- > 0)
                    {
                        AssertDisplayedCurrentLine();
                        int before = (int)Get(runner, "index");
                        object line = ((IList)Get(runner, "activeLines"))[before];
                        if (Get(line, "kind").ToString() == "Action") Call(runner, "Advance");
                        else ((Button)Get(Get(runner, "dialogueUI"), "nextButton")).onClick.Invoke();
                        if ((bool)Call(runner, "get_IsRunning")) Assert.That(Get(runner, "index"), Is.EqualTo(before + 1), "One existing next-button action advances exactly one line.");
                        else Assert.That(before, Is.EqualTo(expected.Count - 1));
                    }
                    Assert.That(remaining, Is.GreaterThanOrEqualTo(0), "Dialogue must terminate within its authored line count.");
                    Assert.That(Call(runner, "get_IsRunning"), Is.EqualTo(false));
                    Assert.That(events.finished, Is.EqualTo(1)); Assert.That(events.cancelled, Is.EqualTo(1));
                    Call(runner, "Advance"); Call(runner, "Cancel");
                    Assert.That(events.finished, Is.EqualTo(1)); Assert.That(events.cancelled, Is.EqualTo(1));
                    yield return new WaitForSecondsRealtime(.35f);
                    AssertConversationReleased(pose);
                    AssertSaveUnchanged();
                }
                npc.gameObject.SetActive(npcActivity[npc.gameObject]);
            }
        }

        private void PlaceActorFacing(Component npc)
        {
            var controller = actor.GetComponent<CharacterController>();
            bool enabled = controller.enabled;
            controller.enabled = false;
            Vector3 position = npc.transform.position + npc.transform.forward * 1.25f;
            position.y = actor.transform.position.y;
            actor.transform.position = position;
            controller.enabled = enabled;
            var camera = (Camera)Get(rig, "controlledCamera");
            Vector3 direction = ((Transform)Get(npc, "faceAnchor")).position - camera.transform.position;
            Vector3 angles = Quaternion.LookRotation(direction).eulerAngles;
            Call(rig, "RestoreStageEntryView", angles.y - actor.transform.eulerAngles.y, angles.x);
        }

        private void AssertConversationRunning(IList expected)
        {
            Assert.That(Call(runner, "get_IsRunning"), Is.EqualTo(true));
            Assert.That(Call(flow, "get_Busy"), Is.EqualTo(true));
            Assert.That(Call(rig, "get_IsInputBlocked"), Is.EqualTo(true));
            Assert.That(Call(actor, "get_InputEnabled"), Is.EqualTo(false));
            Assert.That(Get(Get(rig, "interactionSensor"), "inputEnabled"), Is.EqualTo(false));
            var actual = (IList)Get(runner, "activeLines");
            Assert.That(actual.Count, Is.EqualTo(expected.Count));
            for (int i = 0; i < expected.Count; i++)
                foreach (string field in new[] { "speaker", "text", "kind", "actionId", "sourcePage" })
                    Assert.That(Get(actual[i], field), Is.EqualTo(Get(expected[i], field)), field + " at line " + i);
            AssertOwners();
        }

        private void AssertDisplayedCurrentLine()
        {
            object line = ((IList)Get(runner, "activeLines"))[(int)Get(runner, "index")];
            object ui = Get(runner, "dialogueUI");
            var root = (GameObject)Get(ui, "root");
            string kind = Get(line, "kind").ToString();
            if (kind == "Action")
            {
                Assert.That(root.activeSelf, Is.False, "Actions retain the existing non-spoken presentation.");
                string action = (string)Get(line, "actionId");
                if (action == "kevin_quiet" || action == "motorcycle_depart")
                {
                    var toast = Find("ToastUI");
                    Assert.That(toast, Is.Not.Null);
                    Assert.That(((Text)Get(toast, "messageText")).text, Is.EqualTo(Get(line, "text")));
                }
            }
            else
            {
                Assert.That(root.activeSelf, Is.True);
                Assert.That(((Text)Get(ui, "speakerText")).text, Is.EqualTo(Get(line, "speaker")));
                var body = (Text)Get(ui, "bodyText");
                Assert.That(body.text, Is.EqualTo(Get(line, "text")));
                Assert.That(body.fontStyle, Is.EqualTo(kind == "Thought" ? FontStyle.Italic : FontStyle.Normal));
            }
        }

        private void AssertConversationReleased(ConversationPose pose)
        {
            Assert.That(Call(runner, "get_IsRunning"), Is.EqualTo(false));
            Assert.That(((GameObject)Get(Get(runner, "dialogueUI"), "root")).activeSelf, Is.False);
            Assert.That(Call(flow, "get_Busy"), Is.EqualTo(false));
            Assert.That(RuntimeReflection.InvokeStatic("SashimiBoy.DayWorldFlow", "get_InputSuppressed"), Is.EqualTo(false));
            Assert.That(Call(rig, "get_IsInputBlocked"), Is.EqualTo(false));
            Assert.That(Call(actor, "get_InputEnabled"), Is.EqualTo(true));
            Assert.That(Get(Get(rig, "interactionSensor"), "inputEnabled"), Is.EqualTo(true));
            pose.AssertRestored(); AssertOwners();
        }

        private void AssertSaveUnchanged()
        {
            Assert.That(JsonUtility.ToJson(Current), Is.EqualTo(baselineJson), "Dialogue validation must not advance the completed Day3 save.");
            Assert.That(File.ReadAllBytes(profilePath), Is.EqualTo(profileBytes), "Dialogue validation must not write its fixture save.");
        }

        private static void AssertOwners()
        {
            Assert.That(Resources.FindObjectsOfTypeAll<Camera>().Count(c => c.gameObject.scene.IsValid() && c.isActiveAndEnabled && c.CompareTag("MainCamera")), Is.EqualTo(1));
            Assert.That(Resources.FindObjectsOfTypeAll<AudioListener>().Count(c => c.gameObject.scene.IsValid() && c.isActiveAndEnabled), Is.EqualTo(1));
            Assert.That(Resources.FindObjectsOfTypeAll<EventSystem>().Count(c => c.gameObject.scene.IsValid() && c.isActiveAndEnabled), Is.EqualTo(1));
        }

        private sealed class RunnerEvents : IDisposable
        {
            public int started, finished, cancelled;
            private readonly Component runner;
            private readonly Action onStarted, onFinished, onCancelled;
            public RunnerEvents(Component runner)
            {
                this.runner = runner;
                onStarted = () => started++; onFinished = () => finished++; onCancelled = () => cancelled++;
                Bind("OnDialogueStarted", onStarted, true); Bind("OnDialogueFinished", onFinished, true); Bind("OnDialogueCancelled", onCancelled, true);
            }
            private void Bind(string name, Action handler, bool add)
            {
                var info = runner.GetType().GetEvent(name, BindingFlags.Instance | BindingFlags.Public);
                if (add) info.AddEventHandler(runner, handler); else info.RemoveEventHandler(runner, handler);
            }
            public void Dispose()
            { Bind("OnDialogueStarted", onStarted, false); Bind("OnDialogueFinished", onFinished, false); Bind("OnDialogueCancelled", onCancelled, false); }
        }

        private sealed class ConversationPose
        {
            private readonly Camera camera;
            private readonly Vector3 position;
            private readonly Quaternion rotation;
            private readonly float fov;
            private readonly Renderer[] heads;
            private readonly ShadowCastingMode[] shadows;
            public ConversationPose(GameObject actor, Component rig)
            {
                camera = (Camera)Get(rig, "controlledCamera"); position = camera.transform.localPosition;
                rotation = camera.transform.localRotation; fov = camera.fieldOfView;
                Component body = actor.GetComponentInChildren(RuntimeReflection.RuntimeType("SashimiBoy.KevinBodyRig"), true);
                heads = (Renderer[])Get(body, "headRenderers"); shadows = heads.Select(r => r.shadowCastingMode).ToArray();
            }
            public void AssertRestored()
            {
                Assert.That(Vector3.Distance(camera.transform.localPosition, position), Is.LessThan(.001f));
                Assert.That(Quaternion.Angle(camera.transform.localRotation, rotation), Is.LessThan(.01f));
                Assert.That(camera.fieldOfView, Is.EqualTo(fov).Within(.0001f));
                Assert.That(heads.Select(r => r.shadowCastingMode).ToArray(), Is.EqualTo(shadows));
            }
        }
    }
}
