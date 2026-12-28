using RoadTrip.Core;
using UnityEngine;

namespace RoadTrip.Interaction
{
    /// <summary>
    /// Tactile spring-damper 3D object grabber inspired by The Long Drive.
    /// LMB: Pick up/Drop | Scroll: Push/Pull distance | MMB/R + Mouse: Rotate freely.
    /// </summary>
    public sealed class ObjectGrabController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private RoadTripInputReader inputReader;
        [SerializeField] private Camera playerCamera;
        [SerializeField] private FirstPersonController fpsController;

        [Header("Grab Tuning")]
        [SerializeField, Min(1f)] private float reachDistance = 2.8f;
        [SerializeField, Min(0.4f)] private float minHoldDistance = 0.75f;
        [SerializeField, Min(1f)] private float maxHoldDistance = 2.4f;
        [SerializeField] private float scrollStep = 0.08f;
        [SerializeField] private float springStrength = 140f;
        [SerializeField] private float dampingStrength = 18f;
        [SerializeField] private float maxForceNewtons = 600f;
        [SerializeField] private float rotateSpeed = 0.25f;

        private GrabbableProp _hoveredProp;
        private GrabbableProp _heldProp;
        private float _holdDistance = 1.5f;
        private float _originalLinearDamping;
        private float _originalAngularDamping;
        private Quaternion _heldRotationOffset;

        public bool IsHoldingObject => _heldProp != null;
        public bool IsRotatingHeldObject => _heldProp != null && inputReader != null && inputReader.IsRotateHeld();
        public string HoveredPropName => _hoveredProp != null ? _hoveredProp.DisplayName : null;
        public string HeldPropName => _heldProp != null ? _heldProp.DisplayName : null;

        public void ConfigureReferences(RoadTripInputReader reader, Camera cam, FirstPersonController controller)
        {
            inputReader = reader;
            playerCamera = cam;
            fpsController = controller;
        }

        private void Update()
        {
            if (inputReader == null || playerCamera == null || (fpsController != null && fpsController.IsSeated))
            {
                _hoveredProp = null;
                return;
            }

            if (_heldProp == null)
            {
                UpdateHoverRaycast();
                if (_hoveredProp != null && inputReader.WasGrabPressed())
                {
                    PickUp(_hoveredProp);
                }
            }
            else
            {
                float scrollY = inputReader.ReadScrollY();
                if (Mathf.Abs(scrollY) > 0.01f)
                {
                    _holdDistance = Mathf.Clamp(_holdDistance + Mathf.Sign(scrollY) * scrollStep * 1.5f, minHoldDistance, maxHoldDistance);
                }

                if (inputReader.IsRotateHeld())
                {
                    Vector2 delta = inputReader.ReadOnFootLook() * rotateSpeed;
                    Quaternion yawRot = Quaternion.AngleAxis(-delta.x, playerCamera.transform.up);
                    Quaternion pitchRot = Quaternion.AngleAxis(delta.y, playerCamera.transform.right);
                    _heldRotationOffset = Quaternion.Inverse(playerCamera.transform.rotation) *
                        (yawRot * pitchRot * (playerCamera.transform.rotation * _heldRotationOffset));
                }

                if (inputReader.WasGrabPressed())
                {
                    DropHeldObject();
                }
            }
        }

        private void FixedUpdate()
        {
            if (_heldProp == null || _heldProp.Body == null || playerCamera == null)
            {
                return;
            }

            Rigidbody rb = _heldProp.Body;
            Vector3 targetPos = playerCamera.transform.position + playerCamera.transform.forward * _holdDistance;
            Vector3 displacement = targetPos - rb.position;

            // Drop automatically if the object snags far away behind an obstacle.
            if (displacement.magnitude > reachDistance * 1.4f)
            {
                DropHeldObject();
                return;
            }

            Vector3 springForce = displacement * (springStrength * rb.mass * 0.25f) - rb.linearVelocity * (dampingStrength * rb.mass * 0.25f);
            float maxAllowed = Mathf.Min(maxForceNewtons, rb.mass * 45f);
            if (springForce.sqrMagnitude > maxAllowed * maxAllowed)
            {
                springForce = springForce.normalized * maxAllowed;
            }

            rb.AddForce(springForce, ForceMode.Force);

            Quaternion targetRot = playerCamera.transform.rotation * _heldRotationOffset;
            rb.MoveRotation(Quaternion.Slerp(rb.rotation, targetRot, Time.fixedDeltaTime * 14f));
        }

        private void UpdateHoverRaycast()
        {
            _hoveredProp = null;
            Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, reachDistance, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.TryGetComponent<GrabbableProp>(out var prop))
                {
                    _hoveredProp = prop;
                }
            }
        }

        private void PickUp(GrabbableProp prop)
        {
            _heldProp = prop;
            _holdDistance = Mathf.Clamp(
                Vector3.Distance(playerCamera.transform.position, prop.transform.position),
                minHoldDistance,
                maxHoldDistance);

            Rigidbody rb = prop.Body;
            _originalLinearDamping = rb.linearDamping;
            _originalAngularDamping = rb.angularDamping;
            rb.linearDamping = 6f;
            rb.angularDamping = 8f;
            rb.useGravity = false;
            _heldRotationOffset = Quaternion.Inverse(playerCamera.transform.rotation) * rb.rotation;
        }

        public void DropHeldObject()
        {
            if (_heldProp == null)
            {
                return;
            }

            Rigidbody rb = _heldProp.Body;
            if (rb != null)
            {
                rb.linearDamping = _originalLinearDamping;
                rb.angularDamping = _originalAngularDamping;
                rb.useGravity = true;
            }

            _heldProp = null;
        }
    }
}
