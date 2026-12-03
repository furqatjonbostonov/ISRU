using System;
using UnityEngine;
using UnityEngine.UI;
using MarsOutpost.Data;

namespace MarsOutpost.UI
{
    public class EmergencyOverrideModalUI : MonoBehaviour
    {
        private GameObject _root;
        private Text _titleText;
        private Text _timerText;
        private Text _statusText;
        private Button _overrideBtn;
        private Image _overrideBtnImg;
        private Text _overrideBtnText;

        private readonly Slider[] _sliders = new Slider[3];
        private readonly Text[] _valTexts = new Text[3];
        private readonly float[] _targets = { 0.72f, 0.68f, 0.75f };
        private float _timeRemaining;
        private Action<bool> _onComplete;

        public bool IsOpen => _root != null && _root.activeSelf;

        public void Build(Transform canvasTransform)
        {
            if (_root != null) return;
            var card = Resources.Load<Sprite>("UI/UI_RoundedCard");
            var pill = Resources.Load<Sprite>("UI/UI_RoundedPill");
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var ovGo = new GameObject("EmergencyOverrideModal", typeof(RectTransform), typeof(Image));
            ovGo.transform.SetParent(canvasTransform, false);
            var ovRt = ovGo.GetComponent<RectTransform>();
            ovRt.anchorMin = Vector2.zero;
            ovRt.anchorMax = Vector2.one;
            ovRt.offsetMin = Vector2.zero;
            ovRt.offsetMax = Vector2.zero;
            ovGo.GetComponent<Image>().color = new Color(0.08f, 0.01f, 0.01f, 0.62f);
            _root = ovGo;

            var panel = new GameObject("Panel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(_root.transform, false);
            var pRt = panel.GetComponent<RectTransform>();
            pRt.anchorMin = new Vector2(0.27f, 0.22f);
            pRt.anchorMax = new Vector2(0.73f, 0.78f);
            pRt.offsetMin = Vector2.zero;
            pRt.offsetMax = Vector2.zero;
            var pImg = panel.GetComponent<Image>();
            if (card != null) { pImg.sprite = card; pImg.type = Image.Type.Sliced; }
            pImg.color = new Color(0.07f, 0.09f, 0.15f, 0.97f);

            _titleText = CreateText(pRt, font, "Title",
                new Vector2(0.04f, 0.84f), new Vector2(0.76f, 0.96f),
                15, TextAnchor.MiddleLeft, new Color(1f, 0.38f, 0.28f));

            _timerText = CreateText(pRt, font, "Timer",
                new Vector2(0.76f, 0.84f), new Vector2(0.96f, 0.96f),
                15, TextAnchor.MiddleRight, new Color(0.98f, 0.84f, 0.30f));

            _statusText = CreateText(pRt, font, "Status",
                new Vector2(0.04f, 0.72f), new Vector2(0.96f, 0.83f),
                11, TextAnchor.MiddleLeft, new Color(0.86f, 0.90f, 0.96f));

            string[] labelsUz = { "Qalqon Liniyasi", "Kislorod Nasosi", "Sabatier Bosimi" };
            string[] labelsEn = { "Shield Bus kW", "O2 Life Pump", "Sabatier Pressure" };

            for (int i = 0; i < 3; i++)
            {
                float yTop = 0.69f - i * 0.16f;
                var rowLbl = CreateText(pRt, font, "Lbl_" + i,
                    new Vector2(0.05f, yTop - 0.07f), new Vector2(0.45f, yTop),
                    11, TextAnchor.MiddleLeft, Color.white);
                rowLbl.text = LocalizationMgr.Pick(labelsUz[i], labelsEn[i]);

                _valTexts[i] = CreateText(pRt, font, "Val_" + i,
                    new Vector2(0.55f, yTop - 0.07f), new Vector2(0.95f, yTop),
                    11, TextAnchor.MiddleRight, new Color(0.45f, 0.92f, 1f));

                _sliders[i] = CreateSlider(pRt, new Vector2(0.05f, yTop - 0.135f), new Vector2(0.95f, yTop - 0.075f), pill);
            }

            var btnGo = new GameObject("OverrideBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            btnGo.transform.SetParent(pRt, false);
            var bRt = btnGo.GetComponent<RectTransform>();
            bRt.anchorMin = new Vector2(0.18f, 0.05f);
            bRt.anchorMax = new Vector2(0.82f, 0.19f);
            bRt.offsetMin = Vector2.zero;
            bRt.offsetMax = Vector2.zero;
            _overrideBtnImg = btnGo.GetComponent<Image>();
            if (pill != null) { _overrideBtnImg.sprite = pill; _overrideBtnImg.type = Image.Type.Sliced; }
            _overrideBtnImg.color = new Color(0.58f, 0.22f, 0.18f, 0.95f);
            _overrideBtn = btnGo.GetComponent<Button>();
            _overrideBtn.onClick.AddListener(HandleOverrideClicked);

            _overrideBtnText = CreateText(bRt, font, "BtnLbl",
                Vector2.zero, Vector2.one, 13, TextAnchor.MiddleCenter, Color.white);

            _root.SetActive(false);
        }

        public void OpenCrisis(Action<bool> onComplete)
        {
            if (_root == null) return;
            _onComplete = onComplete;
            _timeRemaining = 14f;

            for (int i = 0; i < 3; i++)
            {
                _targets[i] = UnityEngine.Random.Range(0.62f, 0.80f);
                if (_sliders[i] != null)
                    _sliders[i].value = UnityEngine.Random.Range(0.12f, 0.36f);
            }

            _titleText.text = LocalizationMgr.Pick(
                "APOLLO-13 INQIROZ KONSOLI!",
                "APOLLO-13 EMERGENCY OVERRIDE!");
            _statusText.text = LocalizationMgr.Pick(
                "3 ta tizim slayderini YASHIL zonaga (60%–85%) keltirib, tugmani bosing:",
                "Align all 3 buses into the GREEN safe zone (60%–85%) and hit OVERRIDE:");

            _root.SetActive(true);
            _root.transform.SetAsLastSibling();
        }

        private void Update()
        {
            if (!IsOpen) return;
            _timeRemaining -= Time.unscaledDeltaTime;
            _timerText.text = $"{Mathf.Max(0f, _timeRemaining):F1}s";

            bool allGreen = true;
            for (int i = 0; i < 3; i++)
            {
                float v = _sliders[i] != null ? _sliders[i].value : 0f;
                bool ok = v >= 0.58f && v <= 0.86f;
                if (!ok) allGreen = false;
                if (_valTexts[i] != null)
                {
                    _valTexts[i].text = ok
                        ? $"{Mathf.RoundToInt(v * 100f)}% (OK)"
                        : $"{Mathf.RoundToInt(v * 100f)}% (60-85% kerak)";
                    _valTexts[i].color = ok ? new Color(0.28f, 0.96f, 0.58f) : new Color(1f, 0.55f, 0.35f);
                }
            }

            if (_overrideBtnImg != null)
            {
                _overrideBtnImg.color = allGreen
                    ? new Color(0.12f, 0.68f, 0.40f, 0.98f)
                    : new Color(0.45f, 0.20f, 0.22f, 0.92f);
            }
            if (_overrideBtnText != null)
            {
                _overrideBtnText.text = allGreen
                    ? LocalizationMgr.Pick("QAYTA ULASH — BARQARORLASHTIRISH!", "ENGAGE OVERRIDE — STABILIZE!")
                    : LocalizationMgr.Pick("Slayderlarni 60–85% ga qo'ying...", "Set all sliders to 60–85%...");
            }

            if (_timeRemaining <= 0f)
            {
                _root.SetActive(false);
                _onComplete?.Invoke(false);
            }
        }

        private void HandleOverrideClicked()
        {
            for (int i = 0; i < 3; i++)
            {
                float v = _sliders[i] != null ? _sliders[i].value : 0f;
                if (v < 0.58f || v > 0.86f) return;
            }
            _root.SetActive(false);
            _onComplete?.Invoke(true);
        }

        private static Slider CreateSlider(RectTransform parent, Vector2 aMin, Vector2 aMax, Sprite pill)
        {
            var go = new GameObject("Slider", typeof(RectTransform), typeof(Slider));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var bgGo = new GameObject("Bg", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(rt, false);
            var bgRt = bgGo.GetComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0f, 0.2f);
            bgRt.anchorMax = new Vector2(1f, 0.8f);
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            var bgImg = bgGo.GetComponent<Image>();
            if (pill != null) { bgImg.sprite = pill; bgImg.type = Image.Type.Sliced; }
            bgImg.color = new Color(0.14f, 0.18f, 0.26f, 1f);

            // Green target marker (58%..86%)
            var zoneGo = new GameObject("SafeZone", typeof(RectTransform), typeof(Image));
            zoneGo.transform.SetParent(bgRt, false);
            var zRt = zoneGo.GetComponent<RectTransform>();
            zRt.anchorMin = new Vector2(0.58f, 0f);
            zRt.anchorMax = new Vector2(0.86f, 1f);
            zRt.offsetMin = Vector2.zero;
            zRt.offsetMax = Vector2.zero;
            zoneGo.GetComponent<Image>().color = new Color(0.16f, 0.86f, 0.48f, 0.42f);

            var fillArea = new GameObject("FillArea", typeof(RectTransform));
            fillArea.transform.SetParent(rt, false);
            var faRt = fillArea.GetComponent<RectTransform>();
            faRt.anchorMin = new Vector2(0f, 0.25f);
            faRt.anchorMax = new Vector2(1f, 0.75f);
            faRt.offsetMin = Vector2.zero;
            faRt.offsetMax = Vector2.zero;

            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(faRt, false);
            var fRt = fillGo.GetComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero;
            fRt.anchorMax = Vector2.one;
            fRt.offsetMin = Vector2.zero;
            fRt.offsetMax = Vector2.zero;
            fillGo.GetComponent<Image>().color = new Color(0.22f, 0.82f, 0.98f, 0.85f);

            var handleArea = new GameObject("HandleArea", typeof(RectTransform));
            handleArea.transform.SetParent(rt, false);
            var haRt = handleArea.GetComponent<RectTransform>();
            haRt.anchorMin = Vector2.zero;
            haRt.anchorMax = Vector2.one;
            haRt.offsetMin = new Vector2(10f, 0f);
            haRt.offsetMax = new Vector2(-10f, 0f);

            var handleGo = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handleGo.transform.SetParent(handleArea.transform, false);
            var hRt = handleGo.GetComponent<RectTransform>();
            hRt.sizeDelta = new Vector2(20f, 24f);
            var hImg = handleGo.GetComponent<Image>();
            if (pill != null) { hImg.sprite = pill; hImg.type = Image.Type.Sliced; }
            hImg.color = Color.white;

            var sl = go.GetComponent<Slider>();
            sl.fillRect = fRt;
            sl.handleRect = hRt;
            sl.targetGraphic = hImg;
            sl.direction = Slider.Direction.LeftToRight;
            sl.minValue = 0f;
            sl.maxValue = 1f;
            return sl;
        }

        private static Text CreateText(
            RectTransform parent, Font font, string name,
            Vector2 aMin, Vector2 aMax, int size, TextAnchor align, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            Vector2 mid = (aMin + aMax) * 0.5f;
            Vector2 half = (aMax - aMin) * 0.5f;
            rt.anchorMin = mid - half * 2f;
            rt.anchorMax = mid + half * 2f;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.localScale = new Vector3(0.5f, 0.5f, 1f);

            var t = go.GetComponent<Text>();
            t.font = font;
            t.fontSize = Mathf.RoundToInt(size * 2.90f);
            t.fontStyle = FontStyle.Bold;
            t.alignment = align;
            t.color = color;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            return t;
        }
    }
}
