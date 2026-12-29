import os
import sys
import subprocess
import tempfile
import wave
import numpy as np
import requests

try:
    import winreg
except ImportError:
    winreg = None

AUDIO_ROOT = os.path.join("Assets", "_Project", "Audio")
ENDPOINT = "https://api.elevenlabs.io/v1/sound-generation"
SR = 44100


def get_api_key() -> str:
    key = os.environ.get("ELEVENLABS_API_KEY", "").strip()
    if not key and winreg is not None:
        try:
            with winreg.OpenKey(winreg.HKEY_CURRENT_USER, r"Environment") as k:
                val, _ = winreg.QueryValueEx(k, "ELEVENLABS_API_KEY")
                key = str(val).strip()
        except OSError:
            pass
    if not key:
        raise RuntimeError("ELEVENLABS_API_KEY not found in environment.")
    return key


CLIPS = [
    # (relative_path, duration_seconds, prompt_influence, trim_mode, prompt)
    (
        "Props/prop_drop_engine_heavy.wav",
        1.4,
        0.55,
        "impact",
        "Heavy cast-iron car engine block dropped onto concrete garage floor, single massive deep thud with dull steel clank and brief metal rattle, close-mic foley, dry, no reverb, no music",
    ),
    (
        "DoorsAndCaps/cap_slam_metal.wav",
        0.6,
        0.55,
        "impact",
        "Crisp mechanical car part snapping and latching firmly into a metal bracket, tight metallic clunk and spring click, close-mic foley, dry, no reverb",
    ),
    (
        "DoorsAndCaps/cap_drop_metal.wav",
        0.8,
        0.55,
        "impact",
        "Small steel car gas cap dropped onto concrete floor, crisp metallic ping and two quick tiny bounces, close-mic foley, dry, no music",
    ),
    (
        "Props/prop_pickup_generic.wav",
        0.5,
        0.50,
        "impact",
        "Quick soft hand grab handling noise picking up a solid tool or car part, subtle brush and muted thump, close-mic foley, dry",
    ),
    (
        "Props/prop_collision_scrape_soft.wav",
        1.0,
        0.55,
        "soft",
        "Short gritty scrape of a metal car part sliding briefly across a concrete garage floor, realistic foley, dry, no reverb",
    ),
    (
        "Props/prop_drop_metal_heavy.wav",
        1.0,
        0.55,
        "impact",
        "Heavy steel car door dropped flat onto concrete garage floor, loud heavy metallic crash and brief dampened clang, close-mic foley, dry",
    ),
    (
        "Props/prop_drop_metal_small_01.wav",
        0.8,
        0.55,
        "impact",
        "Steel wrench dropped onto concrete workshop floor, sharp bright metallic clink and short bounce, close-mic foley, dry",
    ),
    (
        "Props/prop_drop_metal_small_02.wav",
        0.8,
        0.55,
        "impact",
        "Small metal car bracket dropped onto asphalt, iron clatter and quick settle, close-mic foley, dry",
    ),
    (
        "Props/prop_drop_crate_01.wav",
        0.9,
        0.55,
        "impact",
        "Empty wooden crate dropped onto concrete floor, hollow wooden thud and slight plank rattle, close-mic foley, dry",
    ),
    (
        "Props/prop_drop_crate_02.wav",
        0.9,
        0.55,
        "impact",
        "Sturdy wooden box dropped flat on garage floor, dry knocking impact and tiny corner bounce, close-mic foley, dry",
    ),
    (
        "Props/prop_drop_jerrycan_01.wav",
        1.0,
        0.55,
        "impact",
        "Empty metal fuel jerrycan dropped onto concrete floor, hollow tinny metallic boom and dull rattle, close-mic foley, dry",
    ),
    (
        "Props/prop_drop_jerrycan_02.wav",
        1.0,
        0.55,
        "impact",
        "Steel gasoline jerrycan hitting asphalt, resonant hollow sheet-metal thump and short clatter, close-mic foley, dry",
    ),
    (
        "Props/prop_drop_plastic_01.wav",
        0.7,
        0.55,
        "impact",
        "Hard plastic bottle or container dropped onto concrete floor, hollow plastic clack and quick double bounce, close-mic foley, dry",
    ),
    (
        "Props/prop_drop_plastic_02.wav",
        0.7,
        0.55,
        "impact",
        "Thick molded plastic car trim piece dropped onto hard floor, dull plastic knock and short tap, close-mic foley, dry",
    ),
    (
        "Props/prop_drop_tire_01.wav",
        1.0,
        0.55,
        "impact",
        "Heavy rubber car tire dropped flat onto concrete floor, deep muffled rubbery thud and one soft bounce, close-mic foley, dry",
    ),
    (
        "Props/prop_drop_tire_02.wav",
        1.0,
        0.55,
        "impact",
        "Car tire bouncing lightly onto asphalt, low rubber thump and dampened second thud, close-mic foley, dry",
    ),
    (
        "Props/prop_drop_glass_clink.wav",
        0.9,
        0.55,
        "impact",
        "Thick glass bottle clinking hard onto concrete without shattering, bright glassy ring and quick tiny rattle, close-mic foley, dry",
    ),
    (
        "DoorsAndCaps/door_creak_01.wav",
        1.6,
        0.55,
        "soft",
        "Old rusty car door hinge slowly creaking and squeaking as it is swung open, dry gritty metal groan, close-mic foley, isolated, no background noise",
    ),
    (
        "DoorsAndCaps/door_creak_02.wav",
        1.4,
        0.55,
        "soft",
        "Stiff vintage car door hinge squeaking and groaning briefly while dragged shut, authentic rusted steel creak, close-mic foley, dry, isolated",
    ),
    (
        "DoorsAndCaps/door_open_latch.wav",
        0.6,
        0.55,
        "impact",
        "Mechanical metal car door handle pulling and latch unclicking crisply open, vintage car door, close-mic foley, dry",
    ),
    (
        "DoorsAndCaps/door_close_soft.wav",
        0.8,
        0.55,
        "impact",
        "Old metal car door pushed shut gently, solid muffled latch click and soft hollow thump, close-mic foley, dry",
    ),
    (
        "DoorsAndCaps/door_slam_01.wav",
        0.9,
        0.55,
        "impact",
        "Vintage steel car door slammed shut firmly, punchy heavy hollow metal thud and tight latch clack, close-mic foley, dry",
    ),
    (
        "DoorsAndCaps/door_slam_02.wav",
        0.9,
        0.55,
        "impact",
        "Old car door slammed hard, deep resonant metallic boom with sharp mechanical latch snap, close-mic foley, dry",
    ),
]


def mp3_to_processed_wav(mp3_bytes: bytes, out_path: str, trim_mode: str) -> float:
    with tempfile.TemporaryDirectory() as td:
        mp3_path = os.path.join(td, "in.mp3")
        raw_wav = os.path.join(td, "raw.wav")
        with open(mp3_path, "wb") as f:
            f.write(mp3_bytes)

        subprocess.run(
            [
                "ffmpeg",
                "-y",
                "-loglevel",
                "error",
                "-i",
                mp3_path,
                "-ac",
                "1",
                "-ar",
                str(SR),
                "-sample_fmt",
                "s16",
                raw_wav,
            ],
            check=True,
        )

        with wave.open(raw_wav, "rb") as w:
            frames = w.readframes(w.getnframes())
        data = np.frombuffer(frames, dtype="<i2").astype(np.float32) / 32768.0

    peak = float(np.max(np.abs(data)))
    if peak < 1e-6:
        raise RuntimeError(f"Generated silent audio for {out_path}")

    # Trim leading/trailing silence so impacts trigger immediately in Unity
    lead_thresh = peak * (0.025 if trim_mode == "impact" else 0.012)
    trail_thresh = peak * 0.006
    above_lead = np.flatnonzero(np.abs(data) >= lead_thresh)
    above_trail = np.flatnonzero(np.abs(data) >= trail_thresh)

    if len(above_lead) > 0:
        pre = int(SR * (0.005 if trim_mode == "impact" else 0.015))
        start = max(0, int(above_lead[0]) - pre)
    else:
        start = 0

    if len(above_trail) > 0:
        post = int(SR * 0.045)
        end = min(len(data), int(above_trail[-1]) + post)
    else:
        end = len(data)

    data = data[start:end].copy()

    # Tiny fade-in and tail fade-out to avoid clicks
    fi = min(int(SR * 0.002), len(data) // 4)
    fo = min(int(SR * 0.025), len(data) // 4)
    if fi > 1:
        data[:fi] *= np.linspace(0.0, 1.0, fi, dtype=np.float32)
    if fo > 1:
        data[-fo:] *= np.linspace(1.0, 0.0, fo, dtype=np.float32)

    # Peak normalize to ~-1 dBFS
    peak = float(np.max(np.abs(data)))
    data = data / peak * 0.89

    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    pcm = np.clip(data * 32767.0, -32768, 32767).astype("<i2")
    with wave.open(out_path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(pcm.tobytes())

    return len(data) / SR


def generate_clip(session: requests.Session, api_key: str, model_id: str, rel_path: str, dur: float, influence: float, trim_mode: str, prompt: str):
    payload = {
        "text": prompt,
        "model_id": model_id,
        "duration_seconds": dur,
        "prompt_influence": influence,
    }
    headers = {
        "xi-api-key": api_key,
        "Content-Type": "application/json",
    }
    r = session.post(
        f"{ENDPOINT}?output_format=mp3_44100_128",
        headers=headers,
        json=payload,
        timeout=60,
    )
    if r.status_code != 200:
        raise RuntimeError(f"HTTP {r.status_code}: {r.text[:300]}")
    out_path = os.path.join(AUDIO_ROOT, rel_path.replace("/", os.sep))
    final_dur = mp3_to_processed_wav(r.content, out_path, trim_mode)
    return final_dur


def main():
    api_key = get_api_key()
    model_id = os.environ.get("ELEVENLABS_SFX_MODEL", "eleven_text_to_sound_v2")
    only = set(sys.argv[1:])

    session = requests.Session()
    ok = 0
    failed = []
    for rel_path, dur, influence, trim_mode, prompt in CLIPS:
        if only and rel_path not in only:
            continue
        try:
            final_dur = generate_clip(session, api_key, model_id, rel_path, dur, influence, trim_mode, prompt)
            print(f"[OK] {rel_path} ({final_dur:.2f}s)", flush=True)
            ok += 1
        except Exception as e:
            print(f"[ERR] {rel_path}: {e}", flush=True)
            failed.append((rel_path, str(e)))
            # Stop immediately on auth/quota error
            msg = str(e)
            if "HTTP 401" in msg or "HTTP 402" in msg or "quota_exceeded" in msg:
                break

    print(f"DONE: {ok} succeeded, {len(failed)} failed", flush=True)
    if failed:
        sys.exit(1)


if __name__ == "__main__":
    main()
