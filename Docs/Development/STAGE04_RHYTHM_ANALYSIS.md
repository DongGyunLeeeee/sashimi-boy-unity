# Stage4 Mullet rhythm source and chart

Issue #92 uses the exact full `mullet.wav`: 37,192,720 bytes, SHA256 `7675f378909922379033eb7a100102b5753967d40fcadd79219798cad395b410`, PCM16 stereo48kHz,9,294,720frames,193.640seconds. Source bytes and speed are unchanged.

The 189 approved note times and eight deadlines are preserved in STAGE04_RHYTHM_ANALYSIS.json. Counts are24,32,32,1,32,36,16,16;70% rounded up gives17,23,23,1,23,26,12,12. The single flip is80.125s. Each slicing phase yields12 pieces; final note187.475s leaves6.165s of audio, with final deadline189s. Minimum note spacing500ms,contact tail1100ms,deadline-to-next-note1175ms.

## Timing method

10ms positive log-energy onset bins use160/1000Hz first-order band separation after averaged4kHz analysis. Local eighth-pulse circular phase searches imply approximately103–106BPM, rather than the catalog placeholder110BPM. Nominal104BPM is informational/fallback; actual note scheduling uses explicit source milliseconds. Current shared rhythm judgement clamps BPM below120 to the same125ms Casual max window.

Local-fit centers are converted to explicit eighth-lattice anchors, unwrapped by the nearest average-period pulse count. The editor compiler interpolates source milliseconds between anchors, extrapolates the first/last local period to cover the full song, and retains one consistent odd eighth parity as quarter pulses. This creates a continuous map across phase gaps; no beat interval is silently stretched over a gameplay pause. The parity is not claimed to be the musical downbeat. Source-time beat interpolation uses the unchanged Stage03Chart.BeatPhase01 implementation.

The compiler rederives the map from anchors and requires exact equality with stored beatTimesMs. The runtime validator pins little-endian BinaryWriter schedule/map SHA256 contracts, source identity, full duration, phase counts/gates/spacing/contact tails and a complete finite ordered map. Schedule hash encodes phase count, each requiredHits/endTimeMs/note count, and each double note time. Map hash encodes count and double pulse times. Labels reuse the existing Stage3 Korean phase labels.

Signal-derived timings have moderate confidence.10ms analysis resolution does not establish sample-accurate perceptual attack labels. Broad energy drops near59–60,120,165–166 and184seconds are clues, not verified bar/verse/chorus boundaries. Listening, rhythm readability, cue preview, camera/action feel and actual input remain human checks. Source/Stage1–3 timing and judgement code must remain unchanged.

## Authoritative generation

`Stage04ChartAuthoring.BuildChart()` checks raw source length/SHA, loads the imported AudioClip, compiles analysis/tempo anchors deterministically, validates, and creates or updates `Assets/_SashimiBoy/Data/Generated/Stage04PlayableChart.asset` without replacing its GUID. The Stage4 scene generator assigns the returned Stage04Chart to the existing Stage03GameController.chart field. This method never opens a scene. `Compile(json,clip)` returns an unsaved validated temporary chart for focused tests. Generated asset creation requires Unity; this document does not claim execution of Unity or tests.
