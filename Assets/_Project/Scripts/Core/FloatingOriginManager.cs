using System;
using System.Collections.Generic;
using UnityEngine;

namespace RoadTrip.Core
{
    /// <summary>
    /// Shifts all scene root transforms back toward the world origin once the tracked target
    /// exceeds a horizontal threshold, preserving float precision across infinite road trips.
    /// Snaps shifts to an integer grid step so world-space tileable shaders do not swim.
    /// </summary>
    [DefaultExecutionOrder(-500)]
    public sealed class FloatingOriginManager : MonoBehaviour
    {
        [Header("Tracking")]
        [SerializeField] private Transform trackedTarget;
        [SerializeField, Min(64f)] private float shiftThreshold = 1000f;
        [SerializeField, Min(1f)] private float gridSnap = 64f;

        private readonly List<GameObject> _rootBuffer = new List<GameObject>(32);
        private ParticleSystem.Particle[] _particleBuffer = new ParticleSystem.Particle[256];
        private Vector3[] _trailBuffer = new Vector3[64];

        private Vector3 _lastTargetLocalPos;
        private bool _hasLastTargetPos;

        public double OriginOffsetX { get; private set; }
        public double OriginOffsetY { get; private set; }
        public double OriginOffsetZ { get; private set; }
        public int ShiftCount { get; private set; }
        public double TotalTrackedDistanceKm { get; private set; }

        public event Action<Vector3> OnOriginShifted;

        public Transform TrackedTarget
        {
            get => trackedTarget;
            set
            {
                trackedTarget = value;
                _hasLastTargetPos = false;
            }
        }

        private void Start()
        {
            if (trackedTarget != null)
            {
                _lastTargetLocalPos = trackedTarget.position;
                _hasLastTargetPos = true;
            }
        }

        private void FixedUpdate()
        {
            if (trackedTarget == null)
            {
                return;
            }

            Vector3 currentPos = trackedTarget.position;

            if (_hasLastTargetPos)
            {
                float dx = currentPos.x - _lastTargetLocalPos.x;
                float dz = currentPos.z - _lastTargetLocalPos.z;
                float planarDist = Mathf.Sqrt(dx * dx + dz * dz);
                // Ignore teleport spikes (e.g. resets) while recording real travel.
                if (planarDist < shiftThreshold * 0.5f)
                {
                    TotalTrackedDistanceKm += planarDist * 0.001d;
                }
            }

            _lastTargetLocalPos = currentPos;
            _hasLastTargetPos = true;

            float horizSqrMag = currentPos.x * currentPos.x + currentPos.z * currentPos.z;
            if (horizSqrMag >= shiftThreshold * shiftThreshold)
            {
                Vector3 snappedDelta = ComputeSnappedShift(currentPos);
                if (snappedDelta.sqrMagnitude > 0f)
                {
                    ShiftOrigin(snappedDelta);
                }
            }
        }

        /// <summary>
        /// Triggers an immediate origin shift for testing or hub transitions.
        /// Shifts by the target's snapped position, or by +gridSnap on Z if already near origin.
        /// </summary>
        public void ForceShiftNow()
        {
            Vector3 delta = Vector3.zero;
            if (trackedTarget != null)
            {
                delta = ComputeSnappedShift(trackedTarget.position);
            }

            if (delta.sqrMagnitude < 0.01f)
            {
                delta = new Vector3(0f, 0f, gridSnap);
            }

            ShiftOrigin(delta);
        }

        public void ForceShiftNow(Vector3 customShift)
        {
            if (customShift.sqrMagnitude > 0f)
            {
                ShiftOrigin(customShift);
            }
        }

        public Vector3 GetWorldPositionDoubleAsVector(out double wx, out double wy, out double wz)
        {
            Vector3 local = trackedTarget != null ? trackedTarget.position : Vector3.zero;
            wx = OriginOffsetX + local.x;
            wy = OriginOffsetY + local.y;
            wz = OriginOffsetZ + local.z;
            return local;
        }

        private Vector3 ComputeSnappedShift(Vector3 pos)
        {
            float sx = Mathf.Round(pos.x / gridSnap) * gridSnap;
            float sz = Mathf.Round(pos.z / gridSnap) * gridSnap;
            return new Vector3(sx, 0f, sz);
        }

        private void ShiftOrigin(Vector3 delta)
        {
            _rootBuffer.Clear();
            gameObject.scene.GetRootGameObjects(_rootBuffer);

            for (int i = 0; i < _rootBuffer.Count; i++)
            {
                GameObject root = _rootBuffer[i];
                if (root == null)
                {
                    continue;
                }

                if (root.TryGetComponent<Rigidbody>(out var rb))
                {
                    // Shift once via Rigidbody.position so PhysX preserves linear/angular velocity cleanly.
                    Vector3 shifted = rb.position - delta;
                    rb.position = shifted;
                    root.transform.position = shifted;
                }
                else if (root.TryGetComponent<CharacterController>(out var cc))
                {
                    bool wasEnabled = cc.enabled;
                    cc.enabled = false;
                    root.transform.position -= delta;
                    cc.enabled = wasEnabled;
                }
                else
                {
                    root.transform.position -= delta;
                }

                ShiftWorldParticles(root, delta);
                ShiftTrailRenderers(root, delta);
            }

            Physics.SyncTransforms();

            OriginOffsetX += delta.x;
            OriginOffsetY += delta.y;
            OriginOffsetZ += delta.z;
            ShiftCount++;

            if (trackedTarget != null)
            {
                _lastTargetLocalPos = trackedTarget.position;
                _hasLastTargetPos = true;
            }

            OnOriginShifted?.Invoke(delta);
        }

        private void ShiftWorldParticles(GameObject root, Vector3 delta)
        {
            ParticleSystem[] systems = root.GetComponentsInChildren<ParticleSystem>(true);
            for (int s = 0; s < systems.Length; s++)
            {
                ParticleSystem ps = systems[s];
                if (ps.main.simulationSpace != ParticleSystemSimulationSpace.World)
                {
                    continue;
                }

                int maxCount = ps.main.maxParticles;
                if (_particleBuffer.Length < maxCount)
                {
                    _particleBuffer = new ParticleSystem.Particle[Mathf.NextPowerOfTwo(maxCount)];
                }

                int count = ps.GetParticles(_particleBuffer);
                for (int p = 0; p < count; p++)
                {
                    _particleBuffer[p].position -= delta;
                }

                ps.SetParticles(_particleBuffer, count);
            }
        }

        private void ShiftTrailRenderers(GameObject root, Vector3 delta)
        {
            TrailRenderer[] trails = root.GetComponentsInChildren<TrailRenderer>(true);
            for (int t = 0; t < trails.Length; t++)
            {
                TrailRenderer trail = trails[t];
                int count = trail.positionCount;
                if (count <= 0)
                {
                    continue;
                }

                if (_trailBuffer.Length < count)
                {
                    _trailBuffer = new Vector3[Mathf.NextPowerOfTwo(count)];
                }

                int actual = trail.GetPositions(_trailBuffer);
                for (int p = 0; p < actual; p++)
                {
                    _trailBuffer[p] -= delta;
                }

                trail.SetPositions(_trailBuffer);
            }
        }
    }
}
