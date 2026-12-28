using RoadTrip.Core;
using RoadTrip.Interaction;
using RoadTrip.Vehicle;
using UnityEngine;

namespace RoadTrip.UI
{
    /// <summary>
    /// Minimal Milestone 0 debug & telemetry overlay (toggleable with F3).
    /// Displays live center reticle, contextual controls, speed/gear/RPM, 4 suspension bars,
    /// surface detection, and floating-origin distance/shift telemetry.
    /// </summary>
    public sealed class Milestone0TelemetryHud : MonoBehaviour
    {
        [SerializeField] private RoadTripInputReader inputReader;
        [SerializeField] private FirstPersonController fpsController;
        [SerializeField] private ObjectGrabController grabController;
        [SerializeField] private ModularVehicle vehicle;
        [SerializeField] private FloatingOriginManager floatingOrigin;

        private bool _visible = true;
        private GUIStyle _panelStyle;
        private GUIStyle _labelStyle;
        private GUIStyle _boldStyle;
        private GUIStyle _smallStyle;
        private Texture2D _whiteTex;

        public void ConfigureReferences(
            RoadTripInputReader reader,
            FirstPersonController controller,
            ObjectGrabController grabber,
            ModularVehicle targetVehicle,
            FloatingOriginManager origin)
        {
            inputReader = reader;
            fpsController = controller;
            grabController = grabber;
            vehicle = targetVehicle;
            floatingOrigin = origin;
        }

        private void Awake()
        {
            _whiteTex = Texture2D.whiteTexture;
        }

        private void Update()
        {
            if (inputReader != null && inputReader.WasToggleHudPressed())
            {
                _visible = !_visible;
            }
        }

        private void EnsureStyles()
        {
            if (_panelStyle != null)
            {
                return;
            }

            Texture2D bgTex = new Texture2D(1, 1);
            bgTex.SetPixel(0, 0, new Color(0.08f, 0.09f, 0.11f, 0.78f));
            bgTex.Apply();

            _panelStyle = new GUIStyle(GUI.skin.box)
            {
                normal = { background = bgTex },
                padding = new RectOffset(10, 10, 8, 8)
            };

            _labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                normal = { textColor = new Color(0.92f, 0.91f, 0.87f) }
            };

            _boldStyle = new GUIStyle(_labelStyle)
            {
                fontSize = 16,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(1.0f, 0.96f, 0.84f) }
            };

            _smallStyle = new GUIStyle(_labelStyle)
            {
                fontSize = 11,
                normal = { textColor = new Color(0.78f, 0.80f, 0.82f) }
            };
        }

        private void OnGUI()
        {
            EnsureStyles();
            DrawReticle();

            if (!_visible)
            {
                return;
            }

            DrawVehicleTelemetryPanel();
            DrawContextPromptAndControls();
        }

        private void DrawReticle()
        {
            bool seated = fpsController != null && fpsController.IsSeated;
            if (seated && fpsController.IsChaseCamera)
            {
                return;
            }

            float cx = Screen.width * 0.5f;
            float cy = Screen.height * 0.5f;
            bool highlight = grabController != null && grabController.HoveredPropName != null;
            float size = highlight ? 8f : 4f;

            Color prev = GUI.color;
            GUI.color = highlight ? new Color(1f, 0.88f, 0.45f, 0.95f) : new Color(1f, 1f, 1f, seated ? 0.35f : 0.75f);
            GUI.DrawTexture(new Rect(cx - size * 0.5f, cy - size * 0.5f, size, size), _whiteTex);
            GUI.color = prev;
        }

        private void DrawVehicleTelemetryPanel()
        {
            if (vehicle == null)
            {
                return;
            }

            const float width = 290f;
            const float height = 185f;
            Rect panel = new Rect(14f, Screen.height - height - 14f, width, height);
            GUI.Box(panel, GUIContent.none, _panelStyle);

            float x = panel.x + 12f;
            float y = panel.y + 8f;

            string engineTag = vehicle.IsEngineRunning ? "IGN ON" : "IGN OFF";
            string transTag = vehicle.IsAutomatic ? "AUTO" : "MAN";
            GUI.Label(new Rect(x, y, 266f, 24f), $"{Mathf.Abs(vehicle.SpeedKmh):0.0} km/h   [{vehicle.GearDisplay}]   {engineTag} / {transTag}", _boldStyle);
            y += 24f;

            // RPM bar
            float redline = (vehicle.Drivetrain != null && vehicle.Drivetrain.Spec != null) ? vehicle.Drivetrain.Spec.RedlineRpm : 5500f;
            float rpmNorm = Mathf.Clamp01(vehicle.CurrentRpm / Mathf.Max(1f, redline));
            DrawBar(new Rect(x, y + 3f, 266f, 10f), rpmNorm, rpmNorm > 0.82f ? new Color(0.95f, 0.32f, 0.25f) : new Color(0.94f, 0.74f, 0.32f));
            GUI.Label(new Rect(x, y + 14f, 266f, 16f), $"RPM: {vehicle.CurrentRpm:0} / {redline:0}", _smallStyle);
            y += 33f;

            // 4 Suspension compression bars
            GUI.Label(new Rect(x, y, 266f, 16f), $"SUSPENSION ({vehicle.GroundedWheelCount}/4 grounded)", _smallStyle);
            y += 16f;

            WheelSuspensionModule[] wheels = vehicle.Wheels;
            string[] names = { "FL", "FR", "RL", "RR" };
            for (int i = 0; i < Mathf.Min(4, wheels.Length); i++)
            {
                WheelSuspensionModule w = wheels[i];
                if (w == null)
                {
                    continue;
                }

                float bx = x + i * 67f;
                GUI.Label(new Rect(bx, y, 62f, 14f), $"{names[i]} {(w.IsGrounded ? w.CurrentSurface.ToString().Substring(0, 3) : "AIR")}", _smallStyle);
                DrawBar(
                    new Rect(bx, y + 15f, 58f, 10f),
                    w.CompressionNormalized,
                    w.IsGrounded ? new Color(0.45f, 0.82f, 0.56f) : new Color(0.95f, 0.35f, 0.3f));
                y += 0f;
            }

            y += 32f;

            // Floating origin distance & shift counter
            if (floatingOrigin != null)
            {
                GUI.Label(
                    new Rect(x, y, 266f, 18f),
                    $"ODO: {floatingOrigin.TotalTrackedDistanceKm:0.00} km  |  Origin Shifts: {floatingOrigin.ShiftCount}",
                    _smallStyle);
                y += 16f;
                GUI.Label(
                    new Rect(x, y, 266f, 18f),
                    $"World Offset Z: {floatingOrigin.OriginOffsetZ:0} m  |  Car Local Z: {vehicle.transform.position.z:0.0} m",
                    _smallStyle);
            }
        }

        private void DrawContextPromptAndControls()
        {
            bool seated = fpsController != null && fpsController.IsSeated;
            string centerPrompt = "";

            if (!seated && fpsController != null && fpsController.CanEnterVehicle)
            {
                centerPrompt = "[F] Enter Volks-601";
            }
            else if (!seated && grabController != null && grabController.IsHoldingObject)
            {
                centerPrompt = $"Holding: {grabController.HeldPropName}  ([LMB] Drop | [MMB/R] Rotate | [Scroll] Distance)";
            }
            else if (!seated && grabController != null && grabController.HoveredPropName != null)
            {
                centerPrompt = $"[LMB] Pick up {grabController.HoveredPropName}";
            }

            if (!string.IsNullOrEmpty(centerPrompt))
            {
                Vector2 size = _labelStyle.CalcSize(new GUIContent(centerPrompt));
                float pw = size.x + 24f;
                Rect r = new Rect(Screen.width * 0.5f - pw * 0.5f, Screen.height * 0.58f, pw, 28f);
                GUI.Box(r, GUIContent.none, _panelStyle);
                GUI.Label(new Rect(r.x + 12f, r.y + 4f, size.x + 4f, 20f), centerPrompt, _labelStyle);
            }

            string legend = seated
                ? "DRIVING:\n[W/S] Throttle / Brake-Rev\n[A/D] Steer | [Space] Handbrake\n[E/Q] Shift | [M] Auto/Manual\n[I] Ignition | [V] Cockpit/Chase\n[F] Exit Car | [F3] HUD | [Tab] Cursor"
                : "ON FOOT:\n[WASD] Move | [Shift] Sprint | [C] Crouch\n[LMB] Grab/Drop Prop\n[MMB/R] Rotate | [Scroll] Push/Pull\n[F] Enter Car | [F3] HUD | [Tab] Cursor";

            const float lw = 250f;
            const float lh = 122f;
            Rect lr = new Rect(Screen.width - lw - 14f, Screen.height - lh - 14f, lw, lh);
            GUI.Box(lr, GUIContent.none, _panelStyle);
            GUI.Label(new Rect(lr.x + 10f, lr.y + 6f, lw - 20f, lh - 12f), legend, _smallStyle);
        }

        private void DrawBar(Rect rect, float value01, Color fillColor)
        {
            Color prev = GUI.color;
            GUI.color = new Color(0.18f, 0.2f, 0.22f, 0.9f);
            GUI.DrawTexture(rect, _whiteTex);

            GUI.color = fillColor;
            Rect fill = new Rect(rect.x + 1f, rect.y + 1f, (rect.width - 2f) * Mathf.Clamp01(value01), rect.height - 2f);
            GUI.DrawTexture(fill, _whiteTex);
            GUI.color = prev;
        }
    }
}
