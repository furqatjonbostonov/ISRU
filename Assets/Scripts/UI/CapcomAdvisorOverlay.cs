using UnityEngine;
using UnityEngine.UI;
using MarsOutpost.Core;
using MarsOutpost.Data;
using MarsOutpost.Gameplay;

namespace MarsOutpost.UI
{
    /// <summary>
    /// Live NASA Houston CAPCOM Flight Director AI Advisor + 14-bar Radio Waveform Equalizer:
    /// monitors all Outpost telemetry in real time and dispatches priority engineering guidance.
    /// </summary>
    public class CapcomAdvisorOverlay : MonoBehaviour
    {
        private MarsGameManager _gm;
        private OutpostResourceSystem _res;
        private GameObject _rootGo;
        private Text _headerText;
        private Text _adviceText;
        private readonly Image[] _bars = new Image[14];
        private float _evalTimer;
        private float _pulseBoost = 1f;
        private float _pulseShowTimer;
        private bool _built;

        public void Initialize(MarsGameManager gm, OutpostResourceSystem res, Transform canvasTransform)
        {
            _gm = gm;
            _res = res;
            if (_built || canvasTransform == null) return;
            _built = true;

            var cardSprite = Resources.Load<Sprite>("UI/UI_RoundedCard");
            Font uiFont = Resources.Load<Font>("PlusJakartaSans-SemiBold") ?? Resources.Load<Font>("PlusJakartaSans-Bold")
                ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // Cleanly docked directly below SystemsBar on the right side (zero overlap)
            _rootGo = new GameObject("CapcomAdvisorWidget");
            _rootGo.transform.SetParent(canvasTransform, false);
            var rt = _rootGo.AddComponent<RectTransform>();
            SetAnchors(rt, 0.705f, 0.672f, 0.985f, 0.796f);
            var bg = _rootGo.AddComponent<Image>();
            bg.color = new Color(0.045f, 0.08f, 0.16f, 0.92f);
            bg.raycastTarget = false;
            if (cardSprite != null)
            {
                bg.sprite = cardSprite;
                bg.type = Image.Type.Sliced;
                bg.pixelsPerUnitMultiplier = 1.75f;
            }

            _headerText = MakeText("Hdr", _rootGo.transform, "CAPCOM • AI MASLAHATCHI",
                9, new Color(0.45f, 0.92f, 1f), TextAnchor.MiddleLeft, uiFont, 0.04f, 0.68f, 0.57f, 0.95f);

            // 14 Live Radio Audio Spectrum Equalizer Bars
            for (int i = 0; i < _bars.Length; i++)
            {
                float x0 = 0.59f + i * 0.0265f;
                var barGo = new GameObject($"WaveBar_{i}");
                barGo.transform.SetParent(_rootGo.transform, false);
                SetAnchors(barGo.AddComponent<RectTransform>(), x0, 0.71f, x0 + 0.017f, 0.91f);
                var bImg = barGo.AddComponent<Image>();
                bImg.color = new Color(0.28f, 0.92f, 0.78f, 0.9f);
                bImg.raycastTarget = false;
                _bars[i] = bImg;
            }

            _adviceText = MakeText("Advice", _rootGo.transform,
                "Barcha tizimlar me'yorda. Kristallar va muz konlarini skanerlang!",
                10, Color.white, TextAnchor.UpperLeft, uiFont, 0.04f, 0.07f, 0.96f, 0.65f);

            _rootGo.SetActive(false);
        }

        public void PulseComms()
        {
            _pulseBoost = 2.0f;
            _pulseShowTimer = 5.0f;
            EvaluateAdvice();
        }

        private void Update()
        {
            if (!_built) return;
            bool playing = _gm != null && (_gm.Phase == GamePhase.Playing || _gm.Phase == GamePhase.DilemmaOpen);
            if (_pulseShowTimer > 0f) _pulseShowTimer -= Time.deltaTime;

            bool hasPriority = _res != null && (
                _res.nightFreezeActive ||
                _res.power < 32f ||
                (_res.shielding < 38f && !_res.IsBunkerActive) ||
                _res.lifeSupport < 32f ||
                _res.solarDust > 0.55f ||
                _res.rocketFuel >= 100f);

            bool show = playing && (hasPriority || _pulseShowTimer > 0f);
            if (_rootGo != null && _rootGo.activeSelf != show)
            {
                _rootGo.SetActive(show);
                if (show) EvaluateAdvice();
            }

            if (!show) return;

            _pulseBoost = Mathf.Max(0.75f, _pulseBoost - Time.deltaTime * 0.45f);
            bool urgent = _res != null && (_res.nightFreezeActive || _res.power < 28f || _res.shielding < 35f || _res.lifeSupport < 32f);
            Color barCol = urgent ? new Color(1f, 0.36f, 0.28f, 0.95f) : new Color(0.28f, 0.92f, 0.80f, 0.92f);

            for (int i = 0; i < _bars.Length; i++)
            {
                if (_bars[i] == null) continue;
                float wave = 0.25f + 0.75f * Mathf.Abs(Mathf.Sin(Time.time * (5.5f + i * 0.7f) + i * 0.6f)) * Mathf.Clamp01(_pulseBoost * 0.65f);
                float maxY = Mathf.Lerp(0.73f, 0.93f, wave);
                _bars[i].rectTransform.anchorMax = new Vector2(_bars[i].rectTransform.anchorMax.x, maxY);
                _bars[i].color = barCol;
            }

            _evalTimer -= Time.deltaTime;
            if (_evalTimer <= 0f)
            {
                _evalTimer = 1.6f;
                EvaluateAdvice();
            }
        }

        private void EvaluateAdvice()
        {
            if (_res == null || _adviceText == null) return;

            if (_headerText != null)
            {
                _headerText.text = LocalizationMgr.Pick("CAPCOM • AI MASLAHATCHI", "CAPCOM • FLIGHT AI");
            }

            if (_res.nightFreezeActive)
            {
                _adviceText.text = LocalizationMgr.Pick(
                    "OGOHLANTIRISH: -80°C muzlash! Yuqoridagi ISITISH tugmasini hozir yoqing!",
                    "ALERT: -80°C Night Freeze! Enable HEATERS immediately to save O2 pipes!");
                _adviceText.color = new Color(1f, 0.56f, 0.52f);
            }
            else if (_res.shielding < 38f && !_res.IsBunkerActive)
            {
                _adviceText.text = LocalizationMgr.Pick(
                    $"Qalqon {_res.shielding:0}% — Xavf! QUTQARUV BUNKERI ni yoqing yoki Regolit devori quring.",
                    $"Shield at {_res.shielding:0}% — Activate EMERGENCY BUNKER or haul Regolith blocks!");
                _adviceText.color = new Color(1f, 0.78f, 0.42f);
            }
            else if (_res.solarDust > 0.52f)
            {
                _adviceText.text = LocalizationMgr.Pick(
                    "Quyosh panellarini chang bosgan! Rover'ga 'Panel Tozalash' buyrug'ini bering.",
                    "High dust on Solar Array! Assign Rover to 'Clean Solar' task.");
                _adviceText.color = new Color(1f, 0.85f, 0.46f);
            }
            else if (_res.power < 35f)
            {
                _adviceText.text = LocalizationMgr.Pick(
                    $"Quvvat past ({_res.power:0}%). Lab darajasini pasaytirib Solar Array ni kuchaytiring.",
                    $"Low power ({_res.power:0}%). Inspect Habitat/Lab and conserve power.");
                _adviceText.color = new Color(1f, 0.76f, 0.45f);
            }
            else if (_res.rocketFuel >= 100f)
            {
                _adviceText.text = LocalizationMgr.Pick(
                    "Sabatier yoqilg'isi 100%! Endi [F9] bosib Mars Raketasini uchirishingiz mumkin!",
                    "Sabatier Fuel 100%! Press [F9] to ignite Mars Ascent Rocket & claim Certificate!");
                _adviceText.color = new Color(0.55f, 1f, 0.72f);
            }
            else if (_res.telescopeMode && !_res.paleBlueDotCaptured)
            {
                _adviceText.text = LocalizationMgr.Pick(
                    "Teleskop yoqilgan! Yulduzli osmonda YER ('Pale Blue Dot') ni kuzating (+Ilm)!",
                    "Telescope active! Keep scanning Mars night sky for Earth ('Pale Blue Dot')!");
                _adviceText.color = new Color(0.55f, 0.90f, 1f);
            }
            else
            {
                _adviceText.text = LocalizationMgr.Pick(
                    "Tizimlar barqaror. Kristallarni skanerlang yoki [G] bilan Orbital Radarni tekshiring.",
                    "Systems nominal. Laser-scan crystals or press [G] for Deep Space Orbital Radar.");
                _adviceText.color = new Color(0.88f, 0.94f, 1f);
            }
        }

        private static Text MakeText(string name, Transform parent, string content, int size, Color col, TextAnchor align, Font font, float minX, float minY, float maxX, float maxY)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.localScale = new Vector3(0.5f, 0.5f, 1f);
            Vector2 aMid = new Vector2((minX + maxX) * 0.5f, (minY + maxY) * 0.5f);
            Vector2 aHalf = new Vector2((maxX - minX) * 0.5f, (maxY - minY) * 0.5f);
            rt.anchorMin = aMid - aHalf * 2f;
            rt.anchorMax = aMid + aHalf * 2f;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var t = go.AddComponent<Text>();
            t.font = font;
            t.text = content;
            t.fontSize = Mathf.RoundToInt(size * 2.90f);
            t.fontStyle = FontStyle.Bold;
            t.lineSpacing = 1.15f;
            t.alignment = align;
            t.color = col;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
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
