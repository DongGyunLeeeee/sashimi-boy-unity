using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SashimiBoy.Tests
{
    public sealed class Stage04DialogueEditModeTests
    {
        private const string Scenario = "SashimiBoy.DayWorldScenario";

        private sealed class ExpectedLine
        {
            public readonly int Page;
            public readonly string Kind, Speaker, Text, Action;
            public ExpectedLine(int page, string kind, string speaker, string text, string action)
            { Page = page; Kind = kind; Speaker = speaker; Text = text; Action = action; }
        }

        private static object Beat(string name) => Enum.Parse(RuntimeReflection.RuntimeType("SashimiBoy.DayWorldBeat"), name);
        private static object[] Lines(string alias) => ((IEnumerable)RuntimeReflection.InvokeStatic(Scenario, "Lines", alias)).Cast<object>().ToArray();
        private static object[] Route(int day, string beat, string npc) => ((IEnumerable)RuntimeReflection.InvokeStatic(Scenario, "LinesForNpc", day, Beat(beat), npc)).Cast<object>().ToArray();
        private static string Field(object line, string name) => RuntimeReflection.GetField(line, name)?.ToString() ?? string.Empty;
        private static string[] Snapshot(object[] lines) => lines.Select(line => JsonUtility.ToJson(line)).ToArray();

        [TestCase("Work", "seongho", 12, 2, 2)]
        [TestCase("AfterWorkConversation", "minjae", 8, 2, 0)]
        [TestCase("EveningConversation", "misuk", 11, 3, 0)]
        public void StageFourRoute_PreservesReviewedOriginalTextPagesAndLineKinds(string beat, string npc, int speech, int thought, int action)
        {
            var actual = Route(4, beat, npc);
            var expected = Expected(npc);
            Assert.That(actual, Has.Length.EqualTo(expected.Length), npc + " encounter #2");
            for (int index = 0; index < expected.Length; index++)
            {
                var line = actual[index];
                var oracle = expected[index];
                string context = npc + " encounter #2 line " + (index + 1);
                Assert.That(Field(line, "kind"), Is.EqualTo(oracle.Kind), context + " kind");
                Assert.That(Field(line, "speaker"), Is.EqualTo(oracle.Speaker), context + " speaker");
                Assert.That(Field(line, "text"), Is.EqualTo(oracle.Text), context + " original punctuation and line breaks");
                Assert.That(RuntimeReflection.GetField(line, "sourcePage"), Is.EqualTo(oracle.Page), context + " individual PDF page");
                Assert.That(Field(line, "actionId"), Is.EqualTo(oracle.Action), context + " action stays separate from speech");
                if (oracle.Kind == "Action")
                    Assert.That(Convert.ToSingle(RuntimeReflection.GetField(line, "autoAdvanceDelay")), Is.GreaterThan(0f), context + " action advances through the existing runner");
            }
            Assert.That(actual.Count(line => Field(line, "kind") == "Speech"), Is.EqualTo(speech), npc + " speech count");
            Assert.That(actual.Count(line => Field(line, "kind") == "Thought"), Is.EqualTo(thought), npc + " thought count");
            Assert.That(actual.Count(line => Field(line, "kind") == "Action"), Is.EqualTo(action), npc + " action count");
            Assert.That(Snapshot(actual), Is.Not.EqualTo(Snapshot(Lines(npc))), npc + " encounter #2 must remain distinct from its legacy encounter");
        }

        [TestCase(1, "MorningConversation", "misuk", "misuk", 19)]
        [TestCase(1, "AfterWorkConversation", "cheolsu", "cheolsu", 16)]
        [TestCase(2, "MorningConversation", "seongho", "seongho", 10)]
        [TestCase(2, "AfterWorkConversation", "minjae", "minjae", 14)]
        [TestCase(3, "MorningConversation", "junseok", "junseok", 18)]
        [TestCase(3, "AfterWorkConversation", "cheolsu", "cheolsu_day3", 13)]
        [TestCase(3, "EveningConversation", "jaehoon", "jaehoon", 19)]
        public void LegacyRoutes_KeepEveryExistingAliasPayload(int day, string beat, string npc, string alias, int existingCount)
        {
            var legacy = Lines(alias);
            Assert.That(legacy, Has.Length.EqualTo(existingCount), alias + " retained source count");
            CollectionAssert.AreEqual(Snapshot(legacy), Snapshot(Route(day, beat, npc)), day + "/" + beat + "/" + npc);
        }

        [Test]
        public void StageFour_RejectsEveryOtherBeatOrNpcCombination()
        {
            string[] npcs = { "seongho", "minjae", "misuk", "cheolsu", "junseok", "jaehoon", "seojin", "seongho_day4", "unknown", string.Empty, null };
            foreach (string beat in Enum.GetNames(RuntimeReflection.RuntimeType("SashimiBoy.DayWorldBeat")))
                foreach (string npc in npcs)
                {
                    bool allowed = beat == "Work" && npc == "seongho" ||
                        beat == "AfterWorkConversation" && npc == "minjae" ||
                        beat == "EveningConversation" && npc == "misuk";
                    if (allowed) continue;
                    Assert.That(Route(4, beat, npc), Is.Empty, "Unsupported Stage4 route: " + beat + "/" + (npc ?? "<null>"));
                }
        }

        [TestCase(-1)]
        [TestCase(0)]
        // The playable sequence currently ends at Day7. Day8 is the first
        // future day and must not expose even the new counter conversations.
        [TestCase(8)]
        [TestCase(int.MaxValue)]
        public void UnsupportedDays_DoNotAssignFutureOrLegacyEncounters(int day)
        {
            foreach (string beat in Enum.GetNames(RuntimeReflection.RuntimeType("SashimiBoy.DayWorldBeat")))
                foreach (string npc in new[] { "misuk", "seongho", "minjae", "cheolsu", "junseok", "jaehoon", "seojin" })
                    Assert.That(Route(day, beat, npc), Is.Empty, day + "/" + beat + "/" + npc);
        }

        [Test]
        public void UnknownLegacyAlias_RemainsEmpty()
        {
            Assert.That(Lines("unknown"), Is.Empty);
            Assert.That(Lines(null), Is.Empty);
        }

        // Fixed oracle from the Owner-reviewed encounter #2 transcript. Page numbers are
        // local to each character PDF; source punctuation and speech wrapping are intentional.
        private static ExpectedLine[] Expected(string npc)
        {
            switch (npc)
            {
                case "seongho": return new[]
                {
                    new ExpectedLine(2, "Speech", "성호", "케빈 나 회 포장하러 왔다.", ""),
                    new ExpectedLine(2, "Speech", "성호", "너 래퍼 한다며.", ""),
                    new ExpectedLine(2, "Speech", "케빈", "래퍼를 ‘한다ʼ는 게 뭔데요.", ""),
                    new ExpectedLine(2, "Speech", "성호", "랩 하는 거.", ""),
                    new ExpectedLine(2, "Speech", "케빈", "맞긴 하네요.", ""),
                    new ExpectedLine(2, "Speech", "성호", "곡 몇 개 냈냐.", ""),
                    new ExpectedLine(2, "Speech", "케빈", "아직 제대로 낸 건….", ""),
                    new ExpectedLine(2, "Speech", "성호", "음… 그럼 래퍼 준비생이네.", ""),
                    new ExpectedLine(2, "Thought", "케빈 · 속마음", "(정확해서 더 열받는다.)", ""),
                    new ExpectedLine(2, "Speech", "성호", "나는 배달기사다.", ""),
                    new ExpectedLine(2, "Speech", "케빈", "네.", ""),
                    new ExpectedLine(2, "Speech", "성호", "왜냐하면 오늘도 배달했으니까.", ""),
                    new ExpectedLine(2, "Action", "", "케빈이 조용해진다.", "kevin_quiet"),
                    new ExpectedLine(2, "Speech", "성호", "래퍼면 오늘 랩 해.", ""),
                    new ExpectedLine(3, "Action", "", "오토바이를 타고 떠난다.", "motorcycle_depart"),
                    new ExpectedLine(3, "Thought", "케빈 · 속마음", "(헛소리인 줄 알았는데 왜 데미지가 들어오지.)", ""),
                };
                case "minjae": return new[]
                {
                    new ExpectedLine(2, "Speech", "민재", "케빈 그때 보낸 곡 들어봤다.", ""),
                    new ExpectedLine(2, "Speech", "케빈", "어 민재 어땠냐.", ""),
                    new ExpectedLine(2, "Speech", "민재", "솔직히 말해도 돼?", ""),
                    new ExpectedLine(2, "Speech", "케빈", "어.", ""),
                    new ExpectedLine(2, "Speech", "민재", "아니다\n친구를 잃고 싶지 않아.", ""),
                    new ExpectedLine(2, "Thought", "케빈 · 속마음", "(이미 잃었다.)", ""),
                    new ExpectedLine(2, "Speech", "민재", "근데 훅은 계속 생각남.", ""),
                    new ExpectedLine(2, "Speech", "케빈", "진짜?", ""),
                    new ExpectedLine(3, "Speech", "민재", "응. 짜증나게.", ""),
                    new ExpectedLine(3, "Thought", "케빈 · 속마음", "(최고의 평가를 받았다.)", ""),
                };
                case "misuk": return new[]
                {
                    new ExpectedLine(2, "Speech", "미숙", "케빈아!", ""),
                    new ExpectedLine(2, "Speech", "케빈", "으악.", ""),
                    new ExpectedLine(2, "Speech", "미숙", "왜 사람 보고 놀라.", ""),
                    new ExpectedLine(2, "Thought", "케빈 · 속마음", "(새벽 한 시에 쓰레기봉투 들고 계시면 누구든 놀랍니다.)", ""),
                    new ExpectedLine(3, "Speech", "미숙", "요즘 밤마다 쿵쿵거리던데.", ""),
                    new ExpectedLine(3, "Speech", "케빈", "죄송해요. 비트 만들고 있어서….", ""),
                    new ExpectedLine(3, "Speech", "미숙", "네가 만드는 거였어?", ""),
                    new ExpectedLine(3, "Speech", "케빈", "네.", ""),
                    new ExpectedLine(3, "Speech", "미숙", "난 윗집 세탁기 고장 난 줄 알았지.", ""),
                    new ExpectedLine(3, "Thought", "케빈 · 속마음", "(808 베이스가 통돌이 세탁기로 판정됐다.)", ""),
                    new ExpectedLine(3, "Speech", "미숙", "근데 저번에 그 둥둥둥 하는 건 괜찮더라.", ""),
                    new ExpectedLine(3, "Speech", "케빈", "진짜요?", ""),
                    new ExpectedLine(3, "Speech", "미숙", "응. 빨래 개는데 박자가 맞더라고.", ""),
                    new ExpectedLine(3, "Thought", "케빈 · 속마음", "(첫 번째 청취자를 확보했다.)", ""),
                };
                default: throw new ArgumentOutOfRangeException(nameof(npc));
            }
        }
    }
}
