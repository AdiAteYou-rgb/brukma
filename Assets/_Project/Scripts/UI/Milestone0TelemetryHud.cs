using RoadTrip.Core;
using RoadTrip.Interaction;
using RoadTrip.Vehicle;
using RoadTrip.World;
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
        [SerializeField] private InfiniteRoadManager roadManager;

        private bool _visible = true;
        private string _seedDraft = "";
        private bool _seedDraftInitialized;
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

        private void Start()
        {
            if (roadManager == null)
            {
                roadManager = FindAnyObjectByType<InfiniteRoadManager>();
            }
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
            DrawClockAndWalletPanel();
            DrawWorldSeedModal();
        }

        private void DrawWorldSeedModal()
        {
            WorldSeedManager wm = WorldSeedManager.Instance;
            if (wm == null || !wm.IsSeedModalOpen)
            {
                return;
            }

            if (!_seedDraftInitialized)
            {
                _seedDraft = wm.ActiveSeedText;
                _seedDraftInitialized = true;
            }

            const float mw = 410f;
            const float mh = 320f;
            Rect modal = new Rect((Screen.width - mw) * 0.5f, (Screen.height - mh) * 0.5f, mw, mh);
            GUI.Box(modal, GUIContent.none, _panelStyle);

            float x = modal.x + 16f;
            float y = modal.y + 12f;
            float iw = mw - 32f;
            GUI.Label(new Rect(x, y, iw, 24f), "WORLD GENERATOR — SEEDED ENCOUNTERS", _boldStyle);
            y += 28f;
            GUI.Label(new Rect(x, y, iw, 18f), $"Active Seed: {wm.ActiveSeedText}  (int: {wm.ActiveSeed})", _smallStyle);
            y += 22f;

            GUI.Label(new Rect(x, y, 70f, 22f), "New Seed:", _labelStyle);
            _seedDraft = GUI.TextField(new Rect(x + 74f, y, iw - 170f, 24f), _seedDraft);
            if (GUI.Button(new Rect(x + iw - 90f, y, 90f, 24f), "Random"))
            {
                _seedDraft = wm.GenerateRandomSeedText();
            }
            y += 34f;

            if (GUI.Button(new Rect(x, y, iw * 0.55f, 28f), "Create Seeded World"))
            {
                wm.CreateNewWorld(_seedDraft);
                _seedDraft = wm.ActiveSeedText;
                wm.IsSeedModalOpen = false;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            if (GUI.Button(new Rect(x + iw * 0.60f, y, iw * 0.40f, 28f), "Close [F8]"))
            {
                wm.IsSeedModalOpen = false;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            y += 38f;

            GUI.Label(new Rect(x, y, iw, 18f), "Set Encounters & Crossroads For This Seed:", _labelStyle);
            y += 20f;
            var m = wm.Manifest;
            int show = Mathf.Min(8, m.Count);
            for (int i = 0; i < show; i++)
            {
                var entry = m[i];
                GUI.Label(new Rect(x, y, iw, 17f), $"• {entry.DistanceKm:0.0} km (Chunk {entry.ChunkIndex}): {entry.Kind}", _smallStyle);
                y += 17f;
            }
        }

        private void DrawClockAndWalletPanel()
        {
            DayNightCycleController dn = DayNightCycleController.Instance;
            PlayerEconomy eco = PlayerEconomy.Instance;
            if (dn == null && eco == null)
            {
                return;
            }

            const float w = 310f;
            const float h = 82f;
            Rect box = new Rect(Screen.width - w - 14f, 14f, w, h);
            GUI.Box(box, GUIContent.none, _panelStyle);

            float x = box.x + 12f;
            float y = box.y + 8f;
            string clockStr = dn != null ? $"{dn.FormattedClock} · {dn.PhaseName}{(dn.IsFastTime ? " (10x)" : "")}" : "--:--";
            string walletStr = eco != null ? $"{eco.Balance} {eco.CurrencySymbol}" : "-- DM";
            GUI.Label(new Rect(x, y, w - 24f, 22f), $"{clockStr}  |  {walletStr}", _boldStyle);
            y += 23f;

            DesertWeatherController wx = DesertWeatherController.Instance;
            WorldSeedManager wm = WorldSeedManager.Instance;
            string wxStr = wx != null ? wx.DisplayName : "Clear";
            string seedStr = wm != null ? wm.ActiveSeedText : "--";
            GUI.Label(new Rect(x, y, w - 24f, 18f), $"Weather: {wxStr}   |   Seed: {seedStr}", _labelStyle);
            y += 20f;
            GUI.Label(new Rect(x, y, w - 24f, 18f), "[F6] +3h  |  [F8] Seed  |  [F9] Weather  |  [F10] Bolt", _smallStyle);

            if (eco != null && !string.IsNullOrEmpty(eco.LastNotification) && (Time.unscaledTime - eco.LastNotificationTime) < 4.0f)
            {
                Rect toast = new Rect(Screen.width - w - 14f, box.yMax + 8f, w, 28f);
                GUI.Box(toast, GUIContent.none, _panelStyle);
                GUIStyle toastStyle = eco.LastNotificationPositive ? _labelStyle : _warnStyle;
                GUI.Label(new Rect(toast.x + 10f, toast.y + 5f, w - 20f, 18f), eco.LastNotification, toastStyle);
            }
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
            ModularVehicle active = GetDisplayVehicle();
            if (active == null)
            {
                return;
            }

            const float width = 492f;
            float height = roadManager != null ? 312f : 294f;
            Rect panel = new Rect(14f, Screen.height - height - 14f, width, height);
            GUI.Box(panel, GUIContent.none, _panelStyle);

            float x = panel.x + 12f;
            float y = panel.y + 8f;
            float innerW = width - 24f;

            string engineTag = !active.HasEngine ? "NO ENGINE" : (active.IsEngineRunning ? "IGN ON" : "IGN OFF");
            string transTag = active.IsAutomatic ? "AUTO" : "MAN";
            string pkbTag = active.IsParkingBrakeEngaged ? "  [PKB]" : "";
            string lightTag = active.HeadlightMode == HeadlightBeamMode.Off ? "OFF" : (active.HeadlightMode == HeadlightBeamMode.Short ? "SHORT" : "LONG");
            GUI.Label(new Rect(x, y, innerW, 24f), $"{active.DisplayName}  —  {Mathf.Abs(active.SpeedKmh):0.0} km/h  [{active.GearDisplay}]  {engineTag}/{transTag}{pkbTag}", _boldStyle);
            y += 24f;

            // Installed engine identity & specs
            GUI.Label(
                new Rect(x, y, innerW, 16f),
                $"ENG: {active.InstalledEngineName}  |  Mass: {active.TotalMassKg:0} kg  |  Lights: {lightTag}",
                active.HasEngine ? _smallStyle : _warnStyle);
            y += 15f;

            bool hasCoolingInfo = active.HasEngine && active.Drivetrain != null && active.Drivetrain.Spec != null &&
                (active.HasRadiatorSlot || active.Drivetrain.Spec.CoolingType == EngineCoolingType.WaterCooled);
            if (hasCoolingInfo)
            {
                string coolerText;
                bool coolerWarn = false;
                if (active.HasRadiatorSlot)
                {
                    if (active.HasRadiator)
                    {
                        coolerText = $"Cooler: OK ({active.EngineTemperatureC:0}°C)";
                        coolerWarn = active.IsOverheating;
                    }
                    else
                    {
                        coolerText = $"NO COOLER! ({active.EngineTemperatureC:0}°C)";
                        coolerWarn = true;
                    }
                }
                else
                {
                    coolerText = $"Temp: {active.EngineTemperatureC:0}°C";
                    coolerWarn = active.IsOverheating;
                }
                GUI.Label(new Rect(x, y, innerW, 16f), $"{active.InstalledEngineSpecs}  |  {coolerText}", coolerWarn ? _warnStyle : _smallStyle);
            }
            else
            {
                GUI.Label(new Rect(x, y, innerW, 16f), active.InstalledEngineSpecs, _smallStyle);
            }
            y += 18f;

            // RPM bar
            float redline = active.HasEngine ? Mathf.Max(1f, active.InstalledEngineRedlineRpm) : 5500f;
            float rpmNorm = active.HasEngine ? Mathf.Clamp01(active.CurrentRpm / redline) : 0f;
            DrawBar(new Rect(x, y + 3f, innerW, 10f), rpmNorm, rpmNorm > 0.82f ? new Color(0.95f, 0.32f, 0.25f) : new Color(0.94f, 0.74f, 0.32f));
            GUI.Label(new Rect(x, y + 14f, innerW, 16f), $"RPM: {active.CurrentRpm:0} / {redline:0}   |   Torque: {active.EngineTorqueNm:0} Nm", _smallStyle);
            y += 32f;

            // Fuel & 2-Stroke Mix bar
            if (active.FuelSystem != null && active.FuelSystem.FuelTank != null)
            {
                Color mixCol = active.FuelSystem.CurrentMixState switch
                {
                    FuelMixState.Optimal => new Color(0.40f, 0.86f, 0.50f),
                    FuelMixState.TooLeanOil => new Color(0.96f, 0.68f, 0.22f),
                    FuelMixState.TooRichOil => new Color(0.82f, 0.64f, 0.36f),
                    _ => new Color(0.95f, 0.30f, 0.25f)
                };
                DrawBar(new Rect(x, y + 3f, innerW, 10f), active.FuelSystem.FillNormalized, mixCol);
                string mixLabel = active.FuelSystem.CurrentMixState switch
                {
                    FuelMixState.Optimal => "OPTIMAL",
                    FuelMixState.TooLeanOil => "LOW 2T OIL",
                    FuelMixState.TooRichOil => "RICH 2T OIL",
                    FuelMixState.Empty => "EMPTY",
                    _ => "WRONG FUEL"
                };
                GUI.Label(
                    new Rect(x, y + 14f, innerW, 16f),
                    $"FUEL: {active.FuelSystem.FuelTank.FormatMixtureSummary()} [{mixLabel}]",
                    active.FuelSystem.CurrentMixState == FuelMixState.Optimal ? _smallStyle : _warnStyle);
                y += 32f;
            }

            // 4 Suspension compression bars
            GUI.Label(new Rect(x, y, innerW, 16f), $"SUSPENSION ({active.GroundedWheelCount}/4 grounded)", _smallStyle);
            y += 16f;

            WheelSuspensionModule[] wheels = active.Wheels;
            string[] names = { "FL", "FR", "RL", "RR" };
            for (int i = 0; i < Mathf.Min(4, wheels.Length); i++)
            {
                WheelSuspensionModule w = wheels[i];
                if (w == null)
                {
                    continue;
                }

                float bx = x + i * 112f;
                string treadInfo = w.WheelHubSlot != null
                    ? (w.HasTire ? $"{w.MountedTire.TreadPercent:0}%" : (w.HasRim ? "RIM" : "DRUM"))
                    : "";
                string surfStr = w.IsGrounded ? w.CurrentSurface.ToString().Substring(0, 3) : "AIR";
                GUI.Label(new Rect(bx, y, 108f, 14f), $"{names[i]} {surfStr} {treadInfo}", _smallStyle);
                DrawBar(
                    new Rect(bx, y + 15f, 100f, 10f),
                    w.CompressionNormalized,
                    w.IsGrounded ? new Color(0.45f, 0.82f, 0.56f) : new Color(0.95f, 0.35f, 0.3f));
            }

            y += 30f;

            // Floating origin distance & shift counter
            if (floatingOrigin != null)
            {
                GUI.Label(
                    new Rect(x, y, innerW, 16f),
                    $"ODO: {floatingOrigin.TotalTrackedDistanceKm:0.00} km  |  Origin Shifts: {floatingOrigin.ShiftCount}  |  Z: {active.transform.position.z:0.0} m",
                    _smallStyle);
                y += 16f;
            }

            // Infinite highway seed, chunk & grade telemetry
            if (roadManager != null)
            {
                GUI.Label(
                    new Rect(x, y, innerW, 16f),
                    $"SEED: {roadManager.ActiveSeed}  |  CHUNK: {roadManager.CurrentChunkIndex} ({roadManager.MinLoadedChunkIndex}..{roadManager.MaxLoadedChunkIndex})  |  GRADE: {roadManager.CurrentRoadGradePercent:+0.0;-0.0;0.0}%  |  ELEV: {roadManager.CurrentRoadElevation:0.0} m",
                    _smallStyle);
                y += 16f;
            }

            // Seat adjustment line when seated
            bool seated = fpsController != null && fpsController.IsSeated;
            if (seated && active.DriverSeat != null)
            {
                GUI.Label(
                    new Rect(x, y, innerW, 16f),
                    $"SEAT: Height {active.DriverSeat.CurrentHeightMeters * 100f:+0.0;-0.0;0.0} cm  |  Slide {active.DriverSeat.CurrentForeAftMeters * 100f:+0.0;-0.0;0.0} cm",
                    _smallStyle);
                y += 16f;
            }

            // Status / warning banner
            bool recentNotice = !string.IsNullOrEmpty(active.LastIgnitionNotice) && (Time.unscaledTime - active.LastIgnitionNoticeTime) < 3.5f;
            if (seated && !active.HasEngine)
            {
                GUI.Label(new Rect(x, y, innerW, 18f), "NO ENGINE INSTALLED — Open Hood & Mount an Engine", _warnStyle);
            }
            else if (recentNotice)
            {
                GUI.Label(new Rect(x, y, innerW, 18f), active.LastIgnitionNotice, active.HasEngine ? _smallStyle : _warnStyle);
            }
            else if (active.FuelSystem != null && !string.IsNullOrEmpty(active.FuelSystem.LastFuelWarning))
            {
                GUI.Label(new Rect(x, y, innerW, 18f), active.FuelSystem.LastFuelWarning, _warnStyle);
            }
        }

        private ModularVehicle GetDisplayVehicle()
        {
            if (fpsController != null)
            {
                if (fpsController.IsSeated && fpsController.ActiveVehicle != null)
                {
                    return fpsController.ActiveVehicle;
                }
                if (fpsController.NearbyVehicle != null)
                {
                    return fpsController.NearbyVehicle;
                }
                if (fpsController.ActiveVehicle != null)
                {
                    return fpsController.ActiveVehicle;
                }
            }
            return vehicle;
        }

        private void DrawContextPromptAndControls()
        {
            bool seated = fpsController != null && fpsController.IsSeated;
            string centerPrompt = "";
            string specsSubtitle = null;
            string nearbyName = (fpsController != null && fpsController.NearbyVehicle != null)
                ? fpsController.NearbyVehicle.DisplayName
                : (vehicle != null ? vehicle.DisplayName : "Car");

            if (grabController != null && grabController.IsHoldingAnything)
            {
                centerPrompt = grabController.HeldActionPrompt;
                specsSubtitle = grabController.HeldSpecsSummary;
            }
            else if (grabController != null && grabController.HoveredActionPrompt != null)
            {
                centerPrompt = grabController.HoveredActionPrompt;
                specsSubtitle = grabController.HoveredSpecsSummary;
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
                ? (fpsController.IsPassengerSeat
                    ? "PASSENGER SEAT (NO CONTROLS):\n[Mouse] Look Around\n[LMB] Drag/Click Handbrake, Switches, Radio, Window, Mirror, Seat\n[E / F] Switch Seat (aim) or [F] Exit Car\n[F3] HUD | [Tab] Cursor"
                    : "DRIVING:\n[W/S] Throttle / Brake-Rev | [A/D] Steer\n[Space] Handbrake | [L] Lights Off/Short/Long\n[E/Q] Shift | [M] Auto/Man | [I] Ign\n[LMB] Door/Window/Mirror/Radio/Brake/Seat\n[R/C] Seat H | [Z/X] Seat Slide\n[V] Cockpit/Orbit | [F] Exit Car\n[F3] HUD | [Tab] Cursor")
                : (thirdPerson
                    ? "ON FOOT (3RD PERSON):\n[WASD] Move | [Shift] Sprint | [C] Crouch\n[Mouse] Orbit | [Scroll] Zoom\n[LMB] Grab / Operate / Mirror / Window / Slide Seat\n[E / F] Sit in Aimed Seat | [F] Dismount/Mount\n[L] Toggle Aimed Car Lights | [V] 1st/3rd\n[F3] HUD | [Tab] Cursor"
                    : "ON FOOT (1ST PERSON):\n[WASD] Move | [Shift] Sprint | [C] Crouch\n[LMB] Grab / Operate / Mirror / Window / Slide Seat\n[E / F] Sit in Aimed Seat | [F] Dismount/Mount\n[L] Toggle Aimed Car Lights | [Hold RMB] Pour / Light\n[MMB/R] Rotate | [Scroll] Distance / Radio\n[V] 1st/3rd Person | [F3] HUD | [Tab] Cursor");

            const float lw = 296f;
            const float lh = 148f;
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
