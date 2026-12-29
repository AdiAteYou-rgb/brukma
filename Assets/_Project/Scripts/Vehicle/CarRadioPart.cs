using UnityEngine;

namespace RoadTrip.Vehicle
{
    /// <summary>
    /// Interactive, dismountable, cross-compatible retro car radio with working Volume knob,
    /// FM/AM Tune knob, AM/FM Band button, backlit amber dial glow, and procedural radio synth audio.
    /// </summary>
    public sealed class CarRadioPart : VehiclePart
    {
        private static readonly int EmissionColorProp = Shader.PropertyToID("_EmissionColor");

        private static readonly float[] FmStations = { 89.4f, 94.5f, 102.8f };
        private static readonly string[] FmStationNames = { "Desert Wave", "GDR Retro Synth", "Highway Jazz" };

        [Header("Radio Sub-Colliders")]
        [SerializeField] private Collider volumeKnobCollider;
        [SerializeField] private Collider tuneKnobCollider;
        [SerializeField] private Collider bandButtonCollider;
        [SerializeField] private MeshRenderer dialBacklightRenderer;

        [Header("Radio State")]
        [SerializeField, Range(0, 10)] private int volumeLevel;
        [SerializeField, Range(88f, 108f)] private float frequencyMhz = 94.5f;
        [SerializeField] private bool isFmBand = true;

        private AudioSource _audioSource;
        private MaterialPropertyBlock _mpb;
        private float _sampleRate = 24000f;
        private float _phase;
        private float _melodyTime;
        private System.Random _noiseRng;

        public int VolumeLevel => volumeLevel;
        public float FrequencyMhz => frequencyMhz;
        public bool IsFmBand => isFmBand;
        public bool IsPoweredOn => volumeLevel > 0;
        public string StatusText => !IsPoweredOn
            ? "OFF"
            : $"{(isFmBand ? "FM" : "AM")} {frequencyMhz:0.0}  Vol:{volumeLevel:00}";

        private void Awake()
        {
            _noiseRng = new System.Random(GetEntityId().GetHashCode() ^ 1337);
            _mpb = new MaterialPropertyBlock();
            _sampleRate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 24000f;

            _audioSource = GetComponent<AudioSource>();
            if (_audioSource == null)
            {
                _audioSource = gameObject.AddComponent<AudioSource>();
            }

            _audioSource.playOnAwake = false;
            _audioSource.loop = true;
            _audioSource.spatialBlend = 1.0f;
            _audioSource.minDistance = 1.2f;
            _audioSource.maxDistance = 16f;
            _audioSource.volume = 0f;

            // Create a dummy silent clip so OnAudioFilterRead drives procedural synthesis smoothly.
            AudioClip silent = AudioClip.Create("RadioStream", 2048, 1, (int)_sampleRate, false);
            _audioSource.clip = silent;
            UpdateBacklight();
        }

        public void ConfigureRadio(
            string displayName,
            float massKg,
            Collider volCol,
            Collider tuneCol,
            Collider bandCol,
            MeshRenderer backlight)
        {
            ConfigurePart(VehiclePartType.Radio, displayName, massKg);
            volumeKnobCollider = volCol;
            tuneKnobCollider = tuneCol;
            bandButtonCollider = bandCol;
            dialBacklightRenderer = backlight;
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
                return $"[LMB/Scroll] Tune ({(isFmBand ? "FM" : "AM")} {frequencyMhz:0.0})  |  [F] Dismount Radio";
            }
            if (hitCol == bandButtonCollider)
            {
                return $"[LMB] Band ({(isFmBand ? "FM -> AM" : "AM -> FM")})  |  [F] Dismount Radio";
            }
            return $"[LMB] Radio On/Off ({StatusText})  |  [F] Dismount Radio";
        }

        public void InteractSubControl(Collider hitCol, int scrollDelta = 0)
        {
            if (hitCol == volumeKnobCollider)
            {
                int step = scrollDelta != 0 ? scrollDelta : 1;
                SetVolume(scrollDelta != 0 ? volumeLevel + step : (volumeLevel >= 10 ? 0 : volumeLevel + 2));
                return;
            }

            if (hitCol == tuneKnobCollider)
            {
                float step = scrollDelta != 0 ? scrollDelta * 0.2f : 0.4f;
                float next = frequencyMhz + step;
                if (next > 108f) next = 88f;
                if (next < 88f) next = 108f;
                frequencyMhz = Mathf.Round(next * 10f) * 0.1f;
                UpdateBacklight();
                return;
            }

            if (hitCol == bandButtonCollider)
            {
                isFmBand = !isFmBand;
                UpdateBacklight();
                return;
            }

            // Generic click on radio body toggles power.
            SetVolume(IsPoweredOn ? 0 : 4);
        }

        public void SetVolume(int level)
        {
            volumeLevel = Mathf.Clamp(level, 0, 10);
            if (_audioSource != null)
            {
                if (volumeLevel > 0 && !_audioSource.isPlaying && Application.isPlaying)
                {
                    _audioSource.Play();
                }
                else if (volumeLevel == 0 && _audioSource.isPlaying)
                {
                    _audioSource.Stop();
                }
                _audioSource.volume = (volumeLevel / 10f) * 0.24f;
            }
            UpdateBacklight();
        }

        public override string GetSpecsSummary()
        {
            if (!IsPoweredOn) return "Radio OFF | [F] Dismount";
            float lockStrength = GetStationLock(out string stationName);
            return lockStrength > 0.35f ? $"{StatusText} — {stationName}" : $"{StatusText} — Static";
        }

        private float GetStationLock(out string stationName)
        {
            stationName = "Static";
            if (!isFmBand)
            {
                return 0f;
            }

            float best = 0f;
            for (int i = 0; i < FmStations.Length; i++)
            {
                float diff = Mathf.Abs(frequencyMhz - FmStations[i]);
                float strength = Mathf.Clamp01(1f - diff / 0.65f);
                if (strength > best)
                {
                    best = strength;
                    stationName = FmStationNames[i];
                }
            }
            return best;
        }

        private void UpdateBacklight()
        {
            if (dialBacklightRenderer == null) return;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            Color em = IsPoweredOn
                ? (isFmBand ? new Color(1.0f, 0.72f, 0.22f) * 1.9f : new Color(0.95f, 0.50f, 0.16f) * 1.2f)
                : Color.black;
            dialBacklightRenderer.GetPropertyBlock(_mpb);
            _mpb.SetColor(EmissionColorProp, em);
            dialBacklightRenderer.SetPropertyBlock(_mpb);
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            if (volumeLevel <= 0 || _noiseRng == null)
            {
                return;
            }

            float lockStrength = GetStationLock(out string _);
            int stationIdx = 0;
            float minDiff = 999f;
            for (int i = 0; i < FmStations.Length; i++)
            {
                float d = Mathf.Abs(frequencyMhz - FmStations[i]);
                if (d < minDiff) { minDiff = d; stationIdx = i; }
            }

            float invRate = 1f / _sampleRate;
            float[] notes0 = { 220f, 261.6f, 293.7f, 329.6f, 293.7f, 261.6f };
            float[] notes1 = { 196f, 246.9f, 293.7f, 392f, 329.6f, 246.9f };
            float[] notes2 = { 174.6f, 220f, 261.6f, 311.1f, 261.6f, 220f };
            float[] activeNotes = stationIdx == 0 ? notes0 : (stationIdx == 1 ? notes1 : notes2);

            for (int i = 0; i < data.Length; i += channels)
            {
                _melodyTime += invRate;
                int step = ((int)(_melodyTime * (stationIdx == 1 ? 3.2f : 2.0f))) % activeNotes.Length;
                float freq = activeNotes[step];
                _phase += freq * invRate;
                if (_phase > 1f) _phase -= 1f;

                float music = Mathf.Sin(_phase * Mathf.PI * 2f) * 0.45f + Mathf.Sin(_phase * Mathf.PI * 4f) * 0.15f;
                float noise = (float)(_noiseRng.NextDouble() * 2.0 - 1.0) * (isFmBand ? 0.30f : 0.42f);
                float sample = Mathf.Lerp(noise, music, lockStrength * lockStrength);

                for (int c = 0; c < channels; c++)
                {
                    data[i + c] = sample;
                }
            }
        }
    }
}
