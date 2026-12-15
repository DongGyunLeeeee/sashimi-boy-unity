using System;
using UnityEngine;

namespace SashimiBoy
{
    public sealed class LateStageChart : Stage03Chart
    {
        public int stageNumber;
        public const int SectionCount = 14;
        public const int SoleTurnPhase = 6;
        public const float YellowtailBpm = 140f;
        public const float RoughscaleSoleBpm = 107.95f;

        private static readonly string[] YellowtailLabels =
        {
            "와이어 넣기", "칼집과 내장 두 개", "머리 분리", "턱뼈 분리", "뽈살 두 개 분리", "꼬리 분리",
            "턱살 분리", "척추와 갈비뼈 제거", "껍데기와 필렛 분리", "필렛 네 부위 분리",
            "배꼽살 6점", "사잇살위 6점", "사잇살아래 6점", "사잇살 6점"
        };
        private static readonly string[] SoleLabels =
        {
            "칼집과 내장 제거", "머리 분리", "꼬리 분리", "배와 등 껍질 제거", "양쪽 지느러미 분리",
            "앞면 칼집 두 번", "Space 뒤집기", "뒷면 칼집 두 번", "갈비뼈 제거", "대가리쪽 12점",
            "반대쪽 12점", "척추 다지기", "오른 지느러미 다지기", "왼 지느러미 다지기"
        };

        public static (string name, int bytes, int durationMs, float bpm, string sha256, string schedule, string beats)
            Source(int stage) => stage switch
        {
            6 => ("yellowtail", 32385040, 168600, YellowtailBpm,
                "c3823cf7fb16442a7f68d24f3789e705ff9c79dedafddb43986133b91e18d92a",
                "21e684c283317cb8d9212564f1135108af2a72fa07cd80b6305233fddca0e674",
                "2df6463e99f1e81e3c7a1b6f5331cc3d20615045999255a426d1ad1b5398d3d2"),
            7 => ("RoughscaleSole", 33529360, 174560, RoughscaleSoleBpm,
                "0365268fb9402c70186fa915e598c8fa4a06593e8e46beabf73affd1306c4587",
                "9f945c5619d24ed7f099b617ca32ac27d37ef34b443e6b0e90cb84066ce55096",
                "6624529752cf1ed71ad7be61423dd4a35d3f1b5e7aa4311d162ece496651f219"),
            _ => throw new InvalidOperationException("Expected a Stage6 or Stage7 chart.")
        };

        public override void Validate()
        {
            var source = Source(stageNumber);
            if (music == null || music.name != source.name || music.frequency != 48000 || music.channels != 2 ||
                Math.Abs(music.length * 1000d - source.durationMs) > 50d || sourceSha256 != source.sha256 ||
                bpm != source.bpm || analysisVersion != 1 || phases == null || phases.Length != SectionCount)
                throw new InvalidOperationException($"Stage{stageNumber} requires its original song and fourteen sections.");

            var labels = stageNumber == 6 ? YellowtailLabels : SoleLabels;
            double previous = 0, deadline = 0;
            for (int i = 0; i < SectionCount; i++)
            {
                var section = phases[i];
                if (section == null || section.label != labels[i] || section.noteTimesMs == null ||
                    section.noteTimesMs.Length == 0 || section.requiredHits != RequiredHitsFor(section.noteTimesMs.Length))
                    throw new InvalidOperationException($"Stage{stageNumber} action or quota mismatch in section {i}.");

                // The section-end stroke and part swaps start at the deadline.
                // Their time belongs to the gap AFTER it, independent of the last hit.
                if (section.noteTimesMs[0] - deadline < MinimumPhaseGapMs)
                    throw new InvalidOperationException($"Stage{stageNumber} section {i} starts before the swap can finish.");
                foreach (double time in section.noteTimesMs)
                {
                    if (!(time - previous >= MinimumNoteGapMs && time < source.durationMs))
                        throw new InvalidOperationException($"Invalid Stage{stageNumber} note spacing in section {i}.");
                    previous = time;
                }
                deadline = section.endTimeMs;
                if (!(deadline - previous >= 1050d && deadline <= source.durationMs - 2000d))
                    throw new InvalidOperationException($"Invalid Stage{stageNumber} deadline in section {i}.");
            }

            // HashSchedule covers quotas, counts (including both 2/2 incisions and
            // the 1/1 turn), every note and deadline. Labels are checked above.
            if (beatTimesMs == null || beatTimesMs.Length < 2 ||
                !(Math.Abs(firstGridBeatSeconds * 1000d - beatTimesMs[0]) <= .001d) ||
                Stage04Chart.HashSchedule(phases) != source.schedule || Stage04Chart.HashBeats(beatTimesMs) != source.beats)
                throw new InvalidOperationException($"Stage{stageNumber} timing differs from the analyzed song.");
        }
    }
}
