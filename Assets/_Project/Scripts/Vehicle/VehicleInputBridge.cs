using RoadTrip.Core;
using UnityEngine;

namespace RoadTrip.Vehicle
{
    /// <summary>
    /// Forwards Driving inputs from RoadTripInputReader to ModularVehicle ONLY when the player
    /// is actively seated as the driver, so PlayMode tests and parked vehicles remain untouched.
    /// </summary>
    public sealed class VehicleInputBridge : MonoBehaviour
    {
        [SerializeField] private RoadTripInputReader inputReader;
        [SerializeField] private ModularVehicle targetVehicle;

        public bool IsActiveDriver { get; set; }
        public ModularVehicle TargetVehicle
        {
            get => targetVehicle;
            set => targetVehicle = value;
        }

        public void SetReferences(RoadTripInputReader reader, ModularVehicle vehicle)
        {
            inputReader = reader;
            targetVehicle = vehicle;
        }

        private void Update()
        {
            if (targetVehicle != null)
            {
                targetVehicle.IsDriverSeated = IsActiveDriver;
            }

            if (!IsActiveDriver || inputReader == null || targetVehicle == null)
            {
                if (targetVehicle != null && targetVehicle.TryGetComponent<VehicleAudioController>(out var offAudio))
                {
                    offAudio.SetHornHeld(false);
                }
                return;
            }

            float throttle = inputReader.ReadThrottle();
            float brake = inputReader.ReadBrake();
            float steer = inputReader.ReadSteer();
            bool handbrake = inputReader.IsHandbrakeHeld();
            targetVehicle.SetDriverInputs(throttle, brake, steer, handbrake);

            if (targetVehicle.TryGetComponent<VehicleAudioController>(out var audioCtrl))
            {
                audioCtrl.SetHornHeld(inputReader.IsHornHeld());
            }

            if (inputReader.WasShiftUpPressed())
            {
                targetVehicle.ShiftUp();
            }

            if (inputReader.WasShiftDownPressed())
            {
                targetVehicle.ShiftDown();
            }

            if (inputReader.WasToggleTransmissionPressed())
            {
                targetVehicle.ToggleTransmissionMode();
            }

            if (inputReader.WasToggleIgnitionPressed())
            {
                targetVehicle.ToggleIgnition();
            }

            if (targetVehicle.DriverSeat != null)
            {
                targetVehicle.DriverSeat.ApplyAdjustmentInput(
                    inputReader.ReadSeatForeAft(),
                    inputReader.ReadSeatHeight(),
                    Time.deltaTime);

                if (inputReader.WasResetSeatPressed())
                {
                    targetVehicle.DriverSeat.ResetSeat();
                }
            }
        }
    }
}
