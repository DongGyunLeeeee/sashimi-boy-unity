using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SashimiBoy.Tests
{
    public sealed class Day6And7ProgressionEditModeTests
    {
        static object Get(object target, string name) => RuntimeReflection.GetField(target, name);
        static void Set(object target, string name, object value) => RuntimeReflection.SetField(target, name, value);
        static object Beat(string name) => Enum.Parse(RuntimeReflection.RuntimeType("SashimiBoy.DayWorldBeat"), name);
        static object Rule(string name, params object[] args) => RuntimeReflection.InvokeStatic("SashimiBoy.DayWorldRules", name, args);
        static object[] Lines(int day, string beat, string npc) => ((IEnumerable)RuntimeReflection.InvokeStatic(
            "SashimiBoy.DayWorldScenario", "LinesForNpc", day, Beat(beat), npc)).Cast<object>().ToArray();

        [Test]
        public void CharacterPdfs_PreserveEveryTurnActionAndThought()
        {
            var expected = new[]
            {
                // 장철수_아저씨.pdf #3
                "3|Speech|철수|총각.",
                "3|Speech|케빈|네.",
                "3|Speech|철수|요즘 회가 좀 달라졌다.",
                "3|Speech|케빈|어떻게요?",
                "3|Speech|철수|덜 급해.",
                "3|Speech|케빈|진짜요?",
                "3|Speech|철수|음악 잘 돼?",
                "3|Speech|케빈|조금씩요.",
                "4|Action||철수가 소주잔을 든다.",
                "4|Speech|철수|그럼 됐네.",
                "4|Speech|케빈|뭐가요?",
                "4|Speech|철수|사람이 좋아하는 게 하나 있으면\n나머지가 좀 견딜 만해져.",
                "4|Action||케빈이 잠깐 철수를 본다.",
                "4|Speech|철수|근데 오늘 회는 얇아.",
                "4|Speech|케빈|…",
                // 서진.pdf #1
                "1|Speech|서진|또 오셨네요.",
                "1|Speech|케빈|저 기억하세요?",
                "1|Speech|서진|지난번에 헤드폰 앞에서 100분 계셨잖아요.",
                "1|Thought|케빈 · 속마음|(관찰당하고 있었다.)",
                "1|Speech|서진|오늘은 뭐 찾으세요?",
                "1|Speech|케빈|오디오 인터페이스요.",
                "1|Speech|서진|예산은요?",
                "1|Speech|케빈|최대한 싸면서….",
                "2|Speech|서진|좋고.",
                "2|Speech|케빈|네.",
                "2|Speech|서진|오래 쓰고.",
                "2|Speech|케빈|네.",
                "2|Speech|서진|프로도 쓰는 거.",
                "2|Speech|케빈|네.",
                "2|Speech|서진|없습니다.",
                "2|Speech|케빈|…사장님?",
                // 박미숙.pdf #3
                "3|Speech|미숙|그건 또 뭐야?",
                "3|Speech|케빈|오디오 인터페이스요.",
                "3|Speech|미숙|얼마야?",
                "3|Speech|케빈|…….",
                "4|Speech|미숙|얼마냐고.",
                "4|Speech|케빈|삼십….",
                "4|Speech|미숙|삼십?",
                "4|Speech|케빈|네.",
                "4|Speech|미숙|만원?",
                "4|Speech|케빈|네.",
                "4|Speech|미숙|그걸 사려고 회를 그렇게 썬 거야?",
                "4|Speech|케빈|……네.",
                "4|Speech|미숙|미친놈이네.",
                "4|Speech|미숙|그래도 샀으면 해야지.",
                "4|Speech|케빈|뭘요?",
                "4|Speech|미숙|그 욕하는 거.",
                // 성호.pdf #3
                "3|Speech|성호|케빈 나다. 곡 냈냐?",
                "3|Speech|케빈|어 형. 냈죠.",
                "3|Speech|성호|잘했다.",
                "3|Speech|케빈|뭐가요?",
                "3|Speech|성호|했잖아.",
                "3|Speech|성호|뭐든 한 놈이 안 한 놈보다 위야.",
                // 윤재훈.pdf #3
                "3|Speech|재훈|어 케빈 퇴근하냐.",
                "3|Speech|케빈|어 재훈아. 퇴근한다.",
                "3|Action||(잠깐 정적)",
                "3|Speech|재훈|근데 너 진짜 음악 계속 할 거야?",
                "3|Speech|케빈|어.",
                "3|Speech|재훈|너도 독하다.",
                "3|Speech|케빈|왜.",
                "4|Speech|재훈|나는 솔직히 예전에 같이 알바할 때\n그냥 빨리 거기서 벗어나고 싶었거든.",
                "4|Speech|재훈|그래서 취업한 거고.",
                "4|Speech|재훈|넌 아직도 뭔가 다른 데를 보고 있는 것 같아서.",
                "4|Thought|케빈 · 속마음|(칭찬인가?)",
                "4|Speech|재훈|물론 현실적으로는 내가 훨씬 잘 살지만.",
                "4|Thought|케빈 · 속마음|(죽이고 싶다.)",
                // 서진.pdf #2
                "2|Speech|서진|이번에는 케이블이네요.",
                "2|Speech|케빈|네.",
                "2|Speech|서진|녹음하시려나 봐요.",
                "2|Speech|케빈|네.",
                "2|Speech|서진|처음 왔을 땐 헤드폰 하나 사는데도 죽을 것 같아 하셨는데.",
                "2|Speech|케빈|지금도 죽을 것 같아요.",
                "3|Speech|서진|표정이 좀 다릅니다.",
                "3|Speech|케빈|어떻게요?",
                "3|Speech|서진|예전에는\n“이거 사도 되나”였고.",
                "3|Speech|서진|지금은\n“이걸로 뭘 하지” 같은 얼굴이에요.",
                "3|Speech|케빈|그런가요.",
                "3|Speech|서진|그래도 할부는 하시지.",
                "3|Speech|케빈|…",
            };
            var route = new (int day, string beat, string id, int count)[]
            {
                (day: 6, beat: "AfterWorkConversation", id: "cheolsu", count: 15),
                (6, "ShopConversation", "seojin", 16), (6, "EveningConversation", "misuk", 16),
                (7, "Work", "seongho", 6), (7, "EveningConversation", "jaehoon", 13), (7, "ShopConversation", "seojin", 13)
            };
            foreach (int day in new[] { 6, 7 })
                foreach (var beat in Enum.GetNames(RuntimeReflection.RuntimeType("SashimiBoy.DayWorldBeat")))
                    foreach (var id in new[] { "cheolsu", "seojin", "misuk", "seongho", "jaehoon", "junseok", "minjae", "unknown" })
                    {
                        int count = route.SingleOrDefault(turn => turn.day == day && turn.beat == beat && turn.id == id).count;
                        Assert.That(Lines(day, beat, id).Length, Is.EqualTo(count), $"{day}/{beat}/{id}");
                    }
            var lines = route.SelectMany(turn => Lines(turn.day, turn.beat, turn.id)).ToArray();
            Assert.That(lines.Length, Is.EqualTo(79));
            CollectionAssert.AreEqual(expected, lines.Select(line => string.Join("|", Get(line, "sourcePage"),
                Get(line, "kind"), Get(line, "speaker"), Get(line, "text"))).ToArray());
            foreach (var action in lines.Where(line => Get(line, "kind").ToString() == "Action"))
            {
                Assert.That(Get(action, "actionId"), Is.Not.Null.And.Not.Empty);
                Assert.That((float)Get(action, "autoAdvanceDelay"), Is.GreaterThan(0f));
            }
        }

        [TestCase(0)]
        [TestCase(5)]
        public void FormerEndpoint_RestoresExactlyOnePendingClear(int pending)
        {
            var save = RuntimeReflection.InvokeStatic("SashimiBoy.SaveData", "CreateNew");
            var progress = Get(save, "dayWorld");
            Set(progress, "active", true); Set(progress, "day", 5); Set(progress, "nightsSlept", 5);
            Set(progress, "beat", Beat("Complete")); Set(progress, "pendingStageClear", pending);
            Set(progress, "checkpointScene", "Street");
            RuntimeReflection.Invoke(progress, "Normalize");
            Assert.That(Get(progress, "day"), Is.EqualTo(6));
            Assert.That(Get(progress, "pendingStageClear"), Is.EqualTo(5));
            Assert.That(Get(progress, "checkpointScene"), Is.EqualTo("KevinHome"));
            Assert.That(Get(progress, "checkpointSpawn"), Is.EqualTo("Wake"));
            Assert.That(Get(progress, "beat").ToString(), Is.EqualTo("Wake"));
            string once = JsonUtility.ToJson(save);
            RuntimeReflection.Invoke(progress, "Normalize");
            Assert.That(JsonUtility.ToJson(save), Is.EqualTo(once));
            Assert.That(Rule("ContinueAfterStageClear", save), Is.EqualTo(true));
            Assert.That(Rule("ContinueAfterStageClear", save), Is.EqualTo(false));
            Assert.That(Rule("StageScene", save), Is.EqualTo("Stage06_Yellowtail"));
            Assert.That(Rule("Equipment", save).ToString(), Is.EqualTo("AudioInterface"));
            Assert.That(Rule("RequiredNpc", save), Is.EqualTo(""));
            Assert.That((IList)Get(save, "fishPlates"), Is.Empty);
        }

        [TestCase(6, "cheolsu", "FishShopDialogue")]
        [TestCase(6, "misuk", "Street")]
        [TestCase(6, "seojin", "EquipmentShop")]
        [TestCase(7, "seongho", "FishShopDialogue")]
        [TestCase(7, "jaehoon", "Street")]
        [TestCase(7, "seojin", "EquipmentShop")]
        [TestCase(8, "junseok", "Street")]
        [TestCase(8, "cheolsu", "FishShopDialogue")]
        [TestCase(8, "seojin", "EquipmentShop")]
        public void EachScheduledNpc_HasOnlyOneVenue(int day, string npc, string scene)
        {
            var save = RuntimeReflection.InvokeStatic("SashimiBoy.SaveData", "CreateNew");
            var progress = Get(save, "dayWorld");
            Set(progress, "active", true); Set(progress, "day", day);
            foreach (string place in new[] { "FishShopDialogue", "EquipmentShop", "Street", "KevinHome", "Club" })
                Assert.That(Rule("NpcSceneAvailable", save, npc, place), Is.EqualTo(place == scene));
        }

        [TestCase(6, "cheolsu", "seojin", "misuk")]
        [TestCase(7, "seongho", "jaehoon", "seojin")]
        [TestCase(8, "junseok", "cheolsu", "seojin")]
        public void MissingConversation_BlocksEarlyPurchaseOrSkippingPractice(int day, string first, string second, string third)
        {
            var save = RuntimeReflection.InvokeStatic("SashimiBoy.SaveData", "CreateNew");
            var progress = Get(save, "dayWorld");
            Set(progress, "active", true); Set(progress, "day", day); Set(progress, "nightsSlept", day - 1);
            var stageId = Rule("StageId", save);
            var equipment = Rule("Equipment", save);
            var done = (IList)Get(progress, "completedDialogues");
            foreach (string missing in new[] { first, second, third })
            {
                done.Clear();
                foreach (string npc in new[] { first, second, third })
                    if (npc != missing) done.Add(day + ":" + npc);
                Set(progress, "beat", Beat("Purchase"));
                Assert.That(Rule("CanPurchase", save, stageId), Is.EqualTo(day == 6 && missing == "misuk"));
                RuntimeReflection.Invoke(save, "AddEquipment", equipment);
                Set(progress, "beat", Beat("Placement"));
                Assert.That(Rule("Place", save, equipment), Is.EqualTo(false));
                ((IList)Get(progress, "placedEquipment")).Add(equipment.ToString());
                Set(progress, "beat", Beat("Practice"));
                Assert.That(Rule("Practice", save, equipment), Is.EqualTo(false));
                ((IList)Get(progress, "practicedDays")).Add(day);
                Set(progress, "beat", Beat("Sleep"));
                Assert.That(Rule("Sleep", save), Is.EqualTo(false));
                ((IList)Get(progress, "placedEquipment")).Clear();
                ((IList)Get(progress, "practicedDays")).Clear();
                ((IList)Get(save, "ownedEquipmentIds")).Clear();
            }
        }
    }
}
