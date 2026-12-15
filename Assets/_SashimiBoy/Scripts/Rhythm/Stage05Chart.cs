using System;
using UnityEngine;

namespace SashimiBoy
{
    [CreateAssetMenu(menuName = "Sashimi Boy/Stage05 Chart")]
    public sealed class Stage05Chart : Stage03Chart
    {
        public const int MackerelTurnPhase = 4;
        public const string MackerelSourceSha256 = "d9785dd9e441c215588aca5d1a16abaf9c838fff0ce1b207d726f1f0407f615d";
        public const long SourceBytes = 37799440;
        public const double SourceDurationSeconds = 196.8d;
        public const int AnalysisVersion = 1;
        public const float NominalBpm = 69.05f;
        public const string ScheduleSha256 = "17828a639c8a711ed7235f7375befcd7449a6b68716ac4bfb96cabe4be3447da";
        public const string TempoMapSha256 = "c13aeb2d23e5150a4313cd86dbd9ba559190a9e37a1864e33136005b802c5040";
        private static readonly int[] NoteCounts = { 18, 20, 24, 30, 1, 36, 16, 16 };
        private static readonly string[] Labels =
        {
            "머리 분리", "꼬리 분리", "내장 손질", "앞 필렛 분리",
            "Space 뒤집기", "뒤 필렛 분리", "앞 필렛 12점", "뒤 필렛 12점"
        };

        public override void Validate()
        {
            if (music == null || music.channels != 2 || music.frequency != 48000 ||
                Math.Abs(music.length - SourceDurationSeconds) > .05d ||
                sourceSha256 != MackerelSourceSha256 || analysisVersion != AnalysisVersion ||
                bpm != NominalBpm || phases == null || phases.Length != PhaseCount)
                throw new InvalidOperationException("Stage5 requires the full Mackerel recording and eight sections.");

            double previous = -MinimumNoteGapMs, deadline = -250d;
            for (int i = 0; i < PhaseCount; i++)
            {
                var part = phases[i];
                if (part == null || part.label != Labels[i] || part.noteTimesMs == null ||
                    part.noteTimesMs.Length != NoteCounts[i] || part.requiredHits != RequiredHitsFor(NoteCounts[i]))
                    throw new InvalidOperationException("Incorrect Stage5 action or hit quota in section " + i);

                double first = part.noteTimesMs[0];
                if ((i > 0 && first - previous < MinimumPhaseGapMs) || first - deadline < 250d)
                    throw new InvalidOperationException("Missing separation time before Stage5 section " + i);
                foreach (double time in part.noteTimesMs)
                {
                    if (!(time >= 0 && time - previous >= MinimumNoteGapMs && time < SourceDurationSeconds * 1000d))
                        throw new InvalidOperationException("Invalid Stage5 note order, range or spacing.");
                    previous = time;
                }
                deadline = part.endTimeMs;
                if (!(deadline - previous >= ContactTailMs && deadline < SourceDurationSeconds * 1000d))
                    throw new InvalidOperationException("Missing Stage5 contact tail in section " + i);
            }

            if (previous > SourceDurationSeconds * 1000d - 3000d || beatTimesMs == null || beatTimesMs.Length != 226 ||
                !(Math.Abs(firstGridBeatSeconds * 1000d - beatTimesMs[0]) <= .001d) ||
                Stage04Chart.HashSchedule(phases) != ScheduleSha256 || Stage04Chart.HashBeats(beatTimesMs) != TempoMapSha256)
                throw new InvalidOperationException("Stage5 notes, section end times or source-time pulses changed.");
        }
    }
}
