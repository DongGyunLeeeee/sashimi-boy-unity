using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SashimiBoy.Tests
{
    // Real world objects and isolated disk saves. The receipt is synthetic here;
    // Stage04MulletGameplayPlayModeTests owns the actual judged rhythm completion.
    public sealed partial class Day4ProgressionPlayModeTests
    {
        Component manager, flow;
        object originalSave, originalAuto, originalPath;
        bool captured;
        float originalTimeScale;
        object Current => Get(manager, "current");
        object Progress => Get(Current, "dayWorld");
        string Beat => Get(Progress, "beat").ToString();
        static object Get(object value, string name) => RuntimeReflection.GetField(value, name);
        static void Set(object value, string name, object data) => RuntimeReflection.SetField(value, name, data);
        static object Call(object value, string name, params object[] args) => RuntimeReflection.Invoke(value, name, args);
        static object EnumValue(string type, string name) => Enum.Parse(RuntimeReflection.RuntimeType("SashimiBoy." + type), name);
        static object Rule(string name, params object[] args) => RuntimeReflection.InvokeStatic("SashimiBoy.DayWorldRules", name, args);
        static Component Find(string name) => RuntimeReflection.FindActiveComponent("SashimiBoy." + name);
        static Component[] All(string name) => Resources.FindObjectsOfTypeAll(RuntimeReflection.RuntimeType("SashimiBoy." + name)).Cast<Component>()
            .Where(value => value.gameObject.scene == SceneManager.GetActiveScene()).ToArray();
        static GameObject Actor => Find("SimpleTopDownPlayerController").gameObject;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            originalTimeScale = Time.timeScale; Time.timeScale = 1f;
            yield return SceneManager.LoadSceneAsync("Bootstrap"); yield return null;
            manager = Find("SaveManager"); flow = Find("DayWorldFlow");
            originalSave = Current; originalAuto = Get(manager, "autoSaveOnChange"); originalPath = Get(manager, "validationSavePath"); captured = true;
            Call(manager, "ConfigureValidationProfile", "day4-world-" + Guid.NewGuid().ToString("N"));
            Set(manager, "autoSaveOnChange", true);
            Set(manager, "current", RuntimeReflection.InvokeStatic("SashimiBoy.SaveData", "CreateNew"));
            Set(Progress, "active", true); Set(Progress, "day", 3); Set(Progress, "nightsSlept", 3);
            Set(Progress, "beat", EnumValue("DayWorldBeat", "Complete")); Set(Progress, "pendingStageClear", 3);
            Set(Current, "currentStageId", "STAGE_03_SOLE");
            foreach (string id in new[] { "STAGE_01_SALMON", "STAGE_02_ROCKFISH", "STAGE_03_SOLE" })
            { Call(Current, "UnlockStage", id); Call(Current, "MarkStageCleared", id); }
            foreach (string id in new[] { "SamplePackDrumKit", "DawSoftware", "Plugin" })
            { ((IList)Get(Current, "ownedEquipmentIds")).Add(id); ((IList)Get(Progress, "placedEquipment")).Add(id); }
            foreach (int day in new[] { 1, 2, 3 }) ((IList)Get(Progress, "practicedDays")).Add(day);
            foreach (string id in new[] { "1:misuk", "1:cheolsu", "2:seongho", "2:minjae", "3:junseok", "3:cheolsu", "3:jaehoon" })
                ((IList)Get(Progress, "completedDialogues")).Add(id);
            Call(manager, "Save"); Call(manager, "LoadOrCreate"); Call(manager, "RaiseChanged"); Call(flow, "SetBusy", false);
            yield return new WaitForSecondsRealtime(.35f);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            // Destroy world interactions while the isolated save is still selected.
            yield return SceneManager.LoadSceneAsync("Bootstrap"); yield return null;
            if (captured && manager != null)
            { Set(manager, "current", originalSave); Set(manager, "autoSaveOnChange", originalAuto); Set(manager, "validationSavePath", originalPath); }
            if (flow != null) Call(flow, "SetBusy", false);
            Time.timeScale = originalTimeScale;
        }

        IEnumerator WaitScene(string name)
        {
            float end = Time.realtimeSinceStartup + 30f;
            while ((SceneManager.GetActiveScene().name != name || (bool)Call(Find("SceneTransitionService"), "get_IsLoading")) && Time.realtimeSinceStartup < end) yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(name));
            yield return new WaitForSecondsRealtime(.4f);
            var actor = Find("SimpleTopDownPlayerController"); var rig = Find("KevinFirstPersonCameraRig");
            if (actor != null) Set(actor, "moveSpeed", 0f);
            if (rig != null) { Set(rig, "horizontalSensitivity", 0f); Set(rig, "verticalSensitivity", 0f); }
            Assert.That(Object.FindObjectsByType<AudioListener>().Count(item => item.isActiveAndEnabled), Is.EqualTo(1));
        }
        IEnumerator Door(string destination)
        {
            var door = All("SceneDoor").FirstOrDefault(value => value.gameObject.activeInHierarchy && (string)Get(value, "sceneName") == destination)
                ?? All("ReturnToStreetDoor").First(value => value.gameObject.activeInHierarchy && (string)Get(value, "sceneName") == destination);
            Call(door, "Interact", Actor); yield return WaitScene(destination);
        }
        IEnumerator Aim(Component target)
        {
            var actor = Actor; var character = actor.GetComponent<CharacterController>();
            bool enabled = character != null && character.enabled;
            if (enabled) character.enabled = false;
            Vector3 position = target.transform.position + target.transform.forward * 1.65f; position.y = .94f;
            // Approach the counter from the shop aisle and the seated customer from the open side.
            if (target.name == "ShopService" || target.name == "Owner_EquipmentShopOwner") position = new Vector3(0f, .94f, .1f);
            if (target.name == "PF_Cheolsu") position = new Vector3(1.3f, .94f, -2.1f);
            if (target.GetType().Name == "HomeEquipmentStation") position = ((Transform)Get(target, "playerPosition")).position;
            actor.transform.position = position;
            if (enabled) character.enabled = true;
            yield return null;
            // As on Day1 the chair back occludes Cheolsu's waist. Look at his
            // visible face from the aisle and still require the real sensor hit.
            Vector3 focus = target.name == "PF_Cheolsu"
                ? ((Transform)Get(target, "faceAnchor")).position
                : target.GetComponent<Collider>().bounds.center;
            Vector3 direction = focus - Camera.main.transform.position;
            float yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(direction.y, new Vector2(direction.x, direction.z).magnitude) * Mathf.Rad2Deg;
            Call(Find("KevinFirstPersonCameraRig"), "RestoreStageEntryView", yaw - actor.transform.eulerAngles.y, pitch);
            Physics.SyncTransforms(); yield return null; yield return null;
            Call(Find("InteractionSensor"), "FindCurrent");
            Assert.That(Call(Find("InteractionSensor"), "get_Current"), Is.EqualTo(target), "Actual sensor must discover " + target.name);
        }
        IEnumerator Talk(string id, int count, bool cancelFirst = false)
        {
            var npc = All("DayWorldNpc").Single(value => value.gameObject.activeInHierarchy && (string)Get(value, "npcId") == id);
            yield return Aim(npc);
            var runner = (Component)Get(npc, "runner");
            Call(npc, "Interact", Actor); yield return null;
            Assert.That(Call(runner, "get_IsRunning"), Is.EqualTo(true));
            Assert.That(((IList)Get(runner, "activeLines")).Count, Is.EqualTo(count));
            if (cancelFirst)
            {
                string before = Beat; Call(runner, "Cancel"); yield return new WaitForSecondsRealtime(.35f);
                Assert.That(Beat, Is.EqualTo(before)); Assert.That(Call(flow, "get_Busy"), Is.EqualTo(false));
                Assert.That(npc.gameObject.activeInHierarchy, Is.True);
                Call(npc, "Interact", Actor); yield return null;
            }
            int remaining = 40;
            while ((bool)Call(runner, "get_IsRunning") && remaining-- > 0) { Call(runner, "Advance"); yield return null; }
            Assert.That(remaining, Is.GreaterThan(0)); yield return new WaitForSecondsRealtime(.35f);
            Assert.That(((IList)Get(Progress, "completedDialogues")).Contains(Get(Progress, "day") + ":" + id), Is.True);
            Assert.That(npc.gameObject.activeInHierarchy, Is.False);
            Assert.That(Call(flow, "get_Busy"), Is.EqualTo(false));
        }
        void RoundTrip()
        {
            Call(manager, "Save"); string path = (string)Call(manager, "get_SavePath");
            Assert.That(path, Does.Contain("Logs")); Assert.That(File.Exists(path), Is.True);
            string before = JsonUtility.ToJson(Current); Call(manager, "LoadOrCreate");
            Assert.That(JsonUtility.ToJson(Current), Is.EqualTo(before));
        }

        [UnityTest]
        public IEnumerator NormalContinue_Day4ActualActors_SingleReceipt_MidiPracticeAndStage5Morning()
        {
            Assert.That(Get(Progress, "day"), Is.EqualTo(4)); Assert.That(Beat, Is.EqualTo("Wake"));
            Assert.That(Get(Progress, "pendingStageClear"), Is.EqualTo(3));
            Assert.That(Get(Current, "currentStageId"), Is.EqualTo("STAGE_04_MULLET"));
            Assert.That(Call(Current, "IsStageUnlocked", "STAGE_04_MULLET"), Is.EqualTo(true));
            Assert.That(((IList)Get(Current, "fishPlates")).Count, Is.Zero);
            Assert.That(((Button)Get(Find("DayWorldSceneDirector"), "continueButton")).interactable, Is.True);
            ((Button)Get(Find("DayWorldSceneDirector"), "continueButton")).onClick.Invoke(); yield return WaitScene("KevinHome");
            var screen = Find("DayWorldStageClearScreen");
            Assert.That(((Text)Get(screen, "title")).text, Is.EqualTo("3스테이지 클리어"));
            ((Button)Get(screen, "continueButton")).onClick.Invoke(); yield return WaitScene("KevinHome");
            Assert.That(Beat, Is.EqualTo("Work")); Assert.That(Rule("CanStart", Current, "STAGE_04_MULLET"), Is.EqualTo(false));
            yield return Door("Street");
            Assert.That(All("DayWorldNpc").Any(value => value.gameObject.activeInHierarchy && new[] { "seongho", "minjae" }.Contains((string)Get(value, "npcId"))), Is.False);
            yield return Door("FishShopDialogue");
            yield return Talk("seongho", 16, true); RoundTrip();
            var starter = Find("StageStarterInteractable"); Call(starter, "Interact", Actor); yield return WaitScene("Stage04_Mullet");
            Assert.That(Get(Progress, "checkpointScene"), Is.EqualTo("FishShopDialogue"));
            Assert.That(Find("DayWorldStageBridge"), Is.Null);
            var payload = Activator.CreateInstance(RuntimeReflection.RuntimeType("SashimiBoy.StageClearPayload"));
            Set(payload, "stageId", "STAGE_03_SOLE");
            var gameFlow = Find("GameFlowManager"); string before = JsonUtility.ToJson(Current);
            Call(gameFlow, "CompleteStage", payload); Assert.That(JsonUtility.ToJson(Current), Is.EqualTo(before));
            Set(payload, "stageId", "STAGE_04_MULLET"); Set(payload, "nextStageId", "STAGE_05_MACKEREL");
            Set(payload, "fishType", EnumValue("FishType", "Mullet")); Set(payload, "rewardPlates", 1);
            Call(gameFlow, "CompleteStage", payload);
            Assert.That(Beat, Is.EqualTo("AfterWorkConversation"));
            Assert.That(Call(Current, "GetPlates", EnumValue("FishType", "Mullet")), Is.EqualTo(1));
            Assert.That(Call(Current, "IsStageUnlocked", "STAGE_05_MACKEREL"), Is.EqualTo(true));
            string once = JsonUtility.ToJson(Current); Call(gameFlow, "CompleteStage", payload);
            Assert.That(JsonUtility.ToJson(Current), Is.EqualTo(once), "Repeated receipt cannot duplicate the plate.");
            Call(Find("Stage03GameController"), "ReturnToShop"); yield return WaitScene("FishShopDialogue");
            yield return Talk("minjae", 10); RoundTrip();
            Assert.That(Rule("CanVisitEquipmentShop", Current), Is.EqualTo(false));
            yield return Door("Street"); yield return Talk("misuk", 14); RoundTrip();
            yield return Door("EquipmentShop");
            var director = Find("DayWorldSceneDirector"); Call(director, "OpenShop"); yield return null;
            var shop = Find("EquipmentShopController"); Call(shop, "BuyRecommended");
            Assert.That(Beat, Is.EqualTo("Placement")); Assert.That(Call(Current, "GetPlates", EnumValue("FishType", "Mullet")), Is.Zero);
            once = JsonUtility.ToJson(Current); Call(shop, "BuyRecommended"); Assert.That(JsonUtility.ToJson(Current), Is.EqualTo(once));
            Call(director, "CloseShop"); yield return new WaitForSecondsRealtime(.35f);
            RoundTrip(); yield return Door("Street"); yield return Door("KevinHome");
            var station = All("HomeEquipmentStation").Single(value => Get(value, "equipmentId").ToString() == "MidiKeyboard");
            Assert.That(All("HomeEquipmentStation").Length, Is.EqualTo(4));
            Assert.That(((GameObject)Get(station, "equipmentVisual")).activeSelf, Is.False);
            yield return Aim(station); Call(station, "Interact", Actor); Assert.That(Beat, Is.EqualTo("Practice"));
            RoundTrip(); yield return new WaitForSecondsRealtime(.35f);
            Call(station, "Interact", Actor); yield return new WaitForSecondsRealtime(.5f);
            Assert.That(Call(station, "get_IsPracticing"), Is.EqualTo(true)); Call(station, "CancelPractice");
            Assert.That(Beat, Is.EqualTo("Practice")); Assert.That(((IList)Get(Progress, "practicedDays")).Contains(4), Is.False);
            yield return new WaitForSecondsRealtime(.35f);
            Call(station, "Interact", Actor); yield return new WaitForSecondsRealtime(4.8f);
            Assert.That(Beat, Is.EqualTo("Sleep")); Assert.That(Call(station, "get_IsPracticing"), Is.EqualTo(false));
            Assert.That(((GameObject)Get(station, "equipmentVisual")).activeSelf, Is.True);
            Assert.That(station.transform.Find("PluginWorkstation/MidiKeyboardController").GetComponentsInChildren<Renderer>().Length, Is.GreaterThan(0));
            RoundTrip(); Call(Find("DayWorldSceneDirector"), "UseBed", Actor); yield return new WaitForSecondsRealtime(1.5f);
            Assert.That(Beat, Is.EqualTo("Wake")); Assert.That(Get(Progress, "pendingStageClear"), Is.EqualTo(4));
            screen = Find("DayWorldStageClearScreen");
            Assert.That(((Button)Get(screen, "continueButton")).interactable, Is.True);
            Assert.That(((Button)Get(screen, "continueButton")).GetComponentInChildren<Text>().text, Is.EqualTo("이어서 하기"));
            RoundTrip(); ((Button)Get(screen, "saveAndExitButton")).onClick.Invoke(); yield return WaitScene("Bootstrap");
            Call(manager, "LoadOrCreate"); ((Button)Get(Find("DayWorldSceneDirector"), "continueButton")).onClick.Invoke(); yield return WaitScene("KevinHome");
            Assert.That(Beat, Is.EqualTo("Wake")); Assert.That(Get(Progress, "pendingStageClear"), Is.EqualTo(4));
            Assert.That(All("HomeEquipmentStation").Count(value => Get(value, "equipmentId").ToString() == "MidiKeyboard"), Is.EqualTo(1));
            Assert.That(Rule("CanStart", Current, "STAGE_05_MACKEREL"), Is.EqualTo(false));
            ((Button)Get(Find("DayWorldStageClearScreen"), "continueButton")).onClick.Invoke(); yield return WaitScene("KevinHome");
            Assert.That(Get(Progress, "day"), Is.EqualTo(5)); Assert.That(Beat, Is.EqualTo("Work"));
            Assert.That(Rule("RequiredNpc", Current), Is.EqualTo("jaehoon")); RoundTrip();
        }

        [UnityTest]
        public IEnumerator Day5_FormerDay4Save_ResumeAtShop_TwoActors_ExactlyOneExchange_ContinueToDay6()
        {
            // Start at the old serialized endpoint, without a pre-existing Mackerel unlock.
            const string stage = "STAGE_05_MACKEREL";
            var fish = EnumValue("FishType", "Mackerel");
            Set(Progress, "beat", EnumValue("DayWorldBeat", "Complete")); Set(Progress, "pendingStageClear", 4);
            Set(Progress, "nightsSlept", 4); Call(Current, "MarkStageCleared", "STAGE_04_MULLET");
            ((IList)Get(Current, "ownedEquipmentIds")).Add("MidiKeyboard");
            ((IList)Get(Progress, "placedEquipment")).Add("MidiKeyboard");
            ((IList)Get(Progress, "practicedDays")).Add(4);
            foreach (string npc in new[] { "seongho", "minjae", "misuk" })
                ((IList)Get(Progress, "completedDialogues")).Add("4:" + npc);
            Call(manager, "Save"); Call(manager, "LoadOrCreate"); Call(manager, "RaiseChanged");
            Assert.That(Get(Current, "currentStageId"), Is.EqualTo(stage));
            Assert.That(Call(Current, "IsStageUnlocked", stage), Is.EqualTo(true));
            Assert.That(Call(Current, "GetPlates", fish), Is.Zero);
            ((Button)Get(Find("DayWorldSceneDirector"), "continueButton")).onClick.Invoke(); yield return WaitScene("KevinHome");
            Assert.That(((Text)Get(Find("DayWorldStageClearScreen"), "title")).text, Is.EqualTo("4스테이지 클리어"));
            ((Button)Get(Find("DayWorldStageClearScreen"), "continueButton")).onClick.Invoke(); yield return WaitScene("KevinHome");
            Assert.That(((Text)Get(Find("DayWorldSceneDirector"), "dayText")).text, Is.EqualTo("다섯째 날"));
            Assert.That(Beat, Is.EqualTo("Work")); RoundTrip();
            yield return Door("Street");
            Assert.That(All("DayWorldNpc").Any(npc => npc.gameObject.activeInHierarchy), Is.False);
            yield return Door("FishShopDialogue");
            Assert.That(Rule("CanStart", Current, stage), Is.EqualTo(false));
            yield return Talk("jaehoon", 12, true); RoundTrip();
            Assert.That(Rule("CanStart", Current, stage), Is.EqualTo(true));
            Call(Find("StageStarterInteractable"), "Interact", Actor); yield return WaitScene("Stage05_Mackerel");
            Assert.That(Find("DayWorldStageBridge"), Is.Null);
            Assert.That(Get(Progress, "checkpointScene"), Is.EqualTo("FishShopDialogue"));
            Assert.That(Get(Progress, "checkpointSpawn"), Is.EqualTo("StageReturn"));
            Call(flow, "ReturnToTitle"); yield return WaitScene("Bootstrap"); Call(manager, "LoadOrCreate");
            Call(flow, "ContinueGame"); yield return WaitScene("FishShopDialogue");
            Assert.That(All("DayWorldNpc").Any(npc => npc.gameObject.activeInHierarchy), Is.False);
            Assert.That(Call(Current, "GetPlates", fish), Is.Zero);
            Call(Find("StageStarterInteractable"), "Interact", Actor); yield return WaitScene("Stage05_Mackerel");

            // Exercise the real scene/receipt gate with an inflated duplicate payload.
            var payload = Activator.CreateInstance(RuntimeReflection.RuntimeType("SashimiBoy.StageClearPayload"));
            Set(payload, "stageId", stage); Set(payload, "nextStageId", "STAGE_06_YELLOWTAIL");
            Set(payload, "fishType", fish); Set(payload, "rewardPlates", 2);
            var gameFlow = Find("GameFlowManager");
            Call(gameFlow, "CompleteStage", payload); Call(gameFlow, "CompleteStage", payload);
            Assert.That(Beat, Is.EqualTo("AfterWorkConversation")); Assert.That(Call(Current, "GetPlates", fish), Is.EqualTo(1));
            RoundTrip();
            Call(Find("Stage03GameController"), "ReturnToShop"); yield return WaitScene("FishShopDialogue");
            Assert.That(Rule("CanVisitEquipmentShop", Current), Is.EqualTo(false));
            yield return Talk("junseok", 9, true);
            Assert.That(Beat, Is.EqualTo("Purchase")); RoundTrip();
            yield return Door("Street");
            Assert.That(All("DayWorldNpc").Any(npc => npc.gameObject.activeInHierarchy), Is.False);
            yield return Door("EquipmentShop");
            var director = Find("DayWorldSceneDirector"); Call(director, "OpenShop"); yield return null;
            var shop = Find("EquipmentShopController"); Call(shop, "BuyRecommended");
            Assert.That(Beat, Is.EqualTo("Placement")); Assert.That(Call(Current, "GetPlates", fish), Is.Zero);
            string once = JsonUtility.ToJson(Current); Call(shop, "BuyRecommended");
            Assert.That(JsonUtility.ToJson(Current), Is.EqualTo(once));
            Call(director, "CloseShop"); yield return new WaitForSecondsRealtime(.35f);
            RoundTrip(); yield return Door("Street"); yield return Door("KevinHome");
            var stations = All("HomeEquipmentStation");
            Assert.That(stations.Length, Is.EqualTo(5));
            var midi = stations.Single(item => Get(item, "equipmentId").ToString() == "MidiKeyboard");
            Assert.That(((GameObject)Get(midi, "equipmentVisual")).activeInHierarchy, Is.True);
            var station = stations.Single(item => Get(item, "equipmentId").ToString() == "MonitoringHeadphones");
            Assert.That(((GameObject)Get(station, "equipmentVisual")).activeSelf, Is.False);
            yield return Aim(station); Call(station, "Interact", Actor);
            Assert.That(Beat, Is.EqualTo("Practice")); RoundTrip();
            Assert.That(((GameObject)Get(station, "equipmentVisual")).activeInHierarchy, Is.True);
            yield return new WaitForSecondsRealtime(.35f);
            Call(station, "Interact", Actor); yield return new WaitForSecondsRealtime(4.8f);
            Assert.That(Beat, Is.EqualTo("Sleep")); RoundTrip();
            Call(Find("DayWorldSceneDirector"), "UseBed", Actor); yield return new WaitForSecondsRealtime(1.5f);
            Assert.That(Beat, Is.EqualTo("Wake")); Assert.That(Get(Progress, "pendingStageClear"), Is.EqualTo(5));
            var screen = Find("DayWorldStageClearScreen"); var next = (Button)Get(screen, "continueButton");
            Assert.That(next.interactable, Is.True);
            Assert.That(next.GetComponentInChildren<Text>().text, Is.EqualTo("이어서 하기"));
            RoundTrip();
            ((Button)Get(screen, "saveAndExitButton")).onClick.Invoke(); yield return WaitScene("Bootstrap");
            Call(manager, "LoadOrCreate"); Call(flow, "ContinueGame"); yield return WaitScene("KevinHome");
            Assert.That(Beat, Is.EqualTo("Wake")); Assert.That(Get(Progress, "pendingStageClear"), Is.EqualTo(5));
            ((Button)Get(Find("DayWorldStageClearScreen"), "continueButton")).onClick.Invoke(); yield return WaitScene("KevinHome");
            Assert.That(Get(Progress, "day"), Is.EqualTo(6));
            Assert.That(Beat, Is.EqualTo("Work"));
            Assert.That(Rule("CanStart", Current, "STAGE_06_YELLOWTAIL"), Is.EqualTo(true));
            Assert.That(Rule("ContinueAfterStageClear", Current), Is.EqualTo(false));
            Assert.That(Call(Current, "GetPlates", fish), Is.Zero);
            Assert.That(((IList)Get(Current, "ownedEquipmentIds")).Cast<string>().Count(id => id == "MonitoringHeadphones"), Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator UnsupportedMidStage4Checkpoint_ResumesAtShopWithoutGrantingClear()
        {
            Set(Progress, "pendingStageClear", 0); Set(Progress, "beat", EnumValue("DayWorldBeat", "Work"));
            ((IList)Get(Progress, "completedDialogues")).Add("4:seongho");
            Set(Progress, "checkpointScene", "Stage04_Mullet"); Set(Progress, "checkpointSpawn", "StageReturn");
            Call(flow, "ContinueGame"); yield return WaitScene("FishShopDialogue");
            Assert.That(Beat, Is.EqualTo("Work")); Assert.That(Get(Progress, "checkpointScene"), Is.EqualTo("FishShopDialogue"));
            Assert.That(Call(Current, "IsStageCleared", "STAGE_04_MULLET"), Is.EqualTo(false));
            Assert.That(Call(Current, "GetPlates", EnumValue("FishType", "Mullet")), Is.Zero);
            Assert.That(All("DayWorldNpc").Any(value => value.gameObject.activeInHierarchy && (string)Get(value, "npcId") == "minjae"), Is.False);
        }
    }
}
