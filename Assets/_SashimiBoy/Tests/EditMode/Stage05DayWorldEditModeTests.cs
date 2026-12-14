using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SashimiBoy.Tests
{
    public sealed class Stage05DayWorldEditModeTests
    {
        const string Mackerel = "STAGE_05_MACKEREL";
        static object Get(object target, string name) => RuntimeReflection.GetField(target, name);
        static void Set(object target, string name, object value) => RuntimeReflection.SetField(target, name, value);
        static object Rule(string name, params object[] args) => RuntimeReflection.InvokeStatic("SashimiBoy.DayWorldRules", name, args);
        static object Beat(string name) => Enum.Parse(RuntimeReflection.RuntimeType("SashimiBoy.DayWorldBeat"), name);
        static object[] Lines(string beat, string npc) => ((IEnumerable)RuntimeReflection.InvokeStatic(
            "SashimiBoy.DayWorldScenario", "LinesForNpc", 5, Beat(beat), npc)).Cast<object>().ToArray();

        [Test]
        public void Day5_CharacterPdfs_PreservePagesSpeakersThoughtAndStageDirections()
        {
            var expected = new[]
            {
                "2|Action||재훈이 회사 사람들과 횟집에 들어온다.",
                "2|Action||정장을 입고 있다.",
                "2|Action||케빈과 눈이 마주친다.",
                "2|Speech|재훈|어?",
                "3|Speech|케빈|……어서 오세요.",
                "3|Speech|재훈|여기서 일하는구나.",
                "3|Thought|케빈 · 속마음|(그래. 직접 확인하니 만족스럽냐.)",
                "3|Speech|재훈 동료|아는 분이에요?",
                "3|Speech|재훈|예전에 같이 일했어요.",
                "3|Speech|재훈 동료|아~",
                "3|Action||재훈이 메뉴판을 본다.",
                "3|Speech|재훈|여기 제일 비싼 게 뭐야?",
                "2|Speech|준석|야. 보낸 거 들어봤다.",
                "2|Speech|케빈|그 말 하러 여기까지 왔냐.",
                "2|Speech|준석|도입부가 좀 구린데.",
                "2|Speech|준석|옛날 너 같다.",
                "2|Speech|케빈|그게 뭔데.",
                "2|Speech|준석|멋있어 보이려고 하는 거.",
                "2|Action||케빈이 말이 없어진다.",
                "2|Speech|준석|너 원래 웃긴 놈이잖아.",
                "2|Speech|준석|그냥 너처럼 해."
            };
            var before = Lines("Work", "jaehoon"); var after = Lines("AfterWorkConversation", "junseok");
            Assert.That(before.Length, Is.EqualTo(12)); Assert.That(after.Length, Is.EqualTo(9));
            var sequence = before.Concat(after).ToArray();
            CollectionAssert.AreEqual(expected, sequence.Select(line => string.Join("|", Get(line, "sourcePage"),
                Get(line, "kind"), Get(line, "speaker"), Get(line, "text"))).ToArray());
            foreach (var line in sequence.Where(line => Get(line, "kind").ToString() == "Action"))
            {
                Assert.That(Get(line, "actionId"), Is.Not.Null.And.Not.Empty);
                Assert.That((float)Get(line, "autoAdvanceDelay"), Is.GreaterThan(0f));
            }
            foreach (string beat in Enum.GetNames(RuntimeReflection.RuntimeType("SashimiBoy.DayWorldBeat")))
                foreach (string id in new[] { "seongho", "minjae", "misuk", "cheolsu", "jaehoon", "junseok", "unknown" })
                    if (!(beat == "Work" && id == "jaehoon") && !(beat == "AfterWorkConversation" && id == "junseok"))
                        Assert.That(Lines(beat, id), Is.Empty, beat + "/" + id);
        }

        [TestCase(0)] [TestCase(4)]
        public void Day5_PendingDay4Carryover_RequiresBothShopEncountersBeforePurchase(int pending)
        {
            var save = RuntimeReflection.InvokeStatic("SashimiBoy.SaveData", "CreateNew");
            var progress = Get(save, "dayWorld");
            Set(progress, "active", true); Set(progress, "day", 4); Set(progress, "nightsSlept", 4);
            Set(progress, "pendingStageClear", pending); Set(progress, "beat", Beat("Complete"));
            Set(progress, "checkpointScene", "Street");
            ((IList)Get(save, "unlockedStageIds")).Add(Mackerel);
            var done = (IList)Get(progress, "completedDialogues");
            done.Add("3:jaehoon"); done.Add("3:junseok");
            RuntimeReflection.Invoke(progress, "Normalize");
            Assert.That(Get(progress, "day"), Is.EqualTo(5));
            Assert.That(Get(progress, "pendingStageClear"), Is.EqualTo(4));
            Assert.That(Get(progress, "checkpointScene"), Is.EqualTo("KevinHome"));
            Assert.That(Get(progress, "checkpointSpawn"), Is.EqualTo("Wake"));
            Assert.That(Get(progress, "beat").ToString(), Is.EqualTo("Wake"));
            string normalized = JsonUtility.ToJson(save);
            RuntimeReflection.Invoke(progress, "Normalize");
            Assert.That(JsonUtility.ToJson(save), Is.EqualTo(normalized));
            Assert.That(Rule("ContinueAfterStageClear", save), Is.EqualTo(true));
            Assert.That(Rule("ContinueAfterStageClear", save), Is.EqualTo(false));
            Assert.That(Rule("StageScene", save), Is.EqualTo("Stage05_Mackerel"));
            Assert.That(Rule("StageId", save), Is.EqualTo(Mackerel));
            Assert.That(Rule("Equipment", save).ToString(), Is.EqualTo("MonitoringHeadphones"));
            Assert.That(Rule("NpcAvailable", save, 3, "jaehoon"), Is.EqualTo(false));
            Assert.That(Rule("NpcAvailable", save, 5, "jaehoon"), Is.EqualTo(true));
            Assert.That(Rule("CanStart", save, Mackerel), Is.EqualTo(false));
            Assert.That(Rule("CanRecordClear", save, Mackerel), Is.EqualTo(false));
            Assert.That(Rule("FinishDialogue", save, "junseok"), Is.EqualTo(false));
            Assert.That(Rule("FinishDialogue", save, "jaehoon"), Is.EqualTo(true));
            Assert.That(Rule("FinishDialogue", save, "jaehoon"), Is.EqualTo(false));
            Assert.That(Rule("CanStart", save, Mackerel), Is.EqualTo(true));
            Assert.That(Rule("CanStart", save, "STAGE_04_MULLET"), Is.EqualTo(false));
            Rule("RecordClear", save, Mackerel);
            Assert.That(Rule("CanRecordClear", save, Mackerel), Is.EqualTo(false));
            Assert.That(Rule("RequiredNpc", save), Is.EqualTo("junseok"));
            Assert.That(Rule("CanVisitEquipmentShop", save), Is.EqualTo(false));
            Assert.That(Rule("CanPurchase", save, Mackerel), Is.EqualTo(false));
            Assert.That(Rule("FinishDialogue", save, "junseok"), Is.EqualTo(true));
            Assert.That(Rule("FinishDialogue", save, "junseok"), Is.EqualTo(false));
            Assert.That(Get(progress, "beat").ToString(), Is.EqualTo("Purchase"));
            Assert.That(Rule("CanVisitEquipmentShop", save), Is.EqualTo(true));
            Assert.That(Rule("CanPurchase", save, Mackerel), Is.EqualTo(true));
            Assert.That(Rule("RequiredNpc", save), Is.EqualTo(""));
            CollectionAssert.AreEqual(new[] { "3:jaehoon", "3:junseok", "5:jaehoon", "5:junseok" }, done);
        }
    }
}
