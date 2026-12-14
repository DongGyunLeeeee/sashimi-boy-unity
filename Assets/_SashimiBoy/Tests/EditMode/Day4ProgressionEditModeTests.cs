using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SashimiBoy.Tests
{
    public sealed class Day4ProgressionEditModeTests
    {
        static object Get(object value, string name) => RuntimeReflection.GetField(value, name);
        static void Set(object value, string name, object data) => RuntimeReflection.SetField(value, name, data);
        static object Rule(string name, params object[] args) => RuntimeReflection.InvokeStatic("SashimiBoy.DayWorldRules", name, args);
        static object Beat(string name) => Enum.Parse(RuntimeReflection.RuntimeType("SashimiBoy.DayWorldBeat"), name);
        static object Midi => Enum.Parse(RuntimeReflection.RuntimeType("SashimiBoy.EquipmentId"), "MidiKeyboard");
        static object Fresh()
        {
            var save = RuntimeReflection.InvokeStatic("SashimiBoy.SaveData", "CreateNew");
            var progress = Get(save, "dayWorld");
            Set(progress, "active", true); Set(progress, "day", 4); Set(progress, "nightsSlept", 3);
            ((IList)Get(save, "unlockedStageIds")).Add("STAGE_04_MULLET");
            return save;
        }

        [Test]
        public void Day4_RequiresSeonghoBeforeWork_MinjaeAfterClear_ThenMisukBeforeMidiAndSleep()
        {
            var save = Fresh(); var progress = Get(save, "dayWorld");
            Assert.That(Rule("StageId", save), Is.EqualTo("STAGE_04_MULLET"));
            Assert.That(Rule("StageScene", save), Is.EqualTo("Stage04_Mullet"));
            Assert.That(Rule("Equipment", save).ToString(), Is.EqualTo("MidiKeyboard"));
            Assert.That(Rule("Wake", save), Is.EqualTo(true));
            Assert.That(Get(progress, "beat").ToString(), Is.EqualTo("Work"));
            Assert.That(Rule("NpcAvailable", save, 2, "seongho"), Is.EqualTo(true));
            Assert.That(Rule("NpcSceneAvailable", save, "seongho", "Street"), Is.EqualTo(false));
            Assert.That(Rule("NpcSceneAvailable", save, "seongho", "FishShopDialogue"), Is.EqualTo(true));
            Assert.That(Rule("CanStart", save, "STAGE_04_MULLET"), Is.EqualTo(false));
            Assert.That(Rule("CanRecordClear", save, "STAGE_04_MULLET"), Is.EqualTo(false));
            Assert.That(Rule("FinishDialogue", save, "misuk"), Is.EqualTo(false));
            Assert.That(Rule("FinishDialogue", save, "seongho"), Is.EqualTo(true));
            Assert.That(Rule("FinishDialogue", save, "seongho"), Is.EqualTo(false));
            Assert.That(Rule("CanStart", save, "STAGE_04_MULLET"), Is.EqualTo(true));
            Assert.That(Rule("CanStart", save, "STAGE_03_SOLE"), Is.EqualTo(false));
            Rule("RecordClear", save, "STAGE_04_MULLET");
            Assert.That(Get(progress, "checkpointScene"), Is.EqualTo("FishShopDialogue"));
            Assert.That(Get(progress, "checkpointSpawn"), Is.EqualTo("StageReturn"));
            Assert.That(Rule("CanRecordClear", save, "STAGE_04_MULLET"), Is.EqualTo(false));
            Assert.That(Rule("RequiredNpc", save), Is.EqualTo("minjae"));
            Assert.That(Rule("CanVisitEquipmentShop", save), Is.EqualTo(false));
            Assert.That(Rule("FinishDialogue", save, "misuk"), Is.EqualTo(false));
            Assert.That(Rule("FinishDialogue", save, "minjae"), Is.EqualTo(true));
            Assert.That(Get(progress, "beat").ToString(), Is.EqualTo("EveningConversation"));
            Assert.That(Rule("NpcAvailable", save, 1, "misuk"), Is.EqualTo(true));
            Assert.That(Rule("CanPurchase", save, "STAGE_04_MULLET"), Is.EqualTo(false));
            Assert.That(Rule("FinishDialogue", save, "misuk"), Is.EqualTo(true));
            Assert.That(Rule("CanVisitEquipmentShop", save), Is.EqualTo(true));
            Assert.That(Rule("CanPurchase", save, "STAGE_04_MULLET"), Is.EqualTo(true));
            Assert.That(Rule("Place", save, Midi), Is.EqualTo(false));
            ((IList)Get(save, "ownedEquipmentIds")).Add("MidiKeyboard");
            Rule("RecordPurchase", save, "STAGE_04_MULLET");
            Assert.That(Rule("Place", save, Midi), Is.EqualTo(true));
            Assert.That(Rule("Sleep", save), Is.EqualTo(false));
            Assert.That(Rule("Practice", save, Midi), Is.EqualTo(true));
            Assert.That(Rule("Sleep", save), Is.EqualTo(true));
            Assert.That(Get(progress, "day"), Is.EqualTo(5));
            Assert.That(Get(progress, "beat").ToString(), Is.EqualTo("Wake"));
            Assert.That(Get(progress, "pendingStageClear"), Is.EqualTo(4));
            Assert.That(Rule("ContinueAfterStageClear", save), Is.EqualTo(true));
            Assert.That(Rule("RequiredNpc", save), Is.EqualTo("jaehoon"));
            string once = JsonUtility.ToJson(save);
            Assert.That(Rule("ContinueAfterStageClear", save), Is.EqualTo(false));
            Assert.That(Rule("Sleep", save), Is.EqualTo(false));
            Assert.That(Rule("CanStart", save, "STAGE_05_MACKEREL"), Is.EqualTo(false));
            Assert.That(JsonUtility.ToJson(save), Is.EqualTo(once));
        }

        [TestCase(0)] [TestCase(3)]
        public void FormerDay3Endpoint_NormalizesToPendingDay4Morning_WithoutNewRewards(int pending)
        {
            var save = Fresh(); var progress = Get(save, "dayWorld");
            Set(progress, "day", 3); Set(progress, "beat", Beat("Complete")); Set(progress, "pendingStageClear", pending);
            Set(progress, "checkpointScene", "Street");
            ((IList)Get(save, "ownedEquipmentIds")).Add("Plugin");
            RuntimeReflection.Invoke(progress, "Normalize");
            Assert.That(Get(progress, "day"), Is.EqualTo(4));
            Assert.That(Get(progress, "beat").ToString(), Is.EqualTo("Wake"));
            Assert.That(Get(progress, "pendingStageClear"), Is.EqualTo(3));
            Assert.That(Get(progress, "checkpointScene"), Is.EqualTo("KevinHome"));
            Assert.That(((IList)Get(save, "fishPlates")).Count, Is.Zero);
            Assert.That(((IList)Get(save, "clearedStageIds")).Count, Is.Zero);
            CollectionAssert.AreEqual(new[] { "Plugin" }, (IList)Get(save, "ownedEquipmentIds"));
            string once = JsonUtility.ToJson(save);
            RuntimeReflection.Invoke(progress, "Normalize");
            Assert.That(JsonUtility.ToJson(save), Is.EqualTo(once));
            Assert.That(Rule("ContinueAfterStageClear", save), Is.EqualTo(true));
            Assert.That(Rule("RequiredNpc", save), Is.EqualTo("seongho"));
            Assert.That(Rule("CanStart", save, "STAGE_04_MULLET"), Is.EqualTo(false));
        }

        [TestCase("Work")] [TestCase("AfterWorkConversation")] [TestCase("EveningConversation")]
        [TestCase("Purchase")] [TestCase("Placement")] [TestCase("Practice")] [TestCase("Sleep")] [TestCase("Complete")]
        public void SupportedDay4Checkpoints_RoundTripWithoutReplayingRewardsOrDialogue(string beat)
        {
            var save = Fresh(); var progress = Get(save, "dayWorld");
            Set(progress, "beat", Beat(beat));
            if (beat != "Work") ((IList)Get(progress, "completedDialogues")).Add("4:seongho");
            if (beat != "Work" && beat != "AfterWorkConversation") ((IList)Get(progress, "completedDialogues")).Add("4:minjae");
            if (new[] { "Purchase", "Placement", "Practice", "Sleep", "Complete" }.Contains(beat)) ((IList)Get(progress, "completedDialogues")).Add("4:misuk");
            if (new[] { "Placement", "Practice", "Sleep", "Complete" }.Contains(beat)) ((IList)Get(save, "ownedEquipmentIds")).Add("MidiKeyboard");
            if (new[] { "Practice", "Sleep", "Complete" }.Contains(beat)) ((IList)Get(progress, "placedEquipment")).Add("MidiKeyboard");
            if (beat == "Sleep" || beat == "Complete") ((IList)Get(progress, "practicedDays")).Add(4);
            if (beat == "Complete") { Set(progress, "nightsSlept", 4); Set(progress, "pendingStageClear", 4); }
            string json = JsonUtility.ToJson(save);
            var restored = JsonUtility.FromJson(json, save.GetType());
            RuntimeReflection.Invoke(Get(restored, "dayWorld"), "Normalize");
            if (beat == "Complete")
            {
                Set(progress, "day", 5);
                Set(progress, "beat", Beat("Wake"));
                json = JsonUtility.ToJson(save);
            }
            Assert.That(JsonUtility.ToJson(restored), Is.EqualTo(json));
        }

        [Test]
        public void RuntimeReferences_UseExistingPrefabs_AndDoNotInstantiateBeforeDay4()
        {
            var data = Resources.Load("Stage04WorldAssets", RuntimeReflection.RuntimeType("SashimiBoy.Stage04WorldAssets"));
            Assert.That(data, Is.Not.Null);
            foreach (var pair in new[] { new[] { "midiKeyboardPrefab", "Venues/PF_MidiKeyboardController.prefab" }, new[] { "seonghoPrefab", "PF_Seongho.prefab" }, new[] { "minjaePrefab", "PF_Minjae.prefab" } })
                Assert.That(AssetDatabase.GetAssetPath((UnityEngine.Object)Get(data, pair[0])), Is.EqualTo("Assets/_SashimiBoy/Art/Generated/DayWorld/" + pair[1]));
            foreach (string name in new[] { "KevinHome", "FishShopDialogue" })
            {
                var scene = EditorSceneManager.OpenScene("Assets/_SashimiBoy/Scenes/" + name + ".unity", OpenSceneMode.Single);
                var director = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren(RuntimeReflection.RuntimeType("SashimiBoy.DayWorldSceneDirector"), true)).Single();
                var save = Fresh(); Set(Get(save, "dayWorld"), "day", 3);
                RuntimeReflection.InvokeStatic("SashimiBoy.Stage04HomeEquipment", "Bind", director, save);
                RuntimeReflection.InvokeStatic("SashimiBoy.Stage04WorldEncounters", "Bind", director, save);
                Assert.That(((Component)director).transform.Find("HomeStation_MidiKeyboard"), Is.Null);
                Assert.That(((Component)director).transform.Find("Day4_seongho"), Is.Null);
                Assert.That(((Component)director).transform.Find("Day4_minjae"), Is.Null);
            }
        }
    }
}
