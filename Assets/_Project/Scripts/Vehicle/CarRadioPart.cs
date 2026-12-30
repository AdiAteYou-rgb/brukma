using System.Collections.Generic;
using UnityEngine;

namespace RoadTrip.Vehicle
{
    /// <summary>
    /// Interactive, dismountable, cross-compatible retro car radio with:
    /// - Multi-station FM/AM tuning via RadioStationDatabase (ordered AudioClip playlists + procedural fallbacks)
    /// - 3D spatial dual-AudioSource mixing (music + analog static crossfade + detune low-pass filter)
    /// - Physically rotating Volume &amp; Tune knobs, pushable Band button, sliding frequency needle, and amber dial glow
    /// </summary>
    public sealed class CarRadioPart : VehiclePart
    {
        private static readonly int EmissionColorProp = Shader.PropertyToID("_EmissionColor");

        private const float FreqMin = 88.0f;
        private const float FreqMax = 108.0f;
        private const float LockBandwidthMhz = 0.65f;

        // Shared procedural loops so every radio instance avoids duplicate allocations.
        private static AudioClip s_staticLoop;
        private static AudioClip[] s_synthLoops;

        [Header("Radio Sub-Colliders & Visuals")]
        [SerializeField] private Collider volumeKnobCollider;
        [SerializeField] private Collider tuneKnobCollider;
        [SerializeField] private Collider bandButtonCollider;
        [SerializeField] private MeshRenderer dialBacklightRenderer;
        [SerializeField] private Transform volumeKnobVisual;
        [SerializeField] private Transform tuneKnobVisual;
        [SerializeField] private Transform bandButtonVisual;
        [SerializeField] private Transform dialNeedleVisual;
        [SerializeField] private float needleMinX = -0.040f;
        [SerializeField] private float needleMaxX = 0.040f;

        [Header("Stations")]
        [SerializeField] private RadioStationDatabase stationDatabase;

        [Header("Radio State")]
        [SerializeField, Range(0, 10)] private int volumeLevel;
        [SerializeField, Range(FreqMin, FreqMax)] private float frequencyMhz = 94.5f;
        [SerializeField] private bool isFmBand = true;

        private AudioSource _musicSource;
        private AudioSource _staticSource;
        private AudioLowPassFilter _musicLowPass;
        private MaterialPropertyBlock _mpb;

        // Per-station playback memory (so tuning away and back resumes seamlessly like a real radio).
        private readonly Dictionary<int, int> _stationTrackIndex = new Dictionary<int, int>();
        private readonly Dictionary<int, float> _stationTrackTime = new Dictionary<int, float>();
        private int _activeStationIdx = -1;
        private int _activeTrackIdx;
        private bool _hasAdvancingPlaylist;

        // Smoothed physical control animations.
        private float _curVolAngle = 135f;
        private float _curTuneAngle;
        private float _curNeedleX;
        private Vector3 _bandBtnBaseLocalPos;
        private bool _hasBandBtnBasePos;

        public int VolumeLevel => volumeLevel;
        public float FrequencyMhz => frequencyMhz;
        public bool IsFmBand => isFmBand;
        public bool IsPoweredOn => IsMounted && volumeLevel > 0;
        public string StatusText => !IsPoweredOn
            ? "OFF"
            : $"{(isFmBand ? "FM" : "AM")} {frequencyMhz:0.0}  Vol:{volumeLevel:00}";

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            EnsureSharedProceduralClips();
            EnsureAudioEmitters();

            if (bandButtonVisual != null && !_hasBandBtnBasePos)
            {
                _bandBtnBaseLocalPos = bandButtonVisual.localPosition;
                _hasBandBtnBasePos = true;
            }

            _curVolAngle = GetTargetVolumeAngle();
            _curTuneAngle = GetTargetTuneAngle();
            _curNeedleX = GetTargetNeedleX();
            ApplyVisualsImmediate();
            UpdateBacklight();
        }

        private void OnDisable()
        {
            SaveCurrentStationProgress();
            if (_musicSource != null && _musicSource.isPlaying) _musicSource.Pause();
            if (_staticSource != null && _staticSource.isPlaying) _staticSource.Pause();
        }

        private void Update()
        {
            // Smoothly animate physical knobs, band push button, and frequency needle even when powered off.
            float dt = Time.deltaTime;
            float lerpT = 1f - Mathf.Exp(-14f * dt);

            if (volumeKnobVisual != null)
            {
                _curVolAngle = Mathf.Lerp(_curVolAngle, GetTargetVolumeAngle(), lerpT);
                volumeKnobVisual.localRotation = Quaternion.Euler(0f, 0f, _curVolAngle);
            }
            if (tuneKnobVisual != null)
            {
                _curTuneAngle = Mathf.Lerp(_curTuneAngle, GetTargetTuneAngle(), lerpT);
                tuneKnobVisual.localRotation = Quaternion.Euler(0f, 0f, _curTuneAngle);
            }
            if (dialNeedleVisual != null)
            {
                _curNeedleX = Mathf.Lerp(_curNeedleX, GetTargetNeedleX(), lerpT);
                Vector3 p = dialNeedleVisual.localPosition;
                p.x = _curNeedleX;
                dialNeedleVisual.localPosition = p;
            }
            if (bandButtonVisual != null && _hasBandBtnBasePos)
            {
                Vector3 target = _bandBtnBaseLocalPos + (isFmBand ? Vector3.zero : new Vector3(0f, 0f, 0.004f));
                bandButtonVisual.localPosition = Vector3.Lerp(bandButtonVisual.localPosition, target, lerpT);
            }

            if (!Application.isPlaying || _musicSource == null || _staticSource == null)
            {
                return;
            }

            if (!IsPoweredOn)
            {
                if (_musicSource.isPlaying) _musicSource.Pause();
                if (_staticSource.isPlaying) _staticSource.Pause();
                return;
            }

            // Ensure analog static loop is running whenever radio is powered on.
            if (!_staticSource.isPlaying && _staticSource.clip != null)
            {
                _staticSource.Play();
            }

            float lockStrength = FindBestStation(out int bestIdx, out RadioStationEntry bestStation);
            if (bestIdx != _activeStationIdx)
            {
                SwitchActiveStation(bestIdx, bestStation);
            }
            else if (bestStation != null && _hasAdvancingPlaylist && bestStation.playlistClips != null && bestStation.playlistClips.Length > 0)
            {
                // Auto-advance sequentially to the next track when current track finishes (e.g., Podcast -> 01 -> 02 -> ... -> 11 -> Podcast).
                if (_musicSource.clip != null && !_musicSource.isPlaying)
                {
                    AdvancePlaylistTrack(bestIdx, bestStation);
                }
            }

            float master = (volumeLevel / 10f) * 0.85f;
            float musicGain = master * (lockStrength * lockStrength);
            float staticGain = master * Mathf.Lerp(0.32f, 0.012f, lockStrength);

            _musicSource.volume = bestStation != null ? musicGain : 0f;
            _staticSource.volume = staticGain;

            if (_musicLowPass != null)
            {
                _musicLowPass.cutoffFrequency = Mathf.Lerp(2400f, 11500f, lockStrength);
            }
        }

        public void ConfigureRadio(
            string displayName,
            float massKg,
            Collider volCol,
            Collider tuneCol,
            Collider bandCol,
            MeshRenderer backlight,
            Transform volVisual = null,
            Transform tuneVisual = null,
            Transform bandVisual = null,
            Transform needleVisual = null,
            RadioStationDatabase db = null)
        {
            ConfigurePart(VehiclePartType.Radio, displayName, massKg);
            volumeKnobCollider = volCol;
            tuneKnobCollider = tuneCol;
            bandButtonCollider = bandCol;
            dialBacklightRenderer = backlight;
            if (volVisual != null) volumeKnobVisual = volVisual;
            if (tuneVisual != null) tuneKnobVisual = tuneVisual;
            if (bandVisual != null)
            {
                bandButtonVisual = bandVisual;
                _bandBtnBaseLocalPos = bandVisual.localPosition;
                _hasBandBtnBasePos = true;
            }
            if (needleVisual != null) dialNeedleVisual = needleVisual;
            if (db != null) stationDatabase = db;
            UpdateBacklight();
        }

        public void ConfigureRadioVisualsAndStations(
            Transform volVisual,
            Transform tuneVisual,
            Transform bandVisual,
            Transform needleVisual,
            RadioStationDatabase db,
            float minX = -0.040f,
            float maxX = 0.040f)
        {
            volumeKnobVisual = volVisual;
            tuneKnobVisual = tuneVisual;
            bandButtonVisual = bandVisual;
            if (bandVisual != null)
            {
                _bandBtnBaseLocalPos = bandVisual.localPosition;
                _hasBandBtnBasePos = true;
            }
            dialNeedleVisual = needleVisual;
            needleMinX = minX;
            needleMaxX = maxX;
            stationDatabase = db;
            UpdateBacklight();
        }

        public bool IsSubControlCollider(Collider col)
        {
            return col != null && (col == volumeKnobCollider || col == tuneKnobCollider || col == bandButtonCollider);
        }

        public string GetHoverPrompt(Collider hitCol)
        {
            if (hitCol == volumeKnobCollider)
            {
                return $"[LMB/Scroll] Volume ({volumeLevel:00})  |  [F] Dismount Radio";
            }
            if (hitCol == tuneKnobCollider)
            {
                return $"[LMB] Next Station / [Scroll] Fine Tune ({(isFmBand ? "FM" : "AM")} {frequencyMhz:0.0})  |  [F] Dismount";
            }
            if (hitCol == bandButtonCollider)
            {
                return $"[LMB] Band ({(isFmBand ? "FM -> AM" : "AM -> FM")})  |  [F] Dismount Radio";
            }
            return $"[LMB] Radio On/Off ({StatusText})  |  [F] Dismount Radio";
        }

        public void InteractSubControl(Collider hitCol, int scrollDelta = 0)
        {
            if (!IsMounted)
            {
                return;
            }

            if (hitCol == volumeKnobCollider)
            {
                int step = scrollDelta != 0 ? scrollDelta : 2;
                int next = scrollDelta != 0 ? volumeLevel + step : (volumeLevel >= 10 ? 0 : volumeLevel + 2);
                SetVolume(next);
                return;
            }

            if (hitCol == tuneKnobCollider)
            {
                if (scrollDelta != 0)
                {
                    float next = frequencyMhz + scrollDelta * 0.2f;
                    if (next > FreqMax) next = FreqMin;
                    if (next < FreqMin) next = FreqMax;
                    frequencyMhz = Mathf.Round(next * 10f) * 0.1f;
                }
                else
                {
                    SnapToNextStationOnBand();
                }
                UpdateBacklight();
                return;
            }

            if (hitCol == bandButtonCollider)
            {
                SaveCurrentStationProgress();
                isFmBand = !isFmBand;
                SnapToNearestStationOnBand();
                _activeStationIdx = -1;
                UpdateBacklight();
                return;
            }

            // Generic click on radio body toggles power (defaults to Vol 7 on FM 94.5).
            SetVolume(IsPoweredOn ? 0 : 7);
        }

        public void SetVolume(int level)
        {
            volumeLevel = Mathf.Clamp(level, 0, 10);
            if (_staticSource != null && Application.isPlaying)
            {
                if (IsMounted && volumeLevel > 0 && !_staticSource.isPlaying && _staticSource.clip != null)
                {
                    _staticSource.Play();
                }
                else if (!IsMounted || volumeLevel == 0)
                {
                    SaveCurrentStationProgress();
                    if (_musicSource != null && _musicSource.isPlaying) _musicSource.Pause();
                    if (_staticSource.isPlaying) _staticSource.Pause();
                }
            }
            UpdateBacklight();
        }

        internal override void OnAttachedToSlot(VehiclePartSlot slot)
        {
            UpdateBacklight();
        }

        internal override void OnDetachedFromSlot(VehiclePartSlot oldSlot)
        {
            SaveCurrentStationProgress();
            if (_musicSource != null && _musicSource.isPlaying) _musicSource.Pause();
            if (_staticSource != null && _staticSource.isPlaying) _staticSource.Pause();
            UpdateBacklight();
        }

        public override string GetSpecsSummary()
        {
            if (!IsMounted) return "Unplugged — Mount in a car Radio Bay to play";
            if (!IsPoweredOn) return "Radio OFF | [F] Dismount";
            float lockStrength = FindBestStation(out int idx, out RadioStationEntry station);
            if (station == null || lockStrength <= 0.35f)
            {
                return $"{StatusText} — Static";
            }

            string track = GetCurrentTrackTitle(idx, station);
            return string.IsNullOrEmpty(track)
                ? $"{StatusText} — {station.stationName}"
                : $"{StatusText} — {station.stationName} · {track}";
        }

        private string GetCurrentTrackTitle(int stationIdx, RadioStationEntry station)
        {
            if (station == null || station.trackTitles == null || station.trackTitles.Length == 0)
            {
                return string.Empty;
            }
            int ti = stationIdx == _activeStationIdx ? _activeTrackIdx : (_stationTrackIndex.TryGetValue(stationIdx, out int saved) ? saved : 0);
            if (ti < 0 || ti >= station.trackTitles.Length) return string.Empty;
            return station.trackTitles[ti];
        }

        private void EnsureAudioEmitters()
        {
            Transform musicChild = transform.Find("MusicEmitter");
            if (musicChild == null)
            {
                GameObject mg = new GameObject("MusicEmitter");
                mg.transform.SetParent(transform, false);
                musicChild = mg.transform;
            }
            _musicSource = musicChild.GetComponent<AudioSource>();
            if (_musicSource == null) _musicSource = musicChild.gameObject.AddComponent<AudioSource>();
            ConfigureSpatialSource(_musicSource, loop: false);
            _musicLowPass = musicChild.GetComponent<AudioLowPassFilter>();
            if (_musicLowPass == null) _musicLowPass = musicChild.gameObject.AddComponent<AudioLowPassFilter>();
            _musicLowPass.cutoffFrequency = 11500f;

            Transform staticChild = transform.Find("StaticEmitter");
            if (staticChild == null)
            {
                GameObject sg = new GameObject("StaticEmitter");
                sg.transform.SetParent(transform, false);
                staticChild = sg.transform;
            }
            _staticSource = staticChild.GetComponent<AudioSource>();
            if (_staticSource == null) _staticSource = staticChild.gameObject.AddComponent<AudioSource>();
            ConfigureSpatialSource(_staticSource, loop: true);
            _staticSource.clip = s_staticLoop;
        }

        private static void ConfigureSpatialSource(AudioSource src, bool loop)
        {
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = 1.0f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = 1.6f;
            src.maxDistance = 22.0f;
            src.dopplerLevel = 0.2f;
            src.volume = 0f;
        }

        private float FindBestStation(out int bestIdx, out RadioStationEntry bestStation)
        {
            bestIdx = -1;
            bestStation = null;
            if (stationDatabase == null || stationDatabase.Stations == null || stationDatabase.Stations.Length == 0)
            {
                return 0f;
            }

            float best = 0f;
            var list = stationDatabase.Stations;
            for (int i = 0; i < list.Length; i++)
            {
                RadioStationEntry entry = list[i];
                if (entry == null || entry.isFm != isFmBand) continue;
                float diff = Mathf.Abs(frequencyMhz - entry.frequencyMhz);
                float strength = Mathf.Clamp01(1f - diff / LockBandwidthMhz);
                if (strength > best)
                {
                    best = strength;
                    bestIdx = i;
                    bestStation = entry;
                }
            }
            return best;
        }

        private void SnapToNextStationOnBand()
        {
            if (stationDatabase == null || stationDatabase.Stations == null) return;
            var list = stationDatabase.Stations;
            float nextFreq = -1f;
            float minFreq = 999f;
            for (int i = 0; i < list.Length; i++)
            {
                var e = list[i];
                if (e == null || e.isFm != isFmBand) continue;
                if (e.frequencyMhz < minFreq) minFreq = e.frequencyMhz;
                if (e.frequencyMhz > frequencyMhz + 0.15f && (nextFreq < 0f || e.frequencyMhz < nextFreq))
                {
                    nextFreq = e.frequencyMhz;
                }
            }
            if (nextFreq > 0f) frequencyMhz = nextFreq;
            else if (minFreq < 900f) frequencyMhz = minFreq;
        }

        private void SnapToNearestStationOnBand()
        {
            if (stationDatabase == null || stationDatabase.Stations == null) return;
            var list = stationDatabase.Stations;
            float bestDiff = 999f;
            float bestFreq = frequencyMhz;
            for (int i = 0; i < list.Length; i++)
            {
                var e = list[i];
                if (e == null || e.isFm != isFmBand) continue;
                float d = Mathf.Abs(e.frequencyMhz - frequencyMhz);
                if (d < bestDiff)
                {
                    bestDiff = d;
                    bestFreq = e.frequencyMhz;
                }
            }
            frequencyMhz = bestFreq;
        }

        private void SaveCurrentStationProgress()
        {
            if (_activeStationIdx < 0 || _musicSource == null) return;
            _stationTrackIndex[_activeStationIdx] = _activeTrackIdx;
            if (_musicSource.clip != null && _musicSource.clip.length > 0.1f)
            {
                _stationTrackTime[_activeStationIdx] = Mathf.Clamp(_musicSource.time, 0f, _musicSource.clip.length - 0.05f);
            }
        }

        private void SwitchActiveStation(int newIdx, RadioStationEntry station)
        {
            SaveCurrentStationProgress();
            _activeStationIdx = newIdx;
            _hasAdvancingPlaylist = false;

            if (station == null)
            {
                _musicSource.Stop();
                _musicSource.clip = null;
                return;
            }

            if (station.playlistClips != null && station.playlistClips.Length > 0)
            {
                int trackIdx = 0;
                float startTime = 0f;
                if (_stationTrackIndex.TryGetValue(newIdx, out int savedTrack))
                {
                    trackIdx = Mathf.Clamp(savedTrack, 0, station.playlistClips.Length - 1);
                    if (_stationTrackTime.TryGetValue(newIdx, out float savedTime)) startTime = savedTime;
                }
                else if (station.playFromStartOnFirstTune)
                {
                    trackIdx = 0;
                    startTime = 0f;
                }

                PlayPlaylistClip(station, trackIdx, startTime);
                _hasAdvancingPlaylist = true;
                return;
            }

            // Procedural fallback loop for non-MP3 stations.
            int preset = Mathf.Clamp(station.fallbackSynthPreset, 0, s_synthLoops.Length - 1);
            _activeTrackIdx = 0;
            _musicSource.loop = true;
            _musicSource.clip = s_synthLoops[preset];
            _musicSource.time = 0f;
            _musicSource.Play();
        }

        private void PlayPlaylistClip(RadioStationEntry station, int trackIdx, float startTime)
        {
            _activeTrackIdx = trackIdx;
            AudioClip clip = station.playlistClips[trackIdx];
            if (clip == null) return;
            _musicSource.loop = false;
            _musicSource.clip = clip;
            _musicSource.time = Mathf.Clamp(startTime, 0f, Mathf.Max(0f, clip.length - 0.05f));
            _musicSource.Play();
        }

        private void AdvancePlaylistTrack(int stationIdx, RadioStationEntry station)
        {
            if (station.playlistClips == null || station.playlistClips.Length == 0) return;
            int nextIdx = (_activeTrackIdx + 1) % station.playlistClips.Length;
            _stationTrackIndex[stationIdx] = nextIdx;
            _stationTrackTime[stationIdx] = 0f;
            PlayPlaylistClip(station, nextIdx, 0f);
        }

        private float GetTargetVolumeAngle()
        {
            // Clockwise from driver POV (-Z looking toward +Z) is decreasing local Z angle: +135° (OFF) -> -135° (MAX).
            return Mathf.Lerp(135f, -135f, volumeLevel / 10f);
        }

        private float GetTargetTuneAngle()
        {
            float t = Mathf.InverseLerp(FreqMin, FreqMax, frequencyMhz);
            return -t * 1080f; // 3 full turns across the band.
        }

        private float GetTargetNeedleX()
        {
            float t = Mathf.InverseLerp(FreqMin, FreqMax, frequencyMhz);
            return Mathf.Lerp(needleMinX, needleMaxX, t);
        }

        private void ApplyVisualsImmediate()
        {
            if (volumeKnobVisual != null) volumeKnobVisual.localRotation = Quaternion.Euler(0f, 0f, _curVolAngle);
            if (tuneKnobVisual != null) tuneKnobVisual.localRotation = Quaternion.Euler(0f, 0f, _curTuneAngle);
            if (dialNeedleVisual != null)
            {
                Vector3 p = dialNeedleVisual.localPosition;
                p.x = _curNeedleX;
                dialNeedleVisual.localPosition = p;
            }
            if (bandButtonVisual != null && _hasBandBtnBasePos)
            {
                bandButtonVisual.localPosition = _bandBtnBaseLocalPos + (isFmBand ? Vector3.zero : new Vector3(0f, 0f, 0.004f));
            }
        }

        private void UpdateBacklight()
        {
            if (dialBacklightRenderer == null) return;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            Color em = IsPoweredOn
                ? (isFmBand ? new Color(1.0f, 0.72f, 0.22f) * 2.0f : new Color(0.95f, 0.50f, 0.16f) * 1.3f)
                : Color.black;
            dialBacklightRenderer.GetPropertyBlock(_mpb);
            _mpb.SetColor(EmissionColorProp, em);
            dialBacklightRenderer.SetPropertyBlock(_mpb);
        }

        private static void EnsureSharedProceduralClips()
        {
            if (s_staticLoop == null)
            {
                const int sr = 22050;
                const int len = sr * 4;
                float[] data = new float[len];
                var rng = new System.Random(1972);
                float lp = 0f;
                for (int i = 0; i < len; i++)
                {
                    float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                    lp = lp * 0.72f + white * 0.28f; // warm band-shaped analog hiss
                    data[i] = lp * 0.65f;
                }
                s_staticLoop = AudioClip.Create("RadioStaticLoop", len, 1, sr, false);
                s_staticLoop.SetData(data, 0);
            }

            if (s_synthLoops == null)
            {
                s_synthLoops = new AudioClip[3];
                s_synthLoops[0] = CreateSynthLoop("RadioSynth_DesertWave", new[] { 220f, 261.6f, 293.7f, 329.6f, 293.7f, 261.6f }, 2.0f, 0.18f);
                s_synthLoops[1] = CreateSynthLoop("RadioSynth_HighwayJazz", new[] { 174.6f, 220f, 261.6f, 311.1f, 261.6f, 220f }, 1.6f, 0.16f);
                s_synthLoops[2] = CreateSynthLoop("RadioSynth_AMWeather", new[] { 196f, 196f, 246.9f, 220f, 196f, 164.8f }, 1.1f, 0.14f);
            }
        }

        private static AudioClip CreateSynthLoop(string name, float[] notes, float notesPerSec, float amp)
        {
            const int sr = 22050;
            float dur = notes.Length / notesPerSec;
            int len = Mathf.Max(1024, Mathf.RoundToInt(dur * sr));
            float[] data = new float[len];
            float phase = 0f;
            float invSr = 1f / sr;
            for (int i = 0; i < len; i++)
            {
                float t = i * invSr;
                int step = Mathf.FloorToInt(t * notesPerSec) % notes.Length;
                float stepFrac = (t * notesPerSec) - Mathf.Floor(t * notesPerSec);
                float env = Mathf.Sin(Mathf.Clamp01(stepFrac) * Mathf.PI);
                phase += notes[step] * invSr;
                if (phase > 1f) phase -= 1f;
                float s = (Mathf.Sin(phase * Mathf.PI * 2f) * 0.7f + Mathf.Sin(phase * Mathf.PI * 4f) * 0.25f) * env;
                data[i] = s * amp;
            }
            AudioClip clip = AudioClip.Create(name, len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
