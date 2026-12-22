using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SashimiBoy.Tests
{
    public sealed class Day8ProgressionEditModeTests
    {
        static object Get(object target, string name) => RuntimeReflection.GetField(target, name);
        static void Set(object target, string name, object value) => RuntimeReflection.SetField(target, name, value);
        static object Beat(string name) => Enum.Parse(RuntimeReflection.RuntimeType("SashimiBoy.DayWorldBeat"), name);
        static object Rule(string name, params object[] args) => RuntimeReflection.InvokeStatic("SashimiBoy.DayWorldRules", name, args);
        static object[] Lines(int day, string beat, string npc) => ((IEnumerable)RuntimeReflection.InvokeStatic(
            "SashimiBoy.DayWorldScenario", "LinesForNpc", day, Beat(beat), npc)).Cast<object>().ToArray();

        [Test]
        public void Day8_OnlyTheThreeScheduledEncountersMatchTheCharacterPdfs()
        {
            var expected = new[]
            {
                // 준석 #3, pp. 2–3.
                "2|Speech|준석|솔직히 네가 좀 부럽다.",
                "2|Speech|케빈|뭐가.",
                "2|Speech|준석|아직 한다는 게.",
                "3|Speech|케빈|너는 돈 벌잖아.",
                "3|Speech|준석|너도 돈 벌잖아.",
                "3|Speech|케빈|생선 썰어서.",
                "3|Speech|준석|나는 엑셀 썰어.",
                "3|Thought|케빈 · 속마음|(직장인의 사시미는 Ctrl, Alt… 뭐 그런 것들이었다.)",
                // 장철수 아저씨 #4, pp. 4–5.
                "4|Speech|철수|공연 한다며.",
                "4|Speech|케빈|그걸 또 사장님이….",
                "4|Speech|철수|몇 시야.",
                "4|Speech|케빈|일곱 시요.",
                "4|Speech|철수|술 팔아?",
                "4|Speech|케빈|아마요.",
                "4|Speech|철수|그럼 간다.",
                "5|Thought|케빈 · 속마음|(나를 보러 오는 게 아니다.)",
                // 서진 #3, pp. 3–4. The flyer changes hands in two distinct actions.
                "3|Speech|서진|오늘은 뭐 사세요?",
                "3|Speech|케빈|오늘은 안 사요.",
                "3|Speech|서진|…….",
                "3|Speech|케빈|(사실 샀지롱)",
                "3|Speech|서진|나가주세요.",
                "3|Speech|케빈|너무하네.",
                "3|Action||케빈이 공연 전단지를 내민다.",
                "4|Speech|케빈|이거 드릴 겸 왔어요.",
                "4|Action||서진이 받는다.",
                "4|Speech|서진|공연?",
                "4|Speech|케빈|네.",
                "4|Speech|서진|드디어 하시네요."
            };
            var route = new (string beat, string npc, int count)[]
            {
                ("MorningConversation", "junseok", 8),
                ("AfterWorkConversation", "cheolsu", 8),
                ("ShopConversation", "seojin", 12)
            };
            foreach (string beat in Enum.GetNames(RuntimeReflection.RuntimeType("SashimiBoy.DayWorldBeat")))
                foreach (string npc in new[] { "junseok", "seojin", "cheolsu", "misuk", "minjae", "seongho", "jaehoon", "unknown" })
                {
                    int count = route.SingleOrDefault(r => r.beat == beat && r.npc == npc).count;
                    Assert.That(Lines(8, beat, npc).Length, Is.EqualTo(count), beat + "/" + npc);
                }
            var lines = route.SelectMany(r => Lines(8, r.beat, r.npc)).ToArray();
            CollectionAssert.AreEqual(expected, lines.Select(line => string.Join("|", Get(line, "sourcePage"),
                Get(line, "kind"), Get(line, "speaker"), Get(line, "text"))).ToArray());
            var actions = lines.Where(line => Get(line, "kind").ToString() == "Action").ToArray();
            CollectionAssert.AreEqual(new[] { "kevin_offers_flyer", "seojin_takes_flyer" },
                actions.Select(line => (string)Get(line, "actionId")).ToArray());
            Assert.That(actions.All(line => (float)Get(line, "autoAdvanceDelay") > 0f), Is.True);
            var dayThree = Lines(3, "MorningConversation", "junseok");
            Assert.That(dayThree.Length, Is.EqualTo(18));
            CollectionAssert.AreEqual(dayThree.Skip(10).Select(l => Get(l, "text")).ToArray(),
                lines.Take(8).Select(l => Get(l, "text")).ToArray());
        }

        [TestCase(0)]
        [TestCase(7)]
        public void Day8_FormerEndpointRestoresOneClearAndRequiresTheNewCommute(int pending)
        {
            var save = RuntimeReflection.InvokeStatic("SashimiBoy.SaveData", "CreateNew");
            var progress = Get(save, "dayWorld");
            Set(progress, "active", true); Set(progress, "day", 7); Set(progress, "nightsSlept", 7);
            Set(progress, "beat", Beat("Complete")); Set(progress, "pendingStageClear", pending);
            Set(progress, "checkpointScene", "Street");
            var done = (IList)Get(progress, "completedDialogues");
            foreach (var id in new[] { "3:junseok", "5:junseok", "6:cheolsu", "6:seojin", "7:seojin" }) done.Add(id);
            RuntimeReflection.Invoke(progress, "Normalize");
            Assert.That(Get(progress, "day"), Is.EqualTo(8));
            Assert.That(Get(progress, "pendingStageClear"), Is.EqualTo(7));
            Assert.That(Get(progress, "beat").ToString(), Is.EqualTo("Wake"));
            Assert.That(Get(progress, "checkpointScene"), Is.EqualTo("KevinHome"));
            Assert.That(Get(progress, "checkpointSpawn"), Is.EqualTo("Wake"));
            string once = JsonUtility.ToJson(save);
            RuntimeReflection.Invoke(progress, "Normalize");
            Assert.That(JsonUtility.ToJson(save), Is.EqualTo(once));
            Assert.That(Rule("ContinueAfterStageClear", save), Is.EqualTo(true));
            Assert.That(Rule("ContinueAfterStageClear", save), Is.EqualTo(false));
            Assert.That(Get(progress, "beat").ToString(), Is.EqualTo("MorningConversation"));
            Assert.That(Rule("StageScene", save), Is.EqualTo("Stage08_ConvictGrouper"));
            Assert.That(Rule("Equipment", save).ToString(), Is.EqualTo("MicStand"));
            Assert.That(Rule("RequiredNpc", save), Is.EqualTo("junseok"));
            Assert.That(Rule("NpcAvailable", save, 3, "junseok"), Is.EqualTo(true));
            Assert.That(Rule("CanVisitEquipmentShop", save), Is.EqualTo(false));
            var stage = Rule("StageId", save);
            RuntimeReflection.Invoke(save, "UnlockStage", stage);
            Assert.That(Rule("CanStart", save, stage), Is.EqualTo(false));
            Assert.That(Rule("FinishDialogue", save, "cheolsu"), Is.EqualTo(false));
            Assert.That(Rule("FinishDialogue", save, "junseok"), Is.EqualTo(true));
            Assert.That(Rule("FinishDialogue", save, "junseok"), Is.EqualTo(false));
            Assert.That(Rule("CanStart", save, stage), Is.EqualTo(true));
            Assert.That(Rule("CanStart", save, "STAGE_09_TUNA"), Is.EqualTo(false));
            Assert.That(Rule("CanVisitEquipmentShop", save), Is.EqualTo(false));
            Assert.That((IList)Get(save, "fishPlates"), Is.Empty);
        }
    }
}
