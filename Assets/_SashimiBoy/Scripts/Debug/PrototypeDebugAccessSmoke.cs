#if SASHIMI_DEBUG_ACCESS_SMOKE
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace SashimiBoy
{
    /// <summary>Explicit API smoke probe, compiled only by the Issue4 validation builder.</summary>
    public sealed class PrototypeDebugAccessSmoke : MonoBehaviour
    {
        private const string ValidationCompany = "SashimiBoyIssue4Validation";
        private const string ValidationProductPrefix = "SashimiBoyIssue4Validation_";
        private static bool initialized;
        private string reportPath;
        private float startedAt;
        private bool finished;
        private SmokeReport report;

        [Serializable] private sealed class Check { public string name; public bool passed; }
        [Serializable] private sealed class SceneEvidence
        {
            public string scene;
            public int missingScripts, destroyedSerializedReferences, activeCameras, activeMainCameras;
            public int activeAudioListeners, activeEventSystems, enabledSceneDebugHotkeys;
            public int expectedEnabledSceneDebugHotkeys;
            public int saveManagers, gameFlowManagers, transitions, dayWorldFlows, debugCanvases;
        }
        [Serializable] private sealed class SmokeReport
        {
            public string outcome = "Running", error, startedUtc, finishedUtc;
            public string company, product, persistentDataPath, savePath;
            public bool isDevelopmentBuild, policyAllows, syntheticApiInput = true, physicalInputVerified;
            public bool forcedReleaseComponentsTested, qaSaveBoundaryVerified;
            public string humanVerification = "Pending: API smoke does not verify physical keyboard input, visual/audio quality or final save-flow acceptance.";
            public string coverage = "Initial real bootstrap plus direct SceneManager loads of every enabled build scene; no story progression is authored or completed.";
            public string referenceScanLimit = "Runtime scans detect Missing Script components and destroyed serialized Unity objects. Intentional null fields cannot be distinguished from missing asset references; the Editor integrity scan remains required.";
            public List<Check> checks = new List<Check>();
            public List<SceneEvidence> scenes = new List<SceneEvidence>();
            public List<string> errors = new List<string>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Initialize()
        {
            if (Application.isEditor || initialized || !Has("-debugAccessSmoke")) return;
            initialized = true;
            var host = new GameObject("Issue4_ExplicitDebugAccessSmoke");
            DontDestroyOnLoad(host);
            host.AddComponent<PrototypeDebugAccessSmoke>();
        }

        private IEnumerator Start()
        {
            startedAt = Time.realtimeSinceStartup;
            reportPath = Argument("-debugAccessSmokeReport");
            report = new SmokeReport
            {
                startedUtc = DateTime.UtcNow.ToString("o"), company = Application.companyName,
                product = Application.productName, persistentDataPath = Application.persistentDataPath,
                isDevelopmentBuild = Debug.isDebugBuild, policyAllows = PrototypeDebugAccess.IsAllowed
            };
            Application.logMessageReceived += OnLog;
            var routine = Run();
            while (!finished)
            {
                object next = null;
                bool more = false;
                Exception failure = null;
                try { more = routine.MoveNext(); if (more) next = routine.Current; }
                catch (Exception error) { failure = error; }
                if (failure != null) { report.error = failure.ToString(); Finish(1); yield break; }
                if (!more) break;
                yield return next;
            }
            if (!finished) Finish(report.errors.Count == 0 ? 0 : 1);
        }

        private void Update()
        {
            if (!finished && report != null && Time.realtimeSinceStartup - startedAt > 180f)
            {
                report.error = "Player API smoke exceeded 180 seconds.";
                Finish(1);
                StopAllCoroutines();
            }
        }

        private IEnumerator Run()
        {
            Require(!string.IsNullOrEmpty(reportPath) && Path.IsPathRooted(reportPath), "absolute-report-path");
            Require(bool.TryParse(Argument("-debugAccessSmokeExpectedDevelopment"), out bool expectedDevelopment), "expected-build-kind-supplied");
            Require(Debug.isDebugBuild == expectedDevelopment, "actual-player-build-kind");
            Require(PrototypeDebugAccess.IsAllowed == Debug.isDebugBuild, "actual-player-access-policy");
            Require(SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null, "actual-graphics-device-present");
            AssertQaSave();
            yield return null;
            yield return null;
            AssertQaSave();
            Require(Components<SaveManager>().Count == 1 && Components<GameFlowManager>().Count == 1, "bootstrap-singleton-services");
            Require(DebugCanvasCount() == (Debug.isDebugBuild ? 1 : 0), "bootstrap-debug-canvas-policy");

            var save = SaveManager.Instance;
            AssertQaSave(); save.ResetSave();
            AssertQaSave(); save.Current.globalJudgeOffsetMs = 17f; save.Save();
            var testHost = new GameObject("Issue4_ExplicitDebugMethodFixture");
            var hotkeys = testHost.AddComponent<PrototypeDebugHotkeys>();
            if (Debug.isDebugBuild)
            {
                Require(hotkeys.enabled, "development-hotkeys-created-enabled");
                AssertQaSave(); save.ResetSave();
                var first = ContentDefaults.CreateStagesExceptStageOne()[0];
                AssertQaSave(); hotkeys.SimulateClearNextStage();
                Require(save.Current.IsStageCleared(first.stageId) && save.Current.GetPlates(first.fishType) >= first.rewardPlates, "development-existing-clear-reward");
                AssertQaSave(); save.ResetSave();
                AssertQaSave(); hotkeys.GrantAllEquipment();
                Require(ContentDefaults.CreateEquipment().All(item => save.Current.HasEquipment(item.equipmentId)), "development-existing-equipment-grant");
                Require(ContentDefaults.CreateStagesExceptStageOne().All(stage => save.Current.IsStageCleared(stage.stageId)), "development-existing-stage-grant");
                AssertQaSave(); hotkeys.ResetSave();
                Require(JsonUtility.ToJson(save.Current) == JsonUtility.ToJson(SaveData.CreateNew()), "development-existing-reset");
                var panel = PrototypeDebugPanel.Instance;
                Require(panel != null, "development-bootstrap-panel-exists");
                bool enabledBefore = panel.enabled;
                var field = typeof(PrototypeDebugPanel).GetField("panelObject", BindingFlags.Instance | BindingFlags.NonPublic);
                var panelObject = (GameObject)field.GetValue(panel);
                Require(panelObject != null, "development-panel-ui-exists");
                bool visibleBefore = panelObject.activeSelf;
                panel.SendMessage("SetVisible", !visibleBefore, SendMessageOptions.RequireReceiver);
                Require(panelObject.activeSelf != visibleBefore, "development-existing-panel-toggle");
                panel.SendMessage("SetVisible", visibleBefore, SendMessageOptions.RequireReceiver);
                Require(panel.enabled == enabledBefore && panelObject.activeSelf == visibleBefore, "development-existing-disabled-policy-preserved");
            }
            else
            {
                Require(!hotkeys.enabled, "release-serialized-component-disables-itself");
                string before = JsonUtility.ToJson(save.Current), diskBefore = SaveFileHash(save.SavePath);
                hotkeys.enabled = true;
                AssertDenied(hotkeys.SimulateClearNextStage, before, diskBefore, "release-public-clear-noop");
                AssertDenied(hotkeys.GrantAllEquipment, before, diskBefore, "release-public-grant-noop");
                AssertDenied(hotkeys.ResetSave, before, diskBefore, "release-public-reset-noop");
                AssertQaSave(); hotkeys.SendMessage("Update", SendMessageOptions.RequireReceiver);
                Require(JsonUtility.ToJson(save.Current) == before && SaveFileHash(save.SavePath) == diskBefore, "release-forced-update-noop");
                var forcedPanel = testHost.AddComponent<PrototypeDebugPanel>();
                Require(!forcedPanel.enabled && PrototypeDebugPanel.Instance == null, "release-forced-panel-stays-inert");
                forcedPanel.enabled = true;
                forcedPanel.SendMessage("CreateUi", SendMessageOptions.RequireReceiver);
                forcedPanel.SendMessage("SetVisible", true, SendMessageOptions.RequireReceiver);
                forcedPanel.SendMessage("Update", SendMessageOptions.RequireReceiver);
                yield return null; // Also allow naturally scheduled Start/Update after forced re-enable.
                Require(DebugCanvasCount() == 0 && PrototypeDebugPanel.Instance == null, "release-forced-ui-generation-blocked");
                Require(JsonUtility.ToJson(save.Current) == before && SaveFileHash(save.SavePath) == diskBefore, "release-natural-frame-save-unchanged");
                report.forcedReleaseComponentsTested = true;
            }
            Destroy(testHost);
            yield return null;

            Require(SceneManager.sceneCountInBuildSettings > 0, "enabled-build-scenes-present");
            for (int index = 0; index < SceneManager.sceneCountInBuildSettings; index++)
            {
                AssertQaSave(); SaveManager.Instance.ResetSave();
                var operation = SceneManager.LoadSceneAsync(index, LoadSceneMode.Single);
                Require(operation != null, "scene-load-request-" + index);
                yield return operation;
                yield return null;
                yield return null;
                yield return new WaitForSecondsRealtime(.15f);
                AssertQaSave();
                var evidence = InspectScene(SceneManager.GetActiveScene());
                report.scenes.Add(evidence);
                Require(evidence.missingScripts == 0 && evidence.destroyedSerializedReferences == 0, "scene-components-" + evidence.scene);
                Require(evidence.activeAudioListeners == 1 && evidence.activeEventSystems == 1 && evidence.activeMainCameras == 1 && evidence.activeCameras >= 1, "scene-input-audio-camera-" + evidence.scene);
                Require(evidence.saveManagers == 1 && evidence.gameFlowManagers == 1 && evidence.transitions == 1 && evidence.dayWorldFlows == 1, "scene-persistent-services-" + evidence.scene);
                Require(!DayWorldFlow.Active, "direct-scene-inactive-dayworld-" + evidence.scene);
                Require(evidence.enabledSceneDebugHotkeys == evidence.expectedEnabledSceneDebugHotkeys, "existing-scene-debug-policy-" + evidence.scene);
                Require(evidence.debugCanvases == (Debug.isDebugBuild ? 1 : 0), "scene-debug-canvas-policy-" + evidence.scene);
            }
            Require(report.errors.Count == 0, "no-observed-runtime-console-errors");
        }

        private void AssertQaSave()
        {
            string expected = Argument("-debugAccessSmokeProduct");
            Require(Application.companyName == ValidationCompany && !string.IsNullOrEmpty(expected) && expected.StartsWith(ValidationProductPrefix, StringComparison.Ordinal) && Application.productName == expected, "unique-validation-product-identity");
            var save = SaveManager.Instance;
            Require(save != null, "qa-save-service-present");
            string boundary = Path.GetFullPath(Application.persistentDataPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string savePath = Path.GetFullPath(save.SavePath);
            Require(savePath.StartsWith(boundary, StringComparison.OrdinalIgnoreCase), "qa-save-path-boundary");
            report.savePath = savePath; report.qaSaveBoundaryVerified = true;
        }

        private void AssertDenied(Action action, string before, string diskBefore, string name)
        {
            AssertQaSave(); action();
            Require(JsonUtility.ToJson(SaveManager.Instance.Current) == before && SaveFileHash(SaveManager.Instance.SavePath) == diskBefore, name);
        }

        private static SceneEvidence InspectScene(Scene scene)
        {
            var evidence = new SceneEvidence { scene = scene.name, expectedEnabledSceneDebugHotkeys = ExpectedSceneDebugHotkeys(scene.name) };
            foreach (var root in scene.GetRootGameObjects())
                foreach (var component in root.GetComponentsInChildren<Component>(true))
                {
                    if (component == null) { evidence.missingScripts++; continue; }
                    foreach (var field in component.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                    {
                        if (field.IsNotSerialized || (!field.IsPublic && !Attribute.IsDefined(field, typeof(SerializeField)))) continue;
                        var value = field.GetValue(component);
                        if (value is Object asset && asset == null) evidence.destroyedSerializedReferences++;
                        else if (value is Object[] assets) evidence.destroyedSerializedReferences += assets.Count(item => !ReferenceEquals(item, null) && item == null);
                    }
                }
            var cameras = Components<Camera>().Where(item => item.isActiveAndEnabled).ToArray();
            evidence.activeCameras = cameras.Length; evidence.activeMainCameras = cameras.Count(item => item.CompareTag("MainCamera"));
            evidence.activeAudioListeners = Components<AudioListener>().Count(item => item.isActiveAndEnabled);
            evidence.activeEventSystems = Components<EventSystem>().Count(item => item.isActiveAndEnabled);
            evidence.enabledSceneDebugHotkeys = Components<PrototypeDebugHotkeys>().Count(item => item.gameObject.scene == scene && item.enabled);
            evidence.saveManagers = Components<SaveManager>().Count; evidence.gameFlowManagers = Components<GameFlowManager>().Count;
            evidence.transitions = Components<SceneTransitionService>().Count; evidence.dayWorldFlows = Components<DayWorldFlow>().Count;
            evidence.debugCanvases = DebugCanvasCount();
            return evidence;
        }

        private static int ExpectedSceneDebugHotkeys(string sceneName)
        {
            // Direct scene loads use a fresh save with DayWorld inactive. The shipped
            // Stage1/2/3 scenes keep one enabled development hotkey component on this
            // path. Stage1/2 bridge suppression applies to active story entry instead.
            // Release components must still disable themselves regardless of that baseline.
            if (!Debug.isDebugBuild) return 0;
            return sceneName == "Stage01_Salmon" || sceneName == "Stage02_Rockfish" ||
                sceneName == "Stage03_Flounder" ? 1 : 0;
        }

        private static List<T> Components<T>() where T : Component => Resources.FindObjectsOfTypeAll<T>().Where(item => item != null && item.gameObject.scene.IsValid()).ToList();
        private static int DebugCanvasCount() => Components<Canvas>().Count(item => item.name == "PrototypeDebugPanel_Canvas");
        private static string SaveFileHash(string path)
        {
            if (!File.Exists(path)) return "absent";
            using (var hash = SHA256.Create()) return BitConverter.ToString(hash.ComputeHash(File.ReadAllBytes(path))).Replace("-", "").ToLowerInvariant();
        }
        private void Require(bool condition, string name)
        {
            report.checks.Add(new Check { name = name, passed = condition });
            if (!condition) throw new InvalidOperationException("Issue4 API smoke failed: " + name);
        }
        private void OnLog(string message, string stackTrace, LogType kind)
        {
            if ((kind == LogType.Error || kind == LogType.Exception || kind == LogType.Assert) && report.errors.Count < 100) report.errors.Add(message + "\n" + stackTrace);
        }
        private void Finish(int code)
        {
            if (finished) return;
            finished = true; report.outcome = code == 0 ? "Passed" : "Failed";
            report.finishedUtc = DateTime.UtcNow.ToString("o");
            Application.logMessageReceived -= OnLog;
            try
            {
                if (string.IsNullOrEmpty(reportPath) || !Path.IsPathRooted(reportPath)) throw new InvalidOperationException("No absolute report path was supplied.");
                Directory.CreateDirectory(Path.GetDirectoryName(reportPath));
                File.WriteAllText(reportPath, JsonUtility.ToJson(report, true));
            }
            catch (Exception error) { Debug.LogError(error); code = 1; }
            if (code != 0) Debug.LogError("[Issue4DebugAccessSmoke] Failed: " + report.error);
            else Debug.Log("[Issue4DebugAccessSmoke] Passed API smoke; physical keyboard and Owner verification remain pending.");
            Application.Quit(code);
        }
        private static bool Has(string name) => Array.IndexOf(Environment.GetCommandLineArgs(), name) >= 0;
        private static string Argument(string name)
        {
            var args = Environment.GetCommandLineArgs(); int index = Array.IndexOf(args, name);
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
        }
    }
}
#endif
