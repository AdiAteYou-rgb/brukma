using UnityEngine;

namespace RoadTrip.Vehicle
{
    /// <summary>
    /// Controls a vehicle's 3-state lighting system (Off / Short / Long) across all mounted
    /// HeadlightPart slots, replaceable TaillightPart slots (with brake glow), plus legacy
    /// static taillight emissive renderers.
    /// </summary>
    public sealed class VehicleLightingController : MonoBehaviour
    {
        private static readonly int EmissionColorProp = Shader.PropertyToID("_EmissionColor");

        [Header("Slots & Renderers")]
        [SerializeField] private VehiclePartSlot[] headlightSlots = new VehiclePartSlot[0];
        [SerializeField] private VehiclePartSlot[] taillightSlots = new VehiclePartSlot[0];
        [SerializeField] private MeshRenderer[] taillightRenderers = new MeshRenderer[0];
        [SerializeField] private AudioClip switchClickClip;

        [Header("State")]
        [SerializeField] private HeadlightBeamMode currentMode = HeadlightBeamMode.Off;

        private AudioSource _audioSource;
        private MaterialPropertyBlock _mpb;
        private bool _subscribed;
        private bool _isBraking;

        public HeadlightBeamMode CurrentMode => currentMode;
        public bool IsBraking => _isBraking;
        public VehiclePartSlot[] HeadlightSlots => headlightSlots;
        public VehiclePartSlot[] TaillightSlots => taillightSlots;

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
            AudioClip clickClip = null,
            VehiclePartSlot[] tailSlots = null)
        {
            UnsubscribeSlots();
            headlightSlots = slots ?? new VehiclePartSlot[0];
            taillightRenderers = taillights ?? new MeshRenderer[0];
            if (tailSlots != null)
            {
                taillightSlots = tailSlots;
            }
            switchClickClip = clickClip;
            SubscribeSlots();
            ApplyModeToAll(currentMode);
        }

        public void ConfigureTaillightSlots(VehiclePartSlot[] tailSlots)
        {
            UnsubscribeSlots();
            taillightSlots = tailSlots ?? new VehiclePartSlot[0];
            SubscribeSlots();
            ApplyModeToAll(currentMode);
        }

        public void ConfigureAudio(AudioClip clickClip)
        {
            switchClickClip = clickClip;
        }

        public void SetBraking(bool braking)
        {
            if (_isBraking == braking)
            {
                return;
            }

            _isBraking = braking;
            ApplyTaillights(currentMode != HeadlightBeamMode.Off, _isBraking);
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

            ApplyTaillights(mode != HeadlightBeamMode.Off, _isBraking);
        }

        private void ApplyTaillights(bool lightsOn, bool braking)
        {
            if (taillightSlots != null)
            {
                for (int i = 0; i < taillightSlots.Length; i++)
                {
                    VehiclePartSlot slot = taillightSlots[i];
                    if (slot != null && slot.MountedPart is TaillightPart tl)
                    {
                        tl.ApplyTailState(lightsOn, braking);
                    }
                }
            }

            if (taillightRenderers != null && taillightRenderers.Length > 0)
            {
                if (_mpb == null) _mpb = new MaterialPropertyBlock();
                Color em = (!lightsOn && !braking)
                    ? Color.black
                    : (braking
                        ? new Color(2.4f, 0.16f, 0.09f)
                        : (currentMode == HeadlightBeamMode.Short ? new Color(0.9f, 0.08f, 0.06f) : new Color(1.4f, 0.12f, 0.08f)));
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
            if (_subscribed) return;
            _subscribed = true;
            if (headlightSlots != null)
            {
                for (int i = 0; i < headlightSlots.Length; i++)
                {
                    if (headlightSlots[i] != null)
                    {
                        headlightSlots[i].PartMounted += HandleHeadlightMounted;
                    }
                }
            }
            if (taillightSlots != null)
            {
                for (int i = 0; i < taillightSlots.Length; i++)
                {
                    if (taillightSlots[i] != null)
                    {
                        taillightSlots[i].PartMounted += HandleTaillightMounted;
                    }
                }
            }
        }

        private void UnsubscribeSlots()
        {
            if (!_subscribed) return;
            _subscribed = false;
            if (headlightSlots != null)
            {
                for (int i = 0; i < headlightSlots.Length; i++)
                {
                    if (headlightSlots[i] != null)
                    {
                        headlightSlots[i].PartMounted -= HandleHeadlightMounted;
                    }
                }
            }
            if (taillightSlots != null)
            {
                for (int i = 0; i < taillightSlots.Length; i++)
                {
                    if (taillightSlots[i] != null)
                    {
                        taillightSlots[i].PartMounted -= HandleTaillightMounted;
                    }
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

        private void HandleTaillightMounted(VehiclePartSlot slot, VehiclePart part)
        {
            if (part is TaillightPart tl)
            {
                tl.ApplyTailState(currentMode != HeadlightBeamMode.Off, _isBraking);
            }
        }
    }
}
