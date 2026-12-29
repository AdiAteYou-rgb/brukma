using UnityEngine;

namespace RoadTrip.Vehicle
{
    /// <summary>
    /// Controls a vehicle's 3-state lighting system (Off / Short / Long) across all mounted
    /// HeadlightPart slots plus rear taillight emissive glow.
    /// </summary>
    public sealed class VehicleLightingController : MonoBehaviour
    {
        private static readonly int EmissionColorProp = Shader.PropertyToID("_EmissionColor");

        [Header("Slots & Renderers")]
        [SerializeField] private VehiclePartSlot[] headlightSlots = new VehiclePartSlot[0];
        [SerializeField] private MeshRenderer[] taillightRenderers = new MeshRenderer[0];
        [SerializeField] private AudioClip switchClickClip;

        [Header("State")]
        [SerializeField] private HeadlightBeamMode currentMode = HeadlightBeamMode.Off;

        private AudioSource _audioSource;
        private MaterialPropertyBlock _mpb;
        private bool _subscribed;

        public HeadlightBeamMode CurrentMode => currentMode;
        public VehiclePartSlot[] HeadlightSlots => headlightSlots;

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            _audioSource = GetComponent<AudioSource>();
            SubscribeSlots();
            ApplyModeToAll(currentMode);
        }

        private void OnDestroy()
        {
            UnsubscribeSlots();
        }

        public void Configure(
            VehiclePartSlot[] slots,
            MeshRenderer[] taillights = null,
            AudioClip clickClip = null)
        {
            UnsubscribeSlots();
            headlightSlots = slots ?? new VehiclePartSlot[0];
            taillightRenderers = taillights ?? new MeshRenderer[0];
            switchClickClip = clickClip;
            SubscribeSlots();
            ApplyModeToAll(currentMode);
        }

        public void ConfigureAudio(AudioClip clickClip)
        {
            switchClickClip = clickClip;
        }

        public void CycleHeadlights()
        {
            HeadlightBeamMode next = currentMode switch
            {
                HeadlightBeamMode.Off => HeadlightBeamMode.Short,
                HeadlightBeamMode.Short => HeadlightBeamMode.Long,
                _ => HeadlightBeamMode.Off
            };
            SetHeadlightMode(next);
        }

        public void SetHeadlightMode(HeadlightBeamMode mode)
        {
            bool changed = currentMode != mode;
            currentMode = mode;
            ApplyModeToAll(mode);

            if (changed && switchClickClip != null && Application.isPlaying)
            {
                if (_audioSource == null)
                {
                    _audioSource = gameObject.AddComponent<AudioSource>();
                    _audioSource.playOnAwake = false;
                    _audioSource.spatialBlend = 0.85f;
                    _audioSource.minDistance = 1f;
                    _audioSource.maxDistance = 12f;
                }
                _audioSource.pitch = mode == HeadlightBeamMode.Off ? 0.92f : (mode == HeadlightBeamMode.Short ? 1.0f : 1.08f);
                _audioSource.PlayOneShot(switchClickClip, 0.65f);
            }
        }

        private void ApplyModeToAll(HeadlightBeamMode mode)
        {
            if (headlightSlots != null)
            {
                for (int i = 0; i < headlightSlots.Length; i++)
                {
                    VehiclePartSlot slot = headlightSlots[i];
                    if (slot != null && slot.MountedPart is HeadlightPart hl)
                    {
                        hl.ApplyBeamMode(mode);
                    }
                }
            }

            if (taillightRenderers != null && taillightRenderers.Length > 0)
            {
                if (_mpb == null) _mpb = new MaterialPropertyBlock();
                Color em = mode == HeadlightBeamMode.Off
                    ? Color.black
                    : (mode == HeadlightBeamMode.Short ? new Color(0.9f, 0.08f, 0.06f) : new Color(1.4f, 0.12f, 0.08f));
                for (int i = 0; i < taillightRenderers.Length; i++)
                {
                    MeshRenderer mr = taillightRenderers[i];
                    if (mr == null) continue;
                    mr.GetPropertyBlock(_mpb);
                    _mpb.SetColor(EmissionColorProp, em);
                    mr.SetPropertyBlock(_mpb);
                }
            }
        }

        private void SubscribeSlots()
        {
            if (_subscribed || headlightSlots == null) return;
            _subscribed = true;
            for (int i = 0; i < headlightSlots.Length; i++)
            {
                if (headlightSlots[i] != null)
                {
                    headlightSlots[i].PartMounted += HandleHeadlightMounted;
                }
            }
        }

        private void UnsubscribeSlots()
        {
            if (!_subscribed || headlightSlots == null) return;
            _subscribed = false;
            for (int i = 0; i < headlightSlots.Length; i++)
            {
                if (headlightSlots[i] != null)
                {
                    headlightSlots[i].PartMounted -= HandleHeadlightMounted;
                }
            }
        }

        private void HandleHeadlightMounted(VehiclePartSlot slot, VehiclePart part)
        {
            if (part is HeadlightPart hl)
            {
                hl.ApplyBeamMode(currentMode);
            }
        }
    }
}
