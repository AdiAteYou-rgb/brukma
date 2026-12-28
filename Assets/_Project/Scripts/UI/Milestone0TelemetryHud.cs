using RoadTrip.Core;
using RoadTrip.Interaction;
using RoadTrip.Vehicle;
using UnityEngine;

namespace RoadTrip.UI
{
    /// <summary>
    /// Minimal Milestone 0 debug &amp; telemetry overlay (toggleable with F3).
    /// Displays live center reticle, contextual controls, speed/gear/RPM, installed engine specs,
    /// 4 suspension bars, surface detection, and floating-origin distance/shift telemetry.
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
        private GUIStyle _warnStyle;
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
                AmbientAudioController.Instance?.PlayUiClick();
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

            _warnStyle = new GUIStyle(_smallStyle)
            {
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(1.0f, 0.45f, 0.32f) }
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
            bool highlight = grabController != null &&
                (grabController.HoveredPropName != null || grabController.HoveredPanelName != null || grabController.HasSlotInteractAction);
            float size = highlight ? 8f : 4f;

            Color prev = GUI.color;
            GUI.color = (grabController != null && grabController.HasSlotInteractAction)
                ? new Color(0.35f, 0.95f, 0.48f, 0.95f)
                : (highlight ? new Color(1f, 0.88f, 0.45f, 0.95f) : new Color(1f, 1f, 1f, seated ? 0.35f : 0.75f));
            GUI.DrawTexture(new Rect(cx - size * 0.5f, cy - size * 0.5f, size, size), _whiteTex);
            GUI.color = prev;
        }

        private void DrawVehicleTelemetryPanel()
        {
            if (vehicle == null)
            {
                return;
            }

            const float width = 340f;
            const float height = 240f;
            Rect panel = new Rect(14f, Screen.height - height - 14f, width, height);
            GUI.Box(panel, GUIContent.none, _panelStyle);

            float x = panel.x + 12f;
            float y = panel.y + 8f;
            float innerW = width - 24f;

            string engineTag = !vehicle.HasEngine ? "NO ENGINE" : (vehicle.IsEngineRunning ? "IGN ON" : "IGN OFF");
            string transTag = vehicle.IsAutomatic ? "AUTO" : "MAN";
            GUI.Label(new Rect(x, y, innerW, 24f), $"{Mathf.Abs(vehicle.SpeedKmh):0.0} km/h   [{vehicle.GearDisplay}]   {engineTag} / {transTag}", _boldStyle);
            y += 24f;

            // Installed engine identity & specs
            GUI.Label(
                new Rect(x, y, innerW, 16f),
                $"ENG: {vehicle.InstalledEngineName}  |  Mass: {vehicle.TotalMassKg:0} kg",
                vehicle.HasEngine ? _smallStyle : _warnStyle);
            y += 15f;

            GUI.Label(new Rect(x, y, innerW, 16f), vehicle.InstalledEngineSpecs, _smallStyle);
            y += 18f;

            // RPM bar
            float redline = vehicle.HasEngine ? Mathf.Max(1f, vehicle.InstalledEngineRedlineRpm) : 5500f;
            float rpmNorm = vehicle.HasEngine ? Mathf.Clamp01(vehicle.CurrentRpm / redline) : 0f;
            DrawBar(new Rect(x, y + 3f, innerW, 10f), rpmNorm, rpmNorm > 0.82f ? new Color(0.95f, 0.32f, 0.25f) : new Color(0.94f, 0.74f, 0.32f));
            GUI.Label(new Rect(x, y + 14f, innerW, 16f), $"RPM: {vehicle.CurrentRpm:0} / {redline:0}   |   Torque: {vehicle.EngineTorqueNm:0} Nm", _smallStyle);
            y += 33f;

            // 4 Suspension compression bars
            GUI.Label(new Rect(x, y, innerW, 16f), $"SUSPENSION ({vehicle.GroundedWheelCount}/4 grounded)", _smallStyle);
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

                float bx = x + i * 79f;
                GUI.Label(new Rect(bx, y, 74f, 14f), $"{names[i]} {(w.IsGrounded ? w.CurrentSurface.ToString().Substring(0, 3) : "AIR")}", _smallStyle);
                DrawBar(
                    new Rect(bx, y + 15f, 70f, 10f),
                    w.CompressionNormalized,
                    w.IsGrounded ? new Color(0.45f, 0.82f, 0.56f) : new Color(0.95f, 0.35f, 0.3f));
            }

            y += 32f;

            // Floating origin distance & shift counter
            if (floatingOrigin != null)
            {
                GUI.Label(
                    new Rect(x, y, innerW, 16f),
                    $"ODO: {floatingOrigin.TotalTrackedDistanceKm:0.00} km  |  Origin Shifts: {floatingOrigin.ShiftCount}",
                    _smallStyle);
                y += 16f;
                GUI.Label(
                    new Rect(x, y, innerW, 16f),
                    $"World Offset Z: {floatingOrigin.OriginOffsetZ:0} m  |  Car Local Z: {vehicle.transform.position.z:0.0} m",
                    _smallStyle);
                y += 16f;
            }

            // Status / warning banner
            bool seated = fpsController != null && fpsController.IsSeated;
            bool recentNotice = !string.IsNullOrEmpty(vehicle.LastIgnitionNotice) && (Time.unscaledTime - vehicle.LastIgnitionNoticeTime) < 3.5f;
            if (seated && !vehicle.HasEngine)
            {
                GUI.Label(new Rect(x, y, innerW, 18f), "NO ENGINE INSTALLED — Open Hood & Mount an Engine", _warnStyle);
            }
            else if (recentNotice)
            {
                GUI.Label(new Rect(x, y, innerW, 18f), vehicle.LastIgnitionNotice, vehicle.HasEngine ? _smallStyle : _warnStyle);
            }
        }

        private void DrawContextPromptAndControls()
        {
            bool seated = fpsController != null && fpsController.IsSeated;
            string centerPrompt = "";
            string specsSubtitle = null;

            if (grabController != null && grabController.IsHoldingAnything)
            {
                centerPrompt = grabController.HeldActionPrompt;
                specsSubtitle = grabController.HeldSpecsSummary;
            }
            else if (grabController != null && grabController.HoveredPanelName != null)
            {
                centerPrompt = (!seated && fpsController != null && fpsController.CanEnterVehicle)
                    ? $"{grabController.HoveredActionPrompt}  |  [F] Enter Volks-601"
                    : grabController.HoveredActionPrompt;
            }
            else if (!seated && grabController != null && grabController.HoveredPropName != null)
            {
                centerPrompt = grabController.HoveredActionPrompt;
                specsSubtitle = grabController.HoveredSpecsSummary;
            }
            else if (!seated && fpsController != null && fpsController.CanEnterVehicle)
            {
                centerPrompt = "[F] Enter Volks-601";
            }

            if (!string.IsNullOrEmpty(centerPrompt))
            {
                Vector2 mainSize = _labelStyle.CalcSize(new GUIContent(centerPrompt));
                float maxW = mainSize.x;
                float boxH = 28f;
                if (!string.IsNullOrEmpty(specsSubtitle))
                {
                    Vector2 subSize = _smallStyle.CalcSize(new GUIContent(specsSubtitle));
                    maxW = Mathf.Max(maxW, subSize.x);
                    boxH = 44f;
                }

                float pw = maxW + 24f;
                Rect r = new Rect(Screen.width * 0.5f - pw * 0.5f, Screen.height * 0.58f, pw, boxH);
                GUI.Box(r, GUIContent.none, _panelStyle);
                GUI.Label(new Rect(r.x + 12f, r.y + 4f, pw - 20f, 20f), centerPrompt, _labelStyle);
                if (!string.IsNullOrEmpty(specsSubtitle))
                {
                    GUI.Label(new Rect(r.x + 12f, r.y + 22f, pw - 20f, 16f), specsSubtitle, _smallStyle);
                }
            }

            bool thirdPerson = fpsController != null && fpsController.IsThirdPerson;
            string legend = seated
                ? "DRIVING:\n[W/S] Throttle / Brake-Rev\n[A/D] Steer | [Space] Handbrake\n[E/Q] Shift | [M] Auto/Manual\n[I] Ignition | [LMB] Grab Door\n[V] Cockpit/Orbit | [Scroll] Zoom\n[F] Exit Car | [F3] HUD | [Tab] Cursor"
                : (thirdPerson
                    ? "ON FOOT (3RD PERSON):\n[WASD] Move | [Shift] Sprint | [C] Crouch\n[Mouse] Orbit | [Scroll] Zoom\n[LMB] Grab / Detach / Mount Part\n[F] Mount (holding) / Enter Car\n[MMB/R] Rotate | [V] 1st/3rd Person\n[F3] HUD | [Tab] Cursor"
                    : "ON FOOT (1ST PERSON):\n[WASD] Move | [Shift] Sprint | [C] Crouch\n[LMB] Grab / Detach / Mount Part\n[F] Mount (holding) / Enter Car\n[MMB/R] Rotate | [Scroll] Push/Pull\n[V] 1st/3rd Person | [F3] HUD | [Tab] Cursor");

            const float lw = 276f;
            const float lh = 132f;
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
