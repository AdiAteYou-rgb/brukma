using UnityEngine;

namespace RoadTrip.Vehicle
{
    public enum VehicleControlKind
    {
        Handbrake,
        Ignition,
        HeadlightSwitch,
        Horn,
        GearShiftUp,
        GarageLightSwitch
    }

    /// <summary>
    /// Physical interactive 3D control inside a vehicle cab (handbrake, ignition, headlight switch,
    /// horn button, gear shifter) or in the garage (wall light switch). Works whether on foot leaning
    /// into the cab, seated in the passenger seat, OR seated in the driver seat!
    /// </summary>
    public sealed class VehicleInteractiveControl : MonoBehaviour
    {
        [SerializeField] private VehicleControlKind controlKind = VehicleControlKind.Handbrake;
        [SerializeField] private ModularVehicle targetVehicle;
        [SerializeField] private Light[] targetLights = new Light[0];
        [SerializeField] private MeshRenderer switchIndicatorRenderer;
        [SerializeField] private AudioClip clickClip;

        private bool _garageLightOn = true;
        private AudioSource _audioSource;

        public VehicleControlKind ControlKind => controlKind;
        public bool IsGarageLightOn => _garageLightOn;

        public void ConfigureVehicleControl(VehicleControlKind kind, ModularVehicle vehicle, AudioClip clip = null)
        {
            controlKind = kind;
            targetVehicle = vehicle;
            clickClip = clip;
        }

        public void ConfigureGarageLightSwitch(Light[] lights, MeshRenderer indicator = null, AudioClip clip = null)
        {
            controlKind = VehicleControlKind.GarageLightSwitch;
            targetLights = lights ?? new Light[0];
            switchIndicatorRenderer = indicator;
            clickClip = clip;
        }

        public string GetHoverPrompt()
        {
            ModularVehicle v = targetVehicle != null ? targetVehicle : GetComponentInParent<ModularVehicle>();
            switch (controlKind)
            {
                case VehicleControlKind.Handbrake:
                    return (v != null && v.IsParkingBrakeEngaged)
                        ? "[LMB] Release Handbrake"
                        : "[LMB] Pull Handbrake";
                case VehicleControlKind.Ignition:
                    return (v != null && v.IsEngineRunning)
                        ? "[LMB] Turn Off Ignition"
                        : "[LMB] Start Ignition";
                case VehicleControlKind.HeadlightSwitch:
                    if (v != null && v.LightingController != null)
                    {
                        return $"[LMB] Headlights: {v.LightingController.CurrentMode} (Cycle)";
                    }
                    return "[LMB] Cycle Headlights";
                case VehicleControlKind.Horn:
                    return "[Hold LMB] Honk Horn";
                case VehicleControlKind.GearShiftUp:
                    return v != null ? $"[LMB] Shift Gear (Current: {v.GearDisplay})" : "[LMB] Shift Gear";
                case VehicleControlKind.GarageLightSwitch:
                    return _garageLightOn ? "[LMB] Turn Off Garage Light" : "[LMB] Turn On Garage Light";
                default:
                    return "[LMB] Interact";
            }
        }

        public void TriggerInteract()
        {
            ModularVehicle v = targetVehicle != null ? targetVehicle : GetComponentInParent<ModularVehicle>();
            switch (controlKind)
            {
                case VehicleControlKind.Handbrake:
                    v?.ToggleParkingBrake();
                    break;
                case VehicleControlKind.Ignition:
                    v?.ToggleIgnition();
                    break;
                case VehicleControlKind.HeadlightSwitch:
                    v?.CycleHeadlights();
                    break;
                case VehicleControlKind.GearShiftUp:
                    if (v != null)
                    {
                        if (v.CurrentGear >= 4)
                        {
                            for (int g = 0; g < 5; g++) v.ShiftDown();
                        }
                        else v.ShiftUp();
                    }
                    break;
                case VehicleControlKind.GarageLightSwitch:
                    _garageLightOn = !_garageLightOn;
                    if (targetLights != null)
                    {
                        for (int i = 0; i < targetLights.Length; i++)
                        {
                            if (targetLights[i] != null) targetLights[i].enabled = _garageLightOn;
                        }
                    }
                    if (switchIndicatorRenderer != null && switchIndicatorRenderer.material != null &&
                        switchIndicatorRenderer.material.HasProperty("_EmissionColor"))
                    {
                        switchIndicatorRenderer.material.SetColor(
                            "_EmissionColor",
                            _garageLightOn ? new Color(1.0f, 0.96f, 0.85f) * 2.5f : Color.black);
                    }
                    PlayClick();
                    break;
            }
        }

        public void SetHeld(bool held)
        {
            if (controlKind != VehicleControlKind.Horn) return;
            ModularVehicle v = targetVehicle != null ? targetVehicle : GetComponentInParent<ModularVehicle>();
            if (v != null && v.TryGetComponent<VehicleAudioController>(out var audioCtrl))
            {
                audioCtrl.SetHornHeld(held);
            }
        }

        private void PlayClick()
        {
            if (clickClip == null) return;
            if (_audioSource == null)
            {
                _audioSource = gameObject.AddComponent<AudioSource>();
                _audioSource.playOnAwake = false;
                _audioSource.spatialBlend = 1.0f;
                _audioSource.minDistance = 1f;
                _audioSource.maxDistance = 10f;
            }
            _audioSource.PlayOneShot(clickClip, 0.65f);
        }
    }
}
