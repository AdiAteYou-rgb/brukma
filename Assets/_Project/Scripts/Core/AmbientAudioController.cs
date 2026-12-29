using UnityEngine;

namespace RoadTrip.Core
{
    /// <summary>
    /// Manages continuous world ambience (stereo desert wind + enclosed garage room tone)
    /// and lightweight 2D UI interaction ticks (clicks/toggles).
    /// </summary>
    public sealed class AmbientAudioController : MonoBehaviour
    {
        public static AmbientAudioController Instance { get; private set; }

        [Header("Ambience Loops")]
        [SerializeField] private bool enableDesertAmbience = false;
        [SerializeField] private AudioClip desertAmbienceClip;
        [SerializeField] private AudioClip garageRoomToneClip;
        [SerializeField, Range(0f, 1f)] private float desertVolume = 0.28f;
        [SerializeField, Range(0f, 1f)] private float garageVolume = 0.26f;
        [SerializeField] private Bounds garageBounds = new Bounds(new Vector3(0f, 2f, -12f), new Vector3(9.4f, 4.5f, 10.2f));
        [SerializeField, Min(0.5f)] private float blendSpeed = 2.5f;

        [Header("UI Feedback")]
        [SerializeField] private AudioClip uiClickClip;
        [SerializeField] private AudioClip uiToggleClip;
        [SerializeField, Range(0f, 1f)] private float uiVolume = 0.35f;

        private AudioSource _desertSource;
        private AudioSource _garageSource;
        private AudioSource _uiSource;
        private AudioListener _cachedListener;
        private float _indoorBlend;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;

            _desertSource = CreateLoopSource("Ambience_Desert", desertAmbienceClip);
            _garageSource = CreateLoopSource("Ambience_Garage", garageRoomToneClip);
            _uiSource = Create2DOneShotSource("Audio_UI");

            if (enableDesertAmbience && _desertSource != null && _desertSource.clip != null)
            {
                _desertSource.volume = desertVolume;
                _desertSource.Play();
            }

            if (_garageSource != null && _garageSource.clip != null)
            {
                _garageSource.volume = 0f;
                _garageSource.Play();
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void ConfigureClips(AudioClip desert, AudioClip garage, AudioClip click, AudioClip toggle, Bounds indoorBounds)
        {
            desertAmbienceClip = desert;
            garageRoomToneClip = garage;
            uiClickClip = click;
            uiToggleClip = toggle;
            garageBounds = indoorBounds;
        }

        public void PlayUiClick()
        {
            if (_uiSource != null && uiClickClip != null)
            {
                _uiSource.pitch = Random.Range(0.96f, 1.04f);
                _uiSource.PlayOneShot(uiClickClip, uiVolume);
            }
        }

        public void PlayUiToggle()
        {
            if (_uiSource != null && uiToggleClip != null)
            {
                _uiSource.pitch = Random.Range(0.97f, 1.03f);
                _uiSource.PlayOneShot(uiToggleClip, uiVolume);
            }
        }

        private void Update()
        {
            if (_cachedListener == null)
            {
                _cachedListener = FindAnyObjectByType<AudioListener>();
            }

            float targetIndoor = 0f;
            if (_cachedListener != null)
            {
                if (garageBounds.Contains(_cachedListener.transform.position))
                {
                    targetIndoor = 1f;
                }
            }

            _indoorBlend = Mathf.MoveTowards(_indoorBlend, targetIndoor, blendSpeed * Time.deltaTime);

            if (_desertSource != null)
            {
                if (!enableDesertAmbience)
                {
                    _desertSource.volume = 0f;
                    if (_desertSource.isPlaying)
                    {
                        _desertSource.Stop();
                    }
                }
                else if (_desertSource.clip != null)
                {
                    if (!_desertSource.isPlaying)
                    {
                        _desertSource.Play();
                    }

                    _desertSource.volume = Mathf.Lerp(desertVolume, desertVolume * 0.25f, _indoorBlend);
                }
            }

            if (_garageSource != null)
            {
                _garageSource.volume = garageVolume * _indoorBlend;
            }
        }

        private AudioSource CreateLoopSource(string childName, AudioClip clip)
        {
            GameObject go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            AudioSource src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = true;
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.volume = 0f;
            src.priority = 200;
            return src;
        }

        private AudioSource Create2DOneShotSource(string childName)
        {
            GameObject go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            AudioSource src = go.AddComponent<AudioSource>();
            src.loop = false;
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.volume = 1f;
            src.priority = 128;
            return src;
        }
    }
}
