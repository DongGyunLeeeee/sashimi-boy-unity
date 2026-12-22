"""Derive the Issue 96 schedules from the full approved stereo PCM recordings.

Run with Python 3.12 and NumPy 2.3.5. Default mode verifies committed JSON.
--write updates only the two Stage 6/7 analysis files.
"""
import argparse
import hashlib
import json
from pathlib import Path
import struct
import wave

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
MUSIC = ROOT / "Assets/_SashimiBoy/Audio/Music"
SOURCES = {
    6: ("Stage_06_Yellowtail/yellowtail.wav",
        "c3823cf7fb16442a7f68d24f3789e705ff9c79dedafddb43986133b91e18d92a"),
    7: ("Stage_07_RoughscaleSole/RoughscaleSole.wav",
        "0365268fb9402c70186fa915e598c8fa4a06593e8e46beabf73affd1306c4587"),
}

# Label, earliest and latest attacks (ms), note budget. Leave rests between
# phrases for the deadline contact and part change while the song continues.
PHRASES = {
    6: [
        ("와이어 넣기", 3000, 14750, 12),
        ("칼집과 내장 두 개", 17250, 27700, 14),
        ("머리 분리", 30200, 40600, 13),
        ("턱뼈 분리", 43100, 53200, 13),
        ("뽈살 두 개 분리", 55700, 66150, 13),
        ("꼬리 분리", 68650, 79250, 14),
        ("턱살 분리", 81750, 92150, 14),
        ("척추와 갈비뼈 제거", 94650, 105650, 15),
        ("껍데기와 필렛 분리", 108150, 118400, 14),
        ("필렛 네 부위 분리", 120900, 130400, 13),
        ("배꼽살 6점", 132900, 139200, 8),
        ("사잇살위 6점", 141700, 147500, 8),
        ("사잇살아래 6점", 150000, 156300, 8),
        ("사잇살 6점", 158800, 165300, 8),
    ],
    7: [
        ("칼집과 내장 제거", 2700, 10800, 9),
        ("머리 분리", 13200, 26000, 15),
        ("꼬리 분리", 28500, 42800, 17),
        ("배와 등 껍질 제거", 45300, 62100, 20),
        ("양쪽 지느러미 분리", 64600, 79700, 20),
        ("앞면 칼집 두 번", 82400, 84100, 2),
        ("Space 뒤집기", 86700, 87400, 1),
        ("뒷면 칼집 두 번", 89900, 91600, 2),
        ("갈비뼈 제거", 94100, 105000, 14),
        ("대가리쪽 12점", 107500, 121300, 16),
        ("반대쪽 12점", 123800, 137400, 16),
        ("척추 다지기", 139900, 146300, 10),
        ("오른 지느러미 다지기", 148500, 156000, 10),
        ("왼 지느러미 다지기", 158400, 171200, 17),
    ],
}


def attacks(source):
    """5 ms steps, 40 ms Hann windows, positive log flux in three bands."""
    with wave.open(str(source), "rb") as audio:
        frames = audio.getnframes()
        if (audio.getsampwidth(), audio.getnchannels(), audio.getframerate()) != (2, 2, 48000):
            raise ValueError("Expected stereo 16-bit PCM at 48 kHz")
        samples = np.frombuffer(audio.readframes(frames), dtype="<i2").reshape(-1, 2)
        mono = samples.mean(axis=1) / 32768
    window = np.hanning(1920)
    blocks = np.lib.stride_tricks.sliding_window_view(np.pad(mono, 960), 1920)[::240]
    bands = []
    previous = 0
    for k in range(0, len(blocks), 600):
        spectrum = np.log1p(np.abs(np.fft.rfft(blocks[k:k+600] * window, axis=1))[:, :480])
        delta = np.maximum(np.diff(spectrum, axis=0, prepend=previous), 0)
        previous = spectrum[-1:]
        bands.append(np.column_stack([delta[:, 1:7].mean(1), delta[:, 7:80].mean(1), delta[:, 80:].mean(1)]))
    bands = np.vstack(bands)
    novelty = (bands / np.maximum(np.quantile(bands, .95, axis=0), 1e-9)).mean(1)
    local_max = np.lib.stride_tricks.sliding_window_view(np.pad(novelty, 7), 15).max(1)
    peaks = np.flatnonzero((novelty == local_max) & (novelty >= np.quantile(novelty, .8)))
    weights = np.minimum(novelty[peaks], np.quantile(novelty[peaks], .97))
    return frames // 48, peaks * 5, weights


def track_pulses(length, times, weights):
    """Find a recurring subdivision, then follow local phase drift in source time."""
    rates = np.arange(1000, 6600) / 20  # 50 to 330 pulses/min, 0.05 step
    response = np.concatenate([
        np.abs(np.sum(np.exp(2j * np.pi * block[:, None] * times / 60000) * weights, axis=1))
        for block in np.array_split(rates, 28)
    ])
    period = 60000 / rates[response.argmax()]
    centres = np.arange(0, length + 2000, 2000)
    phasors = weights * np.exp(2j * np.pi * times / period)
    phases = [np.angle(np.sum(phasors * np.exp(-.5 * ((times - c) / 3600)**2))) for c in centres]
    shift = np.unwrap(phases) * period / (2 * np.pi)
    indices = np.arange(-8, int(length / period) + 10)
    pulses = np.interp(indices, (centres - shift) / period, centres, left=-1, right=length+1)
    pulses = pulses[(pulses >= 0) & (pulses < length)]
    quality = weights * np.exp(-.5 * ((times - pulses[:, None]) / 32)**2)
    # Use the stronger alternating pulse as the HUD beat, including rests.
    parity = np.argmax([quality[k::2].max(axis=1).sum() for k in (0, 1)])
    beats = pulses[parity::2]
    candidates = []
    for beat, strengths in zip(beats, quality[parity::2]):
        i = strengths.argmax()
        if abs(times[i] - beat) <= 48:
            candidates.append((int(times[i]), float(strengths[i])))
    return float(rates[response.argmax()] / 2), np.round(beats, 1).tolist(), candidates


def section(candidates, label, start, end, count):
    """Choose strong, distributed attacks without long gaps inside a phrase."""
    targets = np.linspace(start+130, end-130, count) if count > 1 else [(start+end)/2]
    attacks = [(t, q) for t, q in candidates if start <= t <= end]
    states = [(0., [])]
    for target in targets:
        updated = []
        for t, q in attacks:
            allowed = [(s, path) for s, path in states if not path or 360 <= t - path[-1] <= 1800]
            if allowed:
                score, path = max(allowed)
                score += np.log1p(q) - ((t - target) / 680)**2
                updated.append((score, path + [t]))
        if not updated:
            raise ValueError(f"Too few clear attacks for {label}")
        states = updated
    _, notes = max(states)
    return dict(label=label, requiredHits=(70 * count + 99) // 100,
                endTimeMs=notes[-1] + 1100, noteTimesMs=notes)


def digest(values):
    return hashlib.sha256(struct.pack("<i", len(values)) + b"".join(values)).hexdigest()


def generate(stage):
    filename, expected = SOURCES[stage]
    source = MUSIC / filename
    if hashlib.sha256(source.read_bytes()).hexdigest() != expected:
        raise ValueError(f"Source checksum mismatch: {source}")
    length, times, weights = attacks(source)
    bpm, beats, candidates = track_pulses(length, times, weights)
    phases = [section(candidates, *phrase) for phrase in PHRASES[stage]]
    notes = [t for part in phases for t in part["noteTimesMs"]]
    gaps = [b["noteTimesMs"][0] - a["endTimeMs"] for a, b in zip(phases, phases[1:])]
    if min(gaps) < 1250 or length - phases[-1]["endTimeMs"] < 2000:
        raise ValueError("Insufficient section transition or outro")
    # BinaryWriter layout of Stage04Chart.HashSchedule and HashBeats.
    schedule = digest([
        struct.pack("<idi", p["requiredHits"], p["endTimeMs"], len(p["noteTimesMs"]))
        + b"".join(struct.pack("<d", t) for t in p["noteTimesMs"]) for p in phases
    ])
    tempo = digest([struct.pack("<d", beat) for beat in beats])
    result = dict(issue=96, stageNumber=stage, analysisVersion=1, sourceSha256=expected,
                  sourceBytes=source.stat().st_size, sourceDurationMs=length, bpm=bpm,
                  scheduleSha256=schedule, tempoMapSha256=tempo, beatTimesMs=beats, phases=phases)
    deviation = max(min(abs(beat - t) for beat in beats) for t in notes)
    print(f"Stage {stage}: {bpm} BPM, {len(beats)} beats, {len(notes)} notes, "
          f"min interval {min(np.diff(notes))} ms, min transition {min(gaps)} ms, "
          f"max deviation {deviation:.1f} ms, outro {length - phases[-1]['endTimeMs']} ms")
    return json.dumps(result, ensure_ascii=False, indent=2) + "\n"


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--write", action="store_true")
    args = parser.parse_args()
    for stage in SOURCES:
        data = generate(stage)
        destination = ROOT / f"Docs/Development/STAGE0{stage}_RHYTHM_ANALYSIS.json"
        if args.write:
            destination.write_text(data, encoding="utf-8", newline="\n")
        elif data != destination.read_text(encoding="utf-8"):
            raise SystemExit(f"Regeneration differs from {destination}")
