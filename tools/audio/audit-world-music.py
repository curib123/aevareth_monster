#!/usr/bin/env python3
"""Measure the ten catalog-backed world recordings without editing audio or Unity assets."""

import argparse
from datetime import datetime, timezone
import hashlib
import json
import math
from pathlib import Path
import re
import struct
import subprocess

import imageio_ffmpeg
import numpy as np


WORLD_IDS = (
    "verdant-reach", "tideglass-coast", "emberfall-peaks", "zephyr-heights",
    "stormforge-reach", "frostveil-expanse", "dawnspire-sanctuary", "umbral-hollow",
    "venomfen-marsh", "astral-reverie",
)
RESOURCE_DIRECTORY = Path("Assets/_Aevareth_Monster_Realm/Resources")
CATALOG_RESOURCE = Path("Aevareth/Audio/MusicCatalog.json")
AUDIO_EXTENSIONS = {".ogg", ".wav", ".mp3", ".aif", ".aiff", ".flac"}


def dbfs(value):
    return 20.0 * math.log10(value) if value > 0 else None


def rms(samples):
    return float(np.sqrt(np.einsum("ij,ij->", samples, samples, dtype=np.float64) / samples.size))


def analyze_samples(samples, sample_rate, gain=1.0, silence_dbfs=-60.0):
    """PCM amplitudes use full scale 1.0; silence means consecutive quiet sample frames."""
    samples = np.asarray(samples)
    if samples.ndim != 2 or samples.shape[0] < 2 or samples.shape[1] < 1:
        raise ValueError("Audio must contain at least two frames and one channel.")
    if not np.issubdtype(samples.dtype, np.floating) or not np.isfinite(samples).all():
        raise ValueError("PCM samples must be finite floating-point amplitudes.")
    if sample_rate <= 0 or not math.isfinite(gain) or not math.isfinite(silence_dbfs):
        raise ValueError("Sample rate, gain and silence threshold must be valid.")
    effective_gain = min(1.0, max(0.0, gain))
    frames, channels = samples.shape
    duration = frames / sample_rate
    absolute = np.abs(samples)
    peak = float(absolute.max())
    active = np.flatnonzero(np.any(absolute > 10.0 ** (silence_dbfs / 20.0), axis=1))
    del absolute
    overall_rms = rms(samples)
    window = min(frames, sample_rate)
    deltas = np.abs(np.diff(samples, axis=0))
    interior_p999 = float(np.quantile(deltas, .999, overwrite_input=True))
    del deltas
    boundary = np.abs(samples[0].astype(np.float64) - samples[-1].astype(np.float64))
    boundary_peak = float(boundary.max())
    correlation = None
    if channels == 2:
        left, right = samples[:, 0], samples[:, 1]
        left_mean = float(left.mean(dtype=np.float64))
        right_mean = float(right.mean(dtype=np.float64))
        left_var = float(np.einsum("i,i->", left, left, dtype=np.float64) / frames - left_mean ** 2)
        right_var = float(np.einsum("i,i->", right, right, dtype=np.float64) / frames - right_mean ** 2)
        if left_var > 0 and right_var > 0:
            covariance = float(np.einsum("i,i->", left, right, dtype=np.float64) / frames - left_mean * right_mean)
            correlation = max(-1.0, min(1.0, covariance / math.sqrt(left_var * right_var)))
    return {
        "sample_rate_hz": int(sample_rate), "channels": int(channels), "sample_frames": int(frames),
        "duration_seconds": duration, "sample_peak": peak, "sample_peak_dbfs": dbfs(peak),
        "rms": overall_rms, "rms_dbfs": dbfs(overall_rms), "effective_catalog_gain": effective_gain,
        "gain_adjusted_rms": overall_rms * effective_gain,
        "gain_adjusted_rms_dbfs": dbfs(overall_rms * effective_gain),
        "silence_threshold_dbfs": silence_dbfs,
        "leading_silence_seconds": int(active[0]) / sample_rate if active.size else duration,
        "trailing_silence_seconds": (frames - 1 - int(active[-1])) / sample_rate if active.size else duration,
        "start_one_second_rms": rms(samples[:window]), "end_one_second_rms": rms(samples[-window:]),
        "boundary_jump_per_channel": boundary.tolist(), "boundary_jump_max": boundary_peak,
        "interior_absolute_delta_p999": interior_p999,
        "boundary_jump_to_interior_p999": boundary_peak / interior_p999 if interior_p999 > 0 else None,
        "stereo_correlation": correlation,
    }


def decode_audio(path):
    """FFmpeg emits float WAV to memory; its EBU R128 filter measures without changing the source."""
    command = [imageio_ffmpeg.get_ffmpeg_exe(), "-hide_banner", "-nostdin", "-nostats", "-i", str(path),
               "-map", "0:a:0", "-vn", "-sn", "-dn", "-af", "ebur128=peak=true:framelog=verbose",
               "-c:a", "pcm_f32le", "-f", "wav", "pipe:1"]
    decoded = subprocess.run(command, stdout=subprocess.PIPE, stderr=subprocess.PIPE, check=False)
    stderr = decoded.stderr.decode("utf-8", errors="replace")
    if decoded.returncode:
        raise ValueError(f"FFmpeg could not decode {path}: {stderr[-2000:]}")
    wav = memoryview(decoded.stdout)
    if len(wav) < 12 or wav[:4] != b"RIFF" or wav[8:12] != b"WAVE":
        raise ValueError(f"FFmpeg did not emit a WAV stream for {path}.")
    position = 12
    sample_rate = channels = None
    samples = None
    while position + 8 <= len(wav):
        chunk_id = wav[position:position + 4]
        size = struct.unpack_from("<I", wav, position + 4)[0]
        start = position + 8
        if chunk_id == b"fmt ":
            if size < 16 or start + size > len(wav):
                raise ValueError("Malformed decoded WAV format chunk.")
            kind, channels, sample_rate, _, alignment, bits = struct.unpack_from("<HHIIHH", wav, start)
            if kind == 0xFFFE and size >= 40:
                kind = struct.unpack_from("<H", wav, start + 24)[0]
            if kind != 3 or bits != 32 or alignment != channels * 4:
                raise ValueError("Expected native-channel 32-bit float PCM from FFmpeg.")
        elif chunk_id == b"data":
            if channels is None or sample_rate is None:
                raise ValueError("Decoded WAV has audio before its format.")
            end = len(wav) if size == 0xFFFFFFFF else start + size
            if end > len(wav) or (end - start) % (channels * 4):
                raise ValueError("Decoded WAV contains incomplete PCM frames.")
            samples = np.frombuffer(wav[start:end], dtype="<f4").reshape(-1, channels)
            break
        elif start + size > len(wav):
            raise ValueError("Malformed decoded WAV chunk.")
        position = start + size + (size & 1)
    if samples is None:
        raise ValueError(f"No decoded PCM found for {path}.")
    summary = stderr.rsplit("Summary:", 1)[-1]
    loudness = {}
    for name, pattern in {
        "integrated_lufs": r"Integrated loudness:.*?\bI:\s*(-?\d+(?:\.\d+)?|-?inf)\s+LUFS",
        "loudness_range_lu": r"Loudness range:.*?\bLRA:\s*(-?\d+(?:\.\d+)?|-?inf)\s+LU",
        "true_peak_dbfs": r"True peak:.*?\bPeak:\s*(-?\d+(?:\.\d+)?|-?inf)\s+dBFS",
    }.items():
        match = re.search(pattern, summary, re.DOTALL)
        if match is None:
            raise ValueError(f"FFmpeg EBU R128 summary is missing {name} for {path}.")
        value = float(match.group(1))
        loudness[name] = value if math.isfinite(value) else None
    return sample_rate, samples, loudness


def resolve_resource(resources, resource):
    if not isinstance(resource, str) or not resource.startswith("Aevareth/Audio/Music/") or "\\" in resource:
        raise ValueError(f"Invalid music Resources key: {resource!r}")
    if any(part in ("", ".", "..") or ":" in part for part in resource.split("/")):
        raise ValueError(f"Invalid music Resources key: {resource!r}")
    base = resources.joinpath(*resource.split("/"))
    matches = [path for path in base.parent.glob(base.name + ".*") if path.suffix.lower() in AUDIO_EXTENSIONS]
    if len(matches) != 1 or not matches[0].resolve().is_relative_to(resources.resolve()):
        raise ValueError(f"Resources key must resolve to exactly one audio file: {resource}")
    return matches[0]


def audit_catalog(project_root):
    resources = project_root / RESOURCE_DIRECTORY
    catalog_path = resources / CATALOG_RESOURCE
    catalog_bytes = catalog_path.read_bytes()
    catalog = json.loads(catalog_bytes)
    tracks = []
    for world_id in WORLD_IDS:
        cue_id = "bgm_world_" + world_id.replace("-", "_")
        matches = [cue for cue in catalog["cues"] if cue.get("id") == cue_id]
        if len(matches) != 1:
            raise ValueError(f"Catalog must contain exactly one cue {cue_id}.")
        cue = matches[0]
        path = resolve_resource(resources, cue["resource"])
        before = path.stat()
        with path.open("rb") as source:
            sha256 = hashlib.file_digest(source, "sha256").hexdigest()
        sample_rate, samples, loudness = decode_audio(path)
        metrics = analyze_samples(samples, sample_rate, float(cue.get("gain", 1.0)))
        gain_db = dbfs(metrics["effective_catalog_gain"])
        for name in ("integrated_lufs", "true_peak_dbfs"):
            value = loudness[name]
            loudness["gain_adjusted_" + name] = value + gain_db if value is not None and gain_db is not None else None
        after = path.stat()
        if (before.st_size, before.st_mtime_ns) != (after.st_size, after.st_mtime_ns):
            raise ValueError(f"Audio changed during measurement; rerun the audit: {path}")
        tracks.append({"world_id": world_id, "cue_id": cue_id, "resource": cue["resource"],
                       "path": path.relative_to(project_root).as_posix(), "sha256": sha256, "file_bytes": before.st_size,
                       "catalog_metadata": {key: cue.get(key) for key in
                                            ("loop", "gain", "durationSeconds", "bpm", "beatsPerBar", "beatUnit", "transitionSeconds")},
                       **metrics, **loudness})
        del samples
    if catalog_path.read_bytes() != catalog_bytes:
        raise ValueError("Music catalog changed during measurement; rerun the audit.")
    return {
        "schema_version": 1, "measured_utc": datetime.now(timezone.utc).isoformat(),
        "catalog": catalog_path.relative_to(project_root).as_posix(),
        "catalog_sha256": hashlib.sha256(catalog_bytes).hexdigest(), "track_count": len(tracks),
        "decoder": "FFmpeg via installed imageio_ffmpeg; native-rate/channel float PCM; EBU R128 true-peak meter",
        "measurement_notes": [
            "Source audio and Unity assets are read-only. RMS combines channel energy without downmixing.",
            "Gain-adjusted levels apply only the catalog gain clamped to [0,1], excluding user volume, ducking and fades.",
            "Leading/trailing silence uses consecutive sample frames with every channel at or below -60 dBFS.",
            "Boundary jump compares last/first sample amplitudes with pooled interior absolute sample deltas at percentile 99.9.",
            "Null dB or correlation values mean silence, zero gain or undefined variance; no non-finite JSON numbers are emitted.",
            "EBU R128 integrated loudness and true peak are FFmpeg meter results; its printed summary rounds to 0.1 units.",
            "Signal measurements do not certify an audible seamless loop, planned key/tempo, composition quality or listening comfort.",
        ], "tracks": tracks,
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--project-root", type=Path, default=Path(__file__).resolve().parents[2])
    parser.add_argument("--output", type=Path, required=True, help="JSON report path outside Assets")
    args = parser.parse_args()
    root = args.project_root.resolve()
    output = args.output.resolve()
    if output.suffix.lower() != ".json" or output.is_relative_to(root / "Assets"):
        parser.error("The report must be a .json file outside Assets; source assets cannot be overwritten.")
    try:
        report = audit_catalog(root)
        output.parent.mkdir(parents=True, exist_ok=True)
        output.write_text(json.dumps(report, indent=2, allow_nan=False) + "\n", encoding="utf-8")
    except (OSError, ValueError, KeyError, TypeError) as error:
        parser.error(str(error))
    print(json.dumps({"report": str(output), "track_count": report["track_count"]}))


if __name__ == "__main__":
    main()
