using RoadTrip.Core;
using UnityEngine;

namespace RoadTrip.Interaction
{
    /// <summary>
    /// Distance-based surface-aware footsteps and jump landing audio for the on-foot player.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class FirstPersonFootstepAudio : MonoBehaviour
    {
        [Header("Footstep Clips")]
        [SerializeField] private AudioClip[] asphaltSteps = new AudioClip[0];
        [SerializeField] private AudioClip[] dirtSteps = new AudioClip[0];
        [SerializeField] private AudioClip[] concreteSteps = new AudioClip[0];

        [Header("Cadence & Volume")]
        [SerializeField, Min(0.5f)] private float walkStepDistance = 1.65f;
        [SerializeField, Min(0.5f)] private float sprintStepDistance = 2.15f;
        [SerializeField, Min(0.5f)] private float crouchStepDistance = 1.25f;
        [SerializeField, Range(0f, 1f)] private float stepVolume = 0.42f;

        private CharacterController _cc;
        private FirstPersonController _fps;
        private AudioSource _source;
        private Vector3 _lastPos;
        private float _distanceAccum;
        private bool _wasGrounded = true;
        private float _airTime;

        private void Awake()
        {
            _cc = GetComponent<CharacterController>();
            _fps = GetComponent<FirstPersonController>();
            _lastPos = transform.position;

            GameObject child = new GameObject("Audio_Footsteps");
            child.transform.SetParent(transform, false);
            child.transform.localPosition = new Vector3(0f, 0.1f, 0f);
            _source = child.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.loop = false;
            _source.spatialBlend = 0.35f;
            _source.minDistance = 2f;
            _source.maxDistance = 18f;
        }

        public void ConfigureClips(AudioClip[] asphalt, AudioClip[] dirt, AudioClip[] concrete)
        {
            asphaltSteps = asphalt ?? new AudioClip[0];
            dirtSteps = dirt ?? new AudioClip[0];
            concreteSteps = concrete ?? new AudioClip[0];
        }

        private void Update()
        {
            if (_fps != null && _fps.IsSeated)
            {
                _distanceAccum = 0f;
                _lastPos = transform.position;
                _wasGrounded = true;
                _airTime = 0f;
                return;
            }

            Vector3 curPos = transform.position;
            Vector3 horizDelta = curPos - _lastPos;
            horizDelta.y = 0f;
            _lastPos = curPos;

            float horizDist = horizDelta.magnitude;
            // Ignore floating-origin shifts or teleports (exit vehicle).
            if (horizDist > 2.5f)
            {
                _distanceAccum = 0f;
                return;
            }

            bool grounded = _cc.isGrounded;
            if (!grounded)
            {
                _airTime += Time.deltaTime;
                _wasGrounded = false;
                return;
            }

            if (!_wasGrounded && _airTime > 0.20f)
            {
                PlayStep(volumeMult: 1.35f, pitchMult: 0.85f);
                _distanceAccum = 0f;
            }

            _wasGrounded = true;
            _airTime = 0f;

            float speed = horizDist / Mathf.Max(0.001f, Time.deltaTime);
            if (speed < 0.4f)
            {
                return;
            }

            _distanceAccum += horizDist;
            float stride = speed > 5.5f ? sprintStepDistance : (speed < 3.0f ? crouchStepDistance : walkStepDistance);
            if (_distanceAccum >= stride)
            {
                _distanceAccum -= stride;
                float volMult = speed > 5.5f ? 1.15f : (speed < 3.0f ? 0.65f : 1.0f);
                PlayStep(volMult, 1.0f);
            }
        }

        private void PlayStep(float volumeMult, float pitchMult)
        {
            AudioClip[] bank = PickSurfaceBank();
            if (bank == null || bank.Length == 0 || _source == null)
            {
                return;
            }

            AudioClip clip = bank[Random.Range(0, bank.Length)];
            if (clip != null)
            {
                _source.pitch = Random.Range(0.92f, 1.08f) * pitchMult;
                _source.PlayOneShot(clip, stepVolume * volumeMult);
            }
        }

        private AudioClip[] PickSurfaceBank()
        {
            if (Physics.Raycast(transform.position + Vector3.up * 0.4f, Vector3.down, out RaycastHit hit, 1.2f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.name.Contains("Slab") || hit.collider.name.Contains("Concrete") || hit.collider.name.Contains("Garage"))
                {
                    if (concreteSteps != null && concreteSteps.Length > 0) return concreteSteps;
                }

                if (hit.collider.TryGetComponent<RoadSurface>(out var surface))
                {
                    return surface.SurfaceType == SurfaceType.Asphalt ? asphaltSteps : dirtSteps;
                }
            }

            return asphaltSteps != null && asphaltSteps.Length > 0 ? asphaltSteps : dirtSteps;
        }
    }
}
