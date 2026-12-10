using System;
using System.IO;
using System.Security.Cryptography;
using UnityEngine;

namespace SashimiBoy
{
    // Shares the existing eight-phase runtime and serialized phase data, while
    // leaving the Stage3 source identity and validation contract intact.
    [CreateAssetMenu(menuName = "Sashimi Boy/Stage04 Chart")]
    public sealed class Stage04Chart : Stage03Chart
    {
        public const string MulletSourceSha256 = "7675f378909922379033eb7a100102b5753967d40fcadd79219798cad395b410";
        public const long SourceBytes = 37192720;
        public const double SourceDurationSeconds = 193.640d;
        public const int AnalysisVersion = 1;
        public const float NominalBpm = 104f;
        public const string ScheduleSha256 = "1dbe788a8e2ac445d5b55ee8823151ab2294870caefca2ae8783173f3531bb6d";
        public const string TempoMapSha256 = "98996cd1354a8a61c990465569a217873ac115321bb6cd26769f6f6501df33af";
        private static readonly int[] NoteCounts = { 24, 32, 32, 1, 32, 36, 16, 16 };

        public override void Validate()
        {
            if (music == null || Math.Abs(music.length - SourceDurationSeconds) > .05d ||
                sourceSha256 != MulletSourceSha256 || analysisVersion != AnalysisVersion ||
                !Finite(bpm) || bpm != NominalBpm || !Finite(firstGridBeatSeconds) ||
                phases == null || phases.Length != PhaseCount)
                throw new InvalidOperationException("Stage4 requires its full approved Mullet source and chart identity.");
            double previous = -MinimumNoteGapMs, previousLast = -MinimumPhaseGapMs, previousEnd = -250d;
            for (int i = 0; i < phases.Length; i++)
            {
                var phase = phases[i];
                if (phase == null || string.IsNullOrWhiteSpace(phase.label) || phase.noteTimesMs == null ||
                    phase.noteTimesMs.Length != NoteCounts[i] || phase.requiredHits != RequiredHitsFor(NoteCounts[i]))
                    throw new InvalidOperationException("Invalid Stage4 phase quota: " + i);
                double first = phase.noteTimesMs[0], last = phase.noteTimesMs[phase.noteTimesMs.Length - 1];
                if (!Finite(phase.endTimeMs) || first - previousLast < MinimumPhaseGapMs - .001d ||
                    first - previousEnd < 250d - .001d || phase.endTimeMs - last < ContactTailMs - .001d ||
                    phase.endTimeMs >= SourceDurationSeconds * 1000d)
                    throw new InvalidOperationException("Stage4 requires continuous music and physical section tails: " + i);
                foreach (double time in phase.noteTimesMs)
                {
                    if (!Finite(time) || time < 0 || time >= SourceDurationSeconds * 1000d ||
                        time - previous < MinimumNoteGapMs - .001d)
                        throw new InvalidOperationException("Invalid Stage4 note order or spacing.");
                    previous = time;
                }
                previousLast = last; previousEnd = phase.endTimeMs;
            }
            if (previous > SourceDurationSeconds * 1000d - 3000d ||
                beatTimesMs == null || beatTimesMs.Length < 300 ||
                beatTimesMs[0] > 650d || beatTimesMs[0] < 0 ||
                !Finite(beatTimesMs[0]) || Math.Abs(firstGridBeatSeconds * 1000d - beatTimesMs[0]) > .001d ||
                SourceDurationSeconds * 1000d - beatTimesMs[beatTimesMs.Length - 1] > 650d)
                throw new InvalidOperationException("Stage4 requires a complete continuous source-time tempo map.");
            for (int i = 1; i < beatTimesMs.Length; i++)
            {
                double gap = beatTimesMs[i] - beatTimesMs[i - 1];
                if (!Finite(beatTimesMs[i]) || gap < 500d || gap > 650d || beatTimesMs[i] >= SourceDurationSeconds * 1000d)
                    throw new InvalidOperationException("Invalid Stage4 tempo map or section-gap discontinuity.");
            }
            if (HashSchedule(phases) != ScheduleSha256 || HashBeats(beatTimesMs) != TempoMapSha256)
                throw new InvalidOperationException("Stage4 timing differs from the Issue92 approved schedule or deterministic tempo map.");
        }

        private static bool Finite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
        public static string HashSchedule(Stage03PhaseChart[] data)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write(data.Length);
                foreach (var phase in data)
                {
                    writer.Write(phase.requiredHits); writer.Write(phase.endTimeMs); writer.Write(phase.noteTimesMs.Length);
                    foreach (double time in phase.noteTimesMs) writer.Write(time);
                }
                writer.Flush(); return Hash(stream.ToArray());
            }
        }
        public static string HashBeats(double[] data)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write(data.Length); foreach (double time in data) writer.Write(time);
                writer.Flush(); return Hash(stream.ToArray());
            }
        }
        private static string Hash(byte[] bytes)
        {
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }
    }
}
