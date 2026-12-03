using System;
using UnityEngine;
using UnityEngine.UI;
using MarsOutpost.Core;
using MarsOutpost.Data;
using MarsOutpost.World3D;

namespace MarsOutpost.UI
{
    /// <summary>
    /// Hackathon Live Judge Demo Dock ([F8]) + Ingenuity Mars Helicopter FPV Telemetry ([V]).
    /// Builds cleanly onto the active Canvas so Judges can trigger Solar Flares, Dust Storms,
    /// -80°C Night Freeze, Meteor Impacts, Drone FPV Recon, or Outro Victory in 1 click.
    /// </summary>
    public class JudgeDemoOverlay : MonoBehaviour
    {
        private MarsGameManager _gm;
        private HybridCameraController _cam;
        private IngenuityDroneController _drone;

        private GameObject _panelGo;
        private GameObject _dockBarGo;
        private GameObject _droneHudGo;
        private Text _droneTelemetryText;
        private Text _judgeToggleBtnText;
        private Text _radarToggleBtnText;
        private Text _panelTitleText;
        private readonly Text[] _actionBtnTexts = new Text[9];
        private bool _panelOpen;
        private bool _built;

        public void Initialize(MarsGameManager gm, HybridCameraController cam, IngenuityDroneController drone, Transform canvasTransform)
        {
            _gm = gm;
            _cam = cam;
            _drone = drone;
            if (_built || canvasTransform == null) return;
            _built = true;

            var cardSprite = Resources.Load<Sprite>("UI/UI_RoundedCard");
            var pillSprite = Resources.Load<Sprite>("UI/UI_RoundedPill");
            Font uiFont = ResolveFont();

            // Studio minimal right-corner dock: ONLY Radar + Tools drawer (removes 6 clutter buttons!)
            _dockBarGo = new GameObject("JudgeQuickDock");
            _dockBarGo.transform.SetParent(canvasTransform, false);
            var dockRt = _dockBarGo.AddComponent<RectTransform>();
            SetAnchors(dockRt, 0.780f, 0.118f, 0.985f, 0.168f);

            var radarBtn = MakeButton("RadarQuickBtn", _dockBarGo.transform, "Radar",
                0.000f, 0f, 0.480f, 1f, new Color(0.12f, 0.30f, 0.58f, 0.95f), pillSprite, uiFont, out _radarToggleBtnText);
            radarBtn.onClick.AddListener(() => _gm?.ToggleDeepSpaceRadar());

            var judgeBtn = MakeButton("JudgeDemoBtn", _dockBarGo.transform, "Tools",
                0.520f, 0f, 1f, 1f, new Color(0.20f, 0.28f, 0.44f, 0.95f), pillSprite, uiFont, out _judgeToggleBtnText);
            judgeBtn.onClick.AddListener(TogglePanel);

            // Clean expandable Tools & Demo Drawer on Right Side
            _panelGo = MakeBox("JudgeDemoPanel", canvasTransform, 0.780f, 0.180f, 0.985f, 0.785f,
                new Color(0.045f, 0.07f, 0.14f, 0.96f), cardSprite);
            _panelTitleText = MakeText("Title", _panelGo.transform, "TOOLS & MODES",
                11, new Color(1f, 0.84f, 0.36f), TextAnchor.MiddleCenter, uiFont, 0.05f, 0.895f, 0.95f, 0.975f);

            Action[] actions =
            {
                () => { _gm?.ToggleBuildMode(); TogglePanel(); },
                () => { _gm?.ToggleDroneFpvCamera(); TogglePanel(); },
                () => { _gm?.ToggleRoverDriveMode(); TogglePanel(); },
                () => { _gm?.PlantCeremonialFlag(); TogglePanel(); },
                () => { _gm?.CaptureMissionPhoto(); TogglePanel(); },
                () => { _gm?.TogglePipCamera(); TogglePanel(); },
                () => _gm?.ToggleTouchControls(),
                () => _gm?.JudgeTriggerSolarFlare(),
                () => _gm?.JudgeJumpToNightFreeze()
            };
            Color[] colors =
            {
                new Color(0.14f, 0.46f, 0.64f, 0.96f),
                new Color(0.12f, 0.44f, 0.58f, 0.96f),
                new Color(0.14f, 0.46f, 0.30f, 0.96f),
                new Color(0.18f, 0.48f, 0.34f, 0.96f),
                new Color(0.36f, 0.24f, 0.56f, 0.96f),
                new Color(0.24f, 0.32f, 0.56f, 0.96f),
                new Color(0.22f, 0.34f, 0.48f, 0.96f),
                new Color(0.76f, 0.24f, 0.16f, 0.96f),
                new Color(0.16f, 0.34f, 0.62f, 0.96f)
            };

            for (int i = 0; i < 9; i++)
            {
                float y1 = 0.865f - i * 0.092f;
                float y0 = y1 - 0.080f;
                int idx = i;
                var b = MakeButton($"DemoAct_{i}", _panelGo.transform, "...", 0.05f, y0, 0.95f, y1, colors[i], cardSprite, uiFont, out _actionBtnTexts[i]);
                b.onClick.AddListener(() => actions[idx]?.Invoke());
            }
            _panelGo.SetActive(false);

            // Ingenuity Drone FPV Telemetry Overlay Banner (positioned below Compass Bar)
            _droneHudGo = MakeBox("DroneFpvOverlay", canvasTransform, 0.24f, 0.685f, 0.76f, 0.742f,
                new Color(0.04f, 0.14f, 0.20f, 0.88f), pillSprite);
            _droneTelemetryText = MakeText("DroneTel", _droneHudGo.transform,
                "INGENUITY MARS HELICOPTER CAM [V]  •  ALT: 11.5m  •  ROTOR: 2537 RPM",
                11, new Color(0.45f, 1f, 0.85f), TextAnchor.MiddleCenter, uiFont, 0.04f, 0.06f, 0.96f, 0.94f);
            _droneHudGo.SetActive(false);

            RefreshLabels();
        }

        public void TogglePanel()
        {
            _panelOpen = !_panelOpen;
            if (_panelGo != null)
                _panelGo.SetActive(_panelOpen);
            RefreshLabels();
        }

        public void RefreshLabels()
        {
            if (!_built) return;
            bool playing = _gm != null && (_gm.Phase == GamePhase.Playing || _gm.Phase == GamePhase.DilemmaOpen);
            if (_dockBarGo != null) _dockBarGo.SetActive(playing);
            if (!playing && _panelGo != null && _panelGo.activeSelf)
            {
                _panelOpen = false;
                _panelGo.SetActive(false);
            }

            if (_radarToggleBtnText != null)
                _radarToggleBtnText.text = LocalizationMgr.Pick("Radar [G]", "Radar [G]");

            if (_judgeToggleBtnText != null)
                _judgeToggleBtnText.text = _panelOpen ? LocalizationMgr.Pick("Yopish", "Close") : LocalizationMgr.Pick("Asboblar", "Tools");

            if (_panelTitleText != null)
                _panelTitleText.text = LocalizationMgr.Pick("ASBOBLAR & REJIMLAR", "TOOLS & MODES");

            string[] uz =
            {
                "Qurish Rejimi [B]",
                "Ingenuity Dron [V]",
                "Rover Haydash [R]",
                "Bayroq O'rnatish [F]",
                "Foto Olish [P]",
                "Mini Kamera [C]",
                "Sensor Tugmalar",
                "Test: Quyosh Bo'roni",
                "Test: -80°C Kecha"
            };
            string[] en =
            {
                "Build Mode [B]",
                "Drone Cam [V]",
                "Drive Rover [R]",
                "Plant Flag [F]",
                "Take Photo [P]",
                "PiP Camera [C]",
                "Touch Controls",
                "Test: Solar Flare",
                "Test: -80°C Night"
            };
            for (int i = 0; i < 9; i++)
            {
                if (_actionBtnTexts[i] != null)
                    _actionBtnTexts[i].text = LocalizationMgr.Pick(uz[i], en[i]);
            }
        }

        private void Update()
        {
            if (!_built) return;

            bool playing = _gm != null && (_gm.Phase == GamePhase.Playing || _gm.Phase == GamePhase.DilemmaOpen);
            if (_dockBarGo != null && _dockBarGo.activeSelf != playing)
                _dockBarGo.SetActive(playing);

            if (playing)
            {
                if (Input.GetKeyDown(KeyCode.F8))
                    TogglePanel();
                if (Input.GetKeyDown(KeyCode.V))
                    _gm?.ToggleDroneFpvCamera();
                if (Input.GetKeyDown(KeyCode.R))
                    _gm?.ToggleRoverDriveMode();
                if (Input.GetKeyDown(KeyCode.P))
                    _gm?.CaptureMissionPhoto();
            }

            bool showDroneHud = playing && _cam != null && _cam.IsDroneFpvMode;
            if (_droneHudGo != null)
            {
                if (_droneHudGo.activeSelf != showDroneHud)
                    _droneHudGo.SetActive(showDroneHud);
                if (showDroneHud && _droneTelemetryText != null && _drone != null)
                {
                    _droneTelemetryText.text = LocalizationMgr.Pick(
                        $"INGENUITY MARS VERTOLYOTI [V]  •  BALANDLIK: {_drone.AltitudeAgl:F1}m  •  ROTOR: {_drone.RotorRpm:F0} RPM  •  JEZERO RECON",
                        $"INGENUITY MARS HELICOPTER [V]  •  ALT: {_drone.AltitudeAgl:F1}m  •  ROTOR: {_drone.RotorRpm:F0} RPM  •  JEZERO RECON");
                }
            }
        }

        private static Font ResolveFont()
        {
            var f = Resources.Load<Font>("PlusJakartaSans-Bold") ?? Resources.Load<Font>("PlusJakartaSans-SemiBold");
            if (f != null) return f;
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        private static GameObject MakeBox(string name, Transform parent, float minX, float minY, float maxX, float maxY, Color col, Sprite sprite)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            SetAnchors(rt, minX, minY, maxX, maxY);
            var img = go.AddComponent<Image>();
            img.color = col;
            if (sprite != null)
            {
                img.sprite = sprite;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 1.75f;
            }
            return go;
        }

        private static Button MakeButton(string name, Transform parent, string label, float minX, float minY, float maxX, float maxY, Color col, Sprite sprite, Font font, out Text lblText)
        {
            var go = MakeBox(name, parent, minX, minY, maxX, maxY, col, sprite);
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = go.GetComponent<Image>();
            lblText = MakeText("Text", go.transform, label, 11, Color.white, TextAnchor.MiddleCenter, font, 0.06f, 0.08f, 0.94f, 0.92f);
            return btn;
        }

        private static Text MakeText(string name, Transform parent, string content, int size, Color col, TextAnchor align, Font font, float minX, float minY, float maxX, float maxY)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.localScale = new Vector3(0.5f, 0.5f, 1f);
            Vector2 aMin = new Vector2(minX, minY);
            Vector2 aMax = new Vector2(maxX, maxY);
            Vector2 aMid = (aMin + aMax) * 0.5f;
            Vector2 aHalf = (aMax - aMin) * 0.5f;
            rt.anchorMin = aMid - aHalf * 2f;
            rt.anchorMax = aMid + aHalf * 2f;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var t = go.AddComponent<Text>();
            t.font = font;
            t.text = content;
            t.fontSize = Mathf.RoundToInt(size * 2.90f);
            t.fontStyle = FontStyle.Bold;
            t.alignment = align;
            t.color = col;
            t.raycastTarget = false;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            return t;
        }

        private static void SetAnchors(RectTransform rt, float minX, float minY, float maxX, float maxY)
        {
            rt.anchorMin = new Vector2(minX, minY);
            rt.anchorMax = new Vector2(maxX, maxY);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
