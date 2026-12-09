using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using Object = UnityEngine.Object;

namespace SashimiBoy.Tests
{
    // These exercise the allowed Editor path with real component lifecycles.
    // Actual Development/Release Player evidence separately verifies the build boundary.
    public sealed class PrototypeDebugAccessPlayModeTests
    {
        [Test]
        public void AllowedDebugActions_KeepGrantResetAndSimulatedClearInAnIsolatedSave()
        {
            using (var fixture = new IsolatedDebugFixture())
            {
                Assert.That(RuntimeReflection.InvokeStatic("SashimiBoy.PrototypeDebugAccess", "get_IsAllowed"), Is.EqualTo(true));
                Assert.That(RuntimeReflection.InvokeStatic("SashimiBoy.DayWorldFlow", "get_Active"), Is.EqualTo(false));
                Call(fixture.Hotkeys, "GrantAllEquipment");
                var equipment = (IEnumerable)RuntimeReflection.InvokeStatic("SashimiBoy.ContentDefaults", "CreateEquipment");
                foreach (object item in equipment)
                    Assert.That(Call(fixture.Current, "HasEquipment", Field(item, "equipmentId")), Is.EqualTo(true));
                var stages = (IEnumerable)RuntimeReflection.InvokeStatic("SashimiBoy.ContentDefaults", "CreateStagesExceptStageOne");
                foreach (object stage in stages)
                {
                    string id = (string)Field(stage, "stageId");
                    Assert.That(Call(fixture.Current, "IsStageCleared", id), Is.EqualTo(true));
                    Assert.That(Call(fixture.Current, "IsStageUnlocked", id), Is.EqualTo(true));
                }

                Call(fixture.Hotkeys, "ResetSave");
                Assert.That(JsonUtility.ToJson(fixture.Current), Is.EqualTo(JsonUtility.ToJson(RuntimeReflection.InvokeStatic("SashimiBoy.SaveData", "CreateNew"))));
                Call(fixture.Hotkeys, "SimulateClearNextStage");
                Assert.That(Call(fixture.Current, "IsStageCleared", "STAGE_02_ROCKFISH"), Is.EqualTo(true), "Preserve the existing debug target order.");
                Assert.That(Call(fixture.Current, "IsStageUnlocked", "STAGE_03_SOLE"), Is.EqualTo(true));
                Assert.That(Field(fixture.Current, "currentStageId"), Is.EqualTo("STAGE_03_SOLE"));
                object rockfish = Enum.Parse(RuntimeReflection.RuntimeType("SashimiBoy.FishType"), "Rockfish");
                Assert.That(Call(fixture.Current, "GetPlates", rockfish), Is.EqualTo(1));
                Assert.That(File.Exists(fixture.ProfilePath), Is.False, "The fixture disables disk writes; never touch the user's save.");
                fixture.AssertCameraAndInputOwnersUnchanged();
            }
        }

        [Test]
        public void AllowedPanelToggle_ChangesOnlyItsOwnVisibilityNotProgressCameraOrCursor()
        {
            using (var fixture = new IsolatedDebugFixture())
            {
                string before = JsonUtility.ToJson(fixture.Current);
                var panel = (GameObject)Field(fixture.Panel, "panelObject");
                Assert.That(panel, Is.Not.Null);
                Assert.That(panel.activeSelf, Is.False);
                var lockState = Cursor.lockState;
                bool cursorVisible = Cursor.visible;
                Call(fixture.Panel, "SetVisible", true);
                Assert.That(panel.activeSelf, Is.True, "Editor/Development debug UI must remain usable.");
                Call(fixture.Panel, "SetVisible", false);
                Assert.That(panel.activeSelf, Is.False);
                Assert.That(JsonUtility.ToJson(fixture.Current), Is.EqualTo(before));
                Assert.That(Cursor.lockState, Is.EqualTo(lockState));
                Assert.That(Cursor.visible, Is.EqualTo(cursorVisible));
                Assert.That(File.Exists(fixture.ProfilePath), Is.False);
                fixture.AssertCameraAndInputOwnersUnchanged();
            }
        }

        [Test]
        public void ExistingTitleAndDayWorldSuppression_IsNotUndoneByAllowedBuildChecks()
        {
            using (var fixture = new IsolatedDebugFixture())
            {
                var directorObject = new GameObject("Issue4_TestDirector");
                directorObject.transform.SetParent(fixture.Root.transform, false);
                Component director = RuntimeReflection.AddComponent(directorObject, "SashimiBoy.DayWorldSceneDirector");
                var menu = new GameObject("Issue4_TestMenu");
                menu.transform.SetParent(directorObject.transform, false);
                RuntimeReflection.SetField(director, "menuRoot", menu);
                Call(director, "Start");
                Assert.That(((Behaviour)fixture.Panel).enabled, Is.False, "The existing title director owns this suppression.");
                ((Behaviour)fixture.Hotkeys).enabled = false;
                RuntimeReflection.SetField(Field(fixture.Current, "dayWorld"), "active", true);
                string before = JsonUtility.ToJson(fixture.Current);
                Call(fixture.Hotkeys, "Awake");
                // Invoke directly even while disabled to catch accidental enabled=true restoration.
                Call(fixture.Hotkeys, "Update");
                Call(fixture.Panel, "Update");
                Assert.That(((Behaviour)fixture.Hotkeys).enabled, Is.False);
                Assert.That(((Behaviour)fixture.Panel).enabled, Is.False);
                Assert.That(JsonUtility.ToJson(fixture.Current), Is.EqualTo(before));
                fixture.AssertCameraAndInputOwnersUnchanged();
            }
        }

        private static object Call(object target, string method, params object[] arguments) => RuntimeReflection.Invoke(target, method, arguments);
        private static object Field(object target, string name) => RuntimeReflection.GetField(target, name);

        private sealed class IsolatedDebugFixture : IDisposable
        {
            private readonly Dictionary<string, object> singletons = new Dictionary<string, object>();
            private readonly Dictionary<Behaviour, bool> debugEnabled = new Dictionary<Behaviour, bool>();
            private readonly Dictionary<Camera, CameraState> cameras = new Dictionary<Camera, CameraState>();
            private readonly int[] listenerIds, eventSystemIds;
            private readonly CursorLockMode cursorLock;
            private readonly bool cursorVisible;
            private readonly string defaultSavePath, originalSaveJson;
            private readonly byte[] defaultSaveBytes;
            private readonly bool defaultSaveExisted;
            private readonly object originalSave;
            public GameObject Root { get; private set; }
            public Component Save { get; private set; }
            public Component Hotkeys { get; private set; }
            public Component Panel { get; private set; }
            public object Current => Field(Save, "current");
            public string ProfilePath => (string)Call(Save, "get_SavePath");

            public IsolatedDebugFixture()
            {
                cursorLock = Cursor.lockState;
                cursorVisible = Cursor.visible;
                defaultSavePath = Path.Combine(Application.persistentDataPath, "sashimi_boy_save.json");
                defaultSaveExisted = File.Exists(defaultSavePath);
                defaultSaveBytes = defaultSaveExisted ? File.ReadAllBytes(defaultSavePath) : null;
                foreach (string name in new[] { "SaveManager", "GameFlowManager", "DayWorldFlow", "PrototypeDebugPanel" })
                {
                    Type type = RuntimeReflection.RuntimeType("SashimiBoy." + name);
                    singletons[name] = type.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static).GetValue(null);
                }
                var originalManager = singletons["SaveManager"] as Component;
                if (originalManager != null) originalSave = Field(originalManager, "current");
                originalSaveJson = Serialize(originalSave);
                foreach (string name in new[] { "PrototypeDebugPanel", "PrototypeDebugHotkeys" })
                    foreach (Behaviour component in Resources.FindObjectsOfTypeAll(RuntimeReflection.RuntimeType("SashimiBoy." + name)).OfType<Behaviour>().Where(c => c.gameObject.scene.IsValid()))
                        debugEnabled[component] = component.enabled;
                foreach (Camera camera in SceneComponents<Camera>()) cameras[camera] = new CameraState(camera);
                listenerIds = OwnerIds<AudioListener>();
                eventSystemIds = OwnerIds<EventSystem>();
                try
                {
                    foreach (string name in singletons.Keys) RuntimeReflection.SetSingleton("SashimiBoy." + name, null);
                    Root = new GameObject("Issue4_IsolatedDebugFixture");
                    Root.SetActive(false);
                    Save = RuntimeReflection.AddComponent(Root, "SashimiBoy.SaveManager");
                    RuntimeReflection.SetField(Save, "loadOnAwake", false);
                    RuntimeReflection.SetField(Save, "autoSaveOnChange", false);
                    RuntimeReflection.SetField(Save, "current", RuntimeReflection.InvokeStatic("SashimiBoy.SaveData", "CreateNew"));
                    RuntimeReflection.AddComponent(Root, "SashimiBoy.GameFlowManager");
                    Hotkeys = RuntimeReflection.AddComponent(Root, "SashimiBoy.PrototypeDebugHotkeys");
                    RuntimeReflection.SetField(Hotkeys, "showToast", false);
                    Panel = RuntimeReflection.AddComponent(Root, "SashimiBoy.PrototypeDebugPanel");
                    Root.SetActive(true);
                    Call(Save, "ConfigureValidationProfile", "issue4-debug-" + Guid.NewGuid().ToString("N"));
                    Assert.That(File.Exists(ProfilePath), Is.False);
                    Assert.That(Path.GetFullPath(ProfilePath), Is.Not.EqualTo(Path.GetFullPath(defaultSavePath)));
                }
                catch { Dispose(); throw; }
            }

            public void AssertCameraAndInputOwnersUnchanged()
            {
                Assert.That(SceneComponents<Camera>().Select(c => c.GetInstanceID()), Is.EquivalentTo(cameras.Keys.Select(c => c.GetInstanceID())));
                foreach (var item in cameras) item.Value.AssertUnchanged(item.Key);
                Assert.That(OwnerIds<AudioListener>(), Is.EqualTo(listenerIds));
                Assert.That(OwnerIds<EventSystem>(), Is.EqualTo(eventSystemIds));
            }

            public void Dispose()
            {
                try { if (Root != null) Object.DestroyImmediate(Root); }
                finally
                {
                    foreach (var item in singletons) RuntimeReflection.SetSingleton("SashimiBoy." + item.Key, item.Value);
                    foreach (var item in debugEnabled) if (item.Key != null) item.Key.enabled = item.Value;
                    Cursor.lockState = cursorLock;
                    Cursor.visible = cursorVisible;
                }
                Assert.That(Serialize(originalSave), Is.EqualTo(originalSaveJson), "The original singleton's save object must remain unchanged.");
                Assert.That(File.Exists(defaultSavePath), Is.EqualTo(defaultSaveExisted), "Do not create or delete the user's save.");
                if (defaultSaveExisted) Assert.That(File.ReadAllBytes(defaultSavePath), Is.EqualTo(defaultSaveBytes), "Do not write to the user's save.");
            }

            private static string Serialize(object value) => value == null ? "null" : JsonUtility.ToJson(value);
            private static T[] SceneComponents<T>() where T : Component => Resources.FindObjectsOfTypeAll<T>().Where(c => c.gameObject.scene.IsValid()).ToArray();
            private static int[] OwnerIds<T>() where T : Behaviour => SceneComponents<T>().Where(c => c.isActiveAndEnabled).Select(c => c.GetInstanceID()).OrderBy(id => id).ToArray();
            private sealed class CameraState
            {
                private readonly bool enabled, active;
                private readonly Vector3 position;
                private readonly Quaternion rotation;
                public CameraState(Camera camera) { enabled = camera.enabled; active = camera.gameObject.activeSelf; position = camera.transform.position; rotation = camera.transform.rotation; }
                public void AssertUnchanged(Camera camera)
                {
                    Assert.That(camera.enabled, Is.EqualTo(enabled));
                    Assert.That(camera.gameObject.activeSelf, Is.EqualTo(active));
                    Assert.That(camera.transform.position, Is.EqualTo(position));
                    Assert.That(camera.transform.rotation, Is.EqualTo(rotation));
                }
            }
        }
    }
}
