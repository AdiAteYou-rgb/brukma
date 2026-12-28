using UnityEngine;

namespace RoadTrip.Interaction
{
    public enum PropSoundMaterial
    {
        Jerrycan,
        Crate,
        Engine,
        Tire,
        MetalSmall,
        MetalHeavy,
        Plastic,
        Glass,
        Cap
    }

    /// <summary>
    /// Velocity-scaled physical drop, bounce, slide, and pickup foley for GrabbableProp items.
    /// </summary>
    [RequireComponent(typeof(GrabbableProp))]
    public sealed class PropImpactAudio : MonoBehaviour
    {
        [Header("Material Profile")]
        [SerializeField] private PropSoundMaterial material = PropSoundMaterial.MetalSmall;

        [Header("Clips")]
        [SerializeField] private AudioClip pickupClip;
        [SerializeField] private AudioClip[] impactClips = new AudioClip[0];
        [SerializeField] private AudioClip scrapeClip;

        [Header("Tuning")]
        [SerializeField, Min(0.1f)] private float minImpactSpeed = 0.55f;
        [SerializeField, Min(1f)] private float fullVolumeSpeed = 7.0f;
        [SerializeField, Range(0f, 1f)] private float volumeScale = 0.85f;
        [SerializeField, Min(0.05f)] private float impactCooldown = 0.14f;
        [SerializeField] private Vector2 pitchRange = new Vector2(0.92f, 1.08f);

        private AudioSource _source;
        private float _spawnGraceTime;
        private float _lastImpactTime = -10f;
        private float _lastScrapeTime = -10f;

        public PropSoundMaterial Material => material;

        private void Awake()
        {
            _spawnGraceTime = Time.time + 0.65f;
            EnsureSource();
        }

        public void Configure(
            PropSoundMaterial mat,
            AudioClip pickup,
            AudioClip[] impacts,
            AudioClip scrape = null,
            float volScale = 0.85f)
        {
            material = mat;
            pickupClip = pickup;
            impactClips = impacts ?? new AudioClip[0];
            scrapeClip = scrape;
            volumeScale = Mathf.Clamp01(volScale);
        }

        public void PlayPickup()
        {
            if (pickupClip == null)
            {
                return;
            }

            EnsureSource();
            _source.pitch = Random.Range(0.94f, 1.08f);
            _source.PlayOneShot(pickupClip, 0.55f * volumeScale);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (Time.time < _spawnGraceTime || Time.time - _lastImpactTime < impactCooldown)
            {
                return;
            }

            if (impactClips == null || impactClips.Length == 0)
            {
                return;
            }

            float speed = collision.relativeVelocity.magnitude;
            if (speed < minImpactSpeed)
            {
                return;
            }

            _lastImpactTime = Time.time;
            float t = Mathf.Clamp01(Mathf.InverseLerp(minImpactSpeed, fullVolumeSpeed, speed));
            float vol = Mathf.Lerp(0.18f, 1.0f, t) * volumeScale;

            EnsureSource();
            AudioClip clip = impactClips[Random.Range(0, impactClips.Length)];
            if (clip != null)
            {
                _source.pitch = Random.Range(pitchRange.x, pitchRange.y);
                _source.PlayOneShot(clip, vol);
            }
        }

        private void OnCollisionStay(Collision collision)
        {
            if (Time.time < _spawnGraceTime || scrapeClip == null || Time.time - _lastScrapeTime < 0.28f)
            {
                return;
            }

            float speed = collision.relativeVelocity.magnitude;
            if (speed < 1.1f)
            {
                return;
            }

            _lastScrapeTime = Time.time;
            float vol = Mathf.Clamp01(Mathf.InverseLerp(1.1f, 5.0f, speed)) * 0.35f * volumeScale;
            EnsureSource();
            _source.pitch = Random.Range(0.90f, 1.10f);
            _source.PlayOneShot(scrapeClip, vol);
        }

        private void EnsureSource()
        {
            if (_source != null)
            {
                return;
            }

            _source = GetComponent<AudioSource>();
            if (_source == null)
            {
                _source = gameObject.AddComponent<AudioSource>();
            }

            _source.playOnAwake = false;
            _source.loop = false;
            _source.spatialBlend = 1.0f;
            _source.rolloffMode = AudioRolloffMode.Logarithmic;
            _source.minDistance = 1.5f;
            _source.maxDistance = 32f;
            _source.dopplerLevel = 0.05f;
        }
    }
}
