using UnityEngine;
using UnityEngine.Rendering;

namespace RoadTrip.Core
{
    /// <summary>
    /// Live planar reflection camera for horizontal water and puddle surfaces in Unity 6 URP.
    /// Uses a dedicated reflection Camera scheduled natively by URP (depth = -10) with GL.invertCulling
    /// toggled inside begin/endCameraRendering so RenderGraph stays 100% happy with zero recursive renders.
    /// </summary>
    [ExecuteAlways]
    public sealed class RoadTripPlanarReflection : MonoBehaviour
    {
        private static readonly int PlanarReflectionTexId = Shader.PropertyToID("_PlanarReflectionTex");

        [Header("Reflection Settings")]
        [SerializeField] private int textureSize = 512;
        [SerializeField] private float clipPlaneOffset = 0.02f;
        [SerializeField] private LayerMask reflectLayers = ~0;
        [SerializeField] private Camera reflectionCamera;

        private RenderTexture _reflectionRT;
        private Camera _cachedSourceCamera;
        private bool _invertedByUs;

        public RenderTexture ReflectionTexture => _reflectionRT;

        private void OnEnable()
        {
            EnsureResources();
            RenderPipelineManager.beginCameraRendering += HandleBeginCameraRendering;
            RenderPipelineManager.endCameraRendering += HandleEndCameraRendering;
            SyncReflectionCamera();
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= HandleBeginCameraRendering;
            RenderPipelineManager.endCameraRendering -= HandleEndCameraRendering;
            if (_invertedByUs)
            {
                GL.invertCulling = false;
                _invertedByUs = false;
            }

            ReleaseResources();
        }

        private void OnDestroy()
        {
            ReleaseResources();
        }

        private void LateUpdate()
        {
            EnsureResources();
            SyncReflectionCamera();
        }

        private void HandleBeginCameraRendering(ScriptableRenderContext context, Camera cam)
        {
            if (cam == reflectionCamera && reflectionCamera != null)
            {
                GL.invertCulling = true;
                _invertedByUs = true;
            }
            else if (cam != null && cam.cameraType == CameraType.Game && cam == Camera.main)
            {
                _cachedSourceCamera = cam;
                SyncReflectionCamera();
            }
        }

        private void HandleEndCameraRendering(ScriptableRenderContext context, Camera cam)
        {
            if (cam == reflectionCamera && _invertedByUs)
            {
                GL.invertCulling = false;
                _invertedByUs = false;
            }
        }

        private void EnsureResources()
        {
            int size = Mathf.Clamp(textureSize, 256, 1024);
            if (_reflectionRT == null || _reflectionRT.width != size || _reflectionRT.height != size)
            {
                if (_reflectionRT != null)
                {
                    _reflectionRT.Release();
                    if (Application.isPlaying) Destroy(_reflectionRT); else DestroyImmediate(_reflectionRT);
                }

                _reflectionRT = new RenderTexture(size, size, 24, RenderTextureFormat.DefaultHDR)
                {
                    name = "RoadTrip_PlanarReflectionRT",
                    hideFlags = HideFlags.DontSave,
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    useMipMap = false,
                    autoGenerateMips = false
                };
                _reflectionRT.Create();
            }

            if (reflectionCamera == null)
            {
                Transform child = transform.Find("PlanarReflectionCamera");
                GameObject camGo;
                if (child != null)
                {
                    camGo = child.gameObject;
                }
                else
                {
                    camGo = new GameObject("PlanarReflectionCamera");
                    camGo.transform.SetParent(transform, false);
                }

                camGo.hideFlags = HideFlags.DontSave;
                reflectionCamera = camGo.GetComponent<Camera>();
                if (reflectionCamera == null)
                {
                    reflectionCamera = camGo.AddComponent<Camera>();
                }
            }

            reflectionCamera.enabled = true;
            reflectionCamera.depth = -10f;
            reflectionCamera.targetTexture = _reflectionRT;
            reflectionCamera.allowHDR = true;
            reflectionCamera.allowMSAA = false;
            reflectionCamera.cullingMask = reflectLayers & ~(1 << 4); // Exclude Water layer if assigned.
            reflectionCamera.useOcclusionCulling = false;

            Shader.SetGlobalTexture(PlanarReflectionTexId, _reflectionRT);
        }

        private void ReleaseResources()
        {
            if (reflectionCamera != null)
            {
                reflectionCamera.targetTexture = null;
            }

            if (_reflectionRT != null)
            {
                _reflectionRT.Release();
                if (Application.isPlaying) Destroy(_reflectionRT); else DestroyImmediate(_reflectionRT);
                _reflectionRT = null;
            }
        }

        private void SyncReflectionCamera()
        {
            if (reflectionCamera == null || _reflectionRT == null)
            {
                return;
            }

            Camera src = _cachedSourceCamera != null ? _cachedSourceCamera : Camera.main;
            if (src == null || src == reflectionCamera)
            {
                reflectionCamera.enabled = false;
                return;
            }

            reflectionCamera.enabled = true;
            reflectionCamera.fieldOfView = src.fieldOfView;
            reflectionCamera.aspect = src.aspect;
            reflectionCamera.nearClipPlane = src.nearClipPlane;
            reflectionCamera.farClipPlane = Mathf.Min(src.farClipPlane, 750f);
            reflectionCamera.clearFlags = src.clearFlags;
            reflectionCamera.backgroundColor = src.backgroundColor;

            // Mirror source camera across the horizontal plane Y = transform.position.y.
            Vector3 pos = transform.position;
            Vector3 normal = Vector3.up;
            float d = -Vector3.Dot(normal, pos) - clipPlaneOffset;
            Vector4 reflectionPlane = new Vector4(normal.x, normal.y, normal.z, d);

            Matrix4x4 reflection = CalculateReflectionMatrix(reflectionPlane);
            Vector3 reflectedPos = reflection.MultiplyPoint(src.transform.position);

            reflectionCamera.worldToCameraMatrix = src.worldToCameraMatrix * reflection;
            reflectionCamera.transform.position = reflectedPos;

            Vector3 euler = src.transform.eulerAngles;
            reflectionCamera.transform.eulerAngles = new Vector3(-euler.x, euler.y, euler.z);

            Vector4 clipPlane = CameraSpacePlane(reflectionCamera.worldToCameraMatrix, pos, normal, 1.0f);
            reflectionCamera.projectionMatrix = src.CalculateObliqueMatrix(clipPlane);

            Shader.SetGlobalTexture(PlanarReflectionTexId, _reflectionRT);
        }

        private static Vector4 CameraSpacePlane(Matrix4x4 worldToCamera, Vector3 pos, Vector3 normal, float sideSign)
        {
            Vector3 cpos = worldToCamera.MultiplyPoint(pos);
            Vector3 cnormal = worldToCamera.MultiplyVector(normal).normalized * sideSign;
            return new Vector4(cnormal.x, cnormal.y, cnormal.z, -Vector3.Dot(cpos, cnormal));
        }

        private static Matrix4x4 CalculateReflectionMatrix(Vector4 plane)
        {
            Matrix4x4 m = Matrix4x4.identity;
            m.m00 = 1f - 2f * plane[0] * plane[0];
            m.m01 = -2f * plane[0] * plane[1];
            m.m02 = -2f * plane[0] * plane[2];
            m.m03 = -2f * plane[3] * plane[0];

            m.m10 = -2f * plane[1] * plane[0];
            m.m11 = 1f - 2f * plane[1] * plane[1];
            m.m12 = -2f * plane[1] * plane[2];
            m.m13 = -2f * plane[3] * plane[1];

            m.m20 = -2f * plane[2] * plane[0];
            m.m21 = -2f * plane[2] * plane[1];
            m.m22 = 1f - 2f * plane[2] * plane[2];
            m.m23 = -2f * plane[3] * plane[2];

            m.m30 = 0f; m.m31 = 0f; m.m32 = 0f; m.m33 = 1f;
            return m;
        }
    }
}
