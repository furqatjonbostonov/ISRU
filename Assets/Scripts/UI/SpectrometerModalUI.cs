using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using MarsOutpost.Data;
using MarsOutpost.World3D;

namespace MarsOutpost.UI
{
    public class SpectrometerModalUI : MonoBehaviour
    {
        private GameObject _root;
        private Text _titleText;
        private Text _subtitleText;
        private Text _feedbackText;
        private Button _closeBtn;

        private readonly Button[] _barButtons = new Button[4];
        private readonly Image[] _barFills = new Image[4];
        private readonly RectTransform[] _barFillRts = new RectTransform[4];
        private readonly Text[] _barTitles = new Text[4];
        private readonly Text[] _barPercents = new Text[4];

        private readonly float[] _targetHeights = new float[4];
        private int _dominantIndex;
        private bool _answered;
        private Action<bool, string> _onResult;

        private static readonly string[] ElementCodes = { "H2O", "Fe2O3", "MgSO4", "SiO2" };
        private static readonly string[] WaveTags = { "486nm", "630nm", "532nm", "671nm" };
        private static readonly Color[] BarColors =
        {
            new Color(0.18f, 0.85f, 0.98f), // H2O Cyan
            new Color(0.96f, 0.45f, 0.20f), // Fe2O3 Mars Rust
            new Color(0.28f, 0.90f, 0.56f), // MgSO4 Sulfate
            new Color(0.72f, 0.46f, 0.98f), // SiO2 Silicate
        };

        public bool IsOpen => _root != null && _root.activeSelf;

        public void Build(Transform canvasTransform)
        {
            if (_root != null) return;

            var cardSprite = Resources.Load<Sprite>("UI/UI_RoundedCard");
            var pillSprite = Resources.Load<Sprite>("UI/UI_RoundedPill");
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var overlayGo = new GameObject("SpectrometerModalRoot", typeof(RectTransform), typeof(Image));
            overlayGo.transform.SetParent(canvasTransform, false);
            var ovRt = overlayGo.GetComponent<RectTransform>();
            ovRt.anchorMin = Vector2.zero;
            ovRt.anchorMax = Vector2.one;
            ovRt.offsetMin = Vector2.zero;
            ovRt.offsetMax = Vector2.zero;
            var ovImg = overlayGo.GetComponent<Image>();
            ovImg.color = new Color(0.01f, 0.03f, 0.07f, 0.65f);
            _root = overlayGo;

            var panelGo = new GameObject("SpectrometerPanel", typeof(RectTransform), typeof(Image));
            panelGo.transform.SetParent(_root.transform, false);
            var panelRt = panelGo.GetComponent<RectTransform>();
            panelRt.anchorMin = new Vector2(0.26f, 0.23f);
            panelRt.anchorMax = new Vector2(0.74f, 0.78f);
            panelRt.offsetMin = Vector2.zero;
            panelRt.offsetMax = Vector2.zero;
            var panelImg = panelGo.GetComponent<Image>();
            if (cardSprite != null) { panelImg.sprite = cardSprite; panelImg.type = Image.Type.Sliced; }
            panelImg.color = new Color(0.05f, 0.09f, 0.16f, 0.97f);

            // Title
            _titleText = CreateText(panelRt, font, "Title",
                new Vector2(0.04f, 0.83f), new Vector2(0.84f, 0.96f),
                17, FontStyle.Bold, TextAnchor.MiddleLeft, new Color(0.22f, 0.88f, 0.98f));

            // Close button
            var closeGo = new GameObject("CloseBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            closeGo.transform.SetParent(panelRt, false);
            var closeRt = closeGo.GetComponent<RectTransform>();
            closeRt.anchorMin = new Vector2(0.85f, 0.85f);
            closeRt.anchorMax = new Vector2(0.96f, 0.95f);
            closeRt.offsetMin = Vector2.zero;
            closeRt.offsetMax = Vector2.zero;
            var closeImg = closeGo.GetComponent<Image>();
            if (pillSprite != null) { closeImg.sprite = pillSprite; closeImg.type = Image.Type.Sliced; }
            closeImg.color = new Color(0.22f, 0.28f, 0.38f, 0.95f);
            _closeBtn = closeGo.GetComponent<Button>();
            _closeBtn.onClick.AddListener(HandleSkipClose);
            var closeLbl = CreateText(closeRt, font, "X", Vector2.zero, Vector2.one,
                13, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            closeLbl.text = "X";

            // Subtitle
            _subtitleText = CreateText(panelRt, font, "Subtitle",
                new Vector2(0.04f, 0.72f), new Vector2(0.96f, 0.83f),
                12, FontStyle.Normal, TextAnchor.MiddleLeft, new Color(0.82f, 0.88f, 0.95f));

            // 4 Interactive Spectral Columns
            float startX = 0.06f;
            float colW = 0.205f;
            float gap = 0.02f;

            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                float x0 = startX + i * (colW + gap);
                float x1 = x0 + colW;

                var btnGo = new GameObject("SpecCol_" + ElementCodes[i], typeof(RectTransform), typeof(Image), typeof(Button));
                btnGo.transform.SetParent(panelRt, false);
                var btnRt = btnGo.GetComponent<RectTransform>();
                btnRt.anchorMin = new Vector2(x0, 0.19f);
                btnRt.anchorMax = new Vector2(x1, 0.70f);
                btnRt.offsetMin = Vector2.zero;
                btnRt.offsetMax = Vector2.zero;
                var btnImg = btnGo.GetComponent<Image>();
                if (cardSprite != null) { btnImg.sprite = cardSprite; btnImg.type = Image.Type.Sliced; }
                btnImg.color = new Color(0.08f, 0.13f, 0.22f, 0.95f);

                var btn = btnGo.GetComponent<Button>();
                btn.onClick.AddListener(() => OnBarClicked(idx));
                _barButtons[i] = btn;

                // Meter well
                var wellGo = new GameObject("Well", typeof(RectTransform), typeof(Image));
                wellGo.transform.SetParent(btnRt, false);
                var wellRt = wellGo.GetComponent<RectTransform>();
                wellRt.anchorMin = new Vector2(0.18f, 0.24f);
                wellRt.anchorMax = new Vector2(0.82f, 0.86f);
                wellRt.offsetMin = Vector2.zero;
                wellRt.offsetMax = Vector2.zero;
                var wellImg = wellGo.GetComponent<Image>();
                if (pillSprite != null) { wellImg.sprite = pillSprite; wellImg.type = Image.Type.Sliced; }
                wellImg.color = new Color(0.03f, 0.05f, 0.10f, 0.98f);
                wellImg.raycastTarget = false;

                // Glowing fill bar
                var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
                fillGo.transform.SetParent(wellRt, false);
                var fillRt = fillGo.GetComponent<RectTransform>();
                fillRt.anchorMin = new Vector2(0.08f, 0.02f);
                fillRt.anchorMax = new Vector2(0.92f, 0.50f);
                fillRt.offsetMin = Vector2.zero;
                fillRt.offsetMax = Vector2.zero;
                var fillImg = fillGo.GetComponent<Image>();
                if (pillSprite != null) { fillImg.sprite = pillSprite; fillImg.type = Image.Type.Sliced; }
                fillImg.color = BarColors[i];
                fillImg.raycastTarget = false;

                _barFills[i] = fillImg;
                _barFillRts[i] = fillRt;

                _barPercents[i] = CreateText(btnRt, font, "Pct",
                    new Vector2(0.05f, 0.86f), new Vector2(0.95f, 0.98f),
                    11, FontStyle.Bold, TextAnchor.MiddleCenter, BarColors[i]);
                _barPercents[i].raycastTarget = false;

                _barTitles[i] = CreateText(btnRt, font, "Formula",
                    new Vector2(0.04f, 0.03f), new Vector2(0.96f, 0.23f),
                    11, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
                _barTitles[i].raycastTarget = false;
            }

            _feedbackText = CreateText(panelRt, font, "Feedback",
                new Vector2(0.04f, 0.04f), new Vector2(0.96f, 0.17f),
                13, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.98f, 0.85f, 0.35f));

            _root.SetActive(false);
        }

        public void OpenForCrystal(CrystalScanTarget crystal, Action<bool, string> onResult)
        {
            if (_root == null) return;
            StopAllCoroutines();

            _onResult = onResult;
            _answered = false;
            _dominantIndex = (crystal != null && crystal.yieldsWaterIce)
                ? 0
                : UnityEngine.Random.Range(1, 4);

            for (int i = 0; i < 4; i++)
            {
                _targetHeights[i] = i == _dominantIndex
                    ? UnityEngine.Random.Range(0.86f, 0.95f)
                    : UnityEngine.Random.Range(0.24f, 0.52f);
                if (_barButtons[i] != null) _barButtons[i].interactable = true;
            }

            RefreshLabels();
            _feedbackText.text = LocalizationMgr.Pick(
                "Eng baland spektral cho'qqini bosing (2x Bonus!)...",
                "Click the highest spectral peak for a 2x Science/Fuel Bonus!");
            _feedbackText.color = new Color(0.95f, 0.82f, 0.35f);

            _root.SetActive(true);
            _root.transform.SetAsLastSibling();
        }

        private void RefreshLabels()
        {
            _titleText.text = LocalizationMgr.Pick(
                "SUPERCAM LAZER SPEKTROMETRI • KIMYOVIY TAHLIL",
                "SUPERCAM LASER SPECTROMETER • CHEMICAL ANALYSIS");
            _subtitleText.text = LocalizationMgr.Pick(
                "Mars jinsidagi dominant kimyoviy element cho'qqisini aniqlang va bosing:",
                "Identify and click the dominant chemical emission peak in the scanned Mars rock:");

            string[] namesUz = { "H₂O (Muz)", "Fe₂O₃ (Temir)", "MgSO₄ (Sulfat)", "SiO₂ (Silikat)" };
            string[] namesEn = { "H₂O (Ice)", "Fe₂O₃ (Iron)", "MgSO₄ (Sulfate)", "SiO₂ (Silicate)" };

            for (int i = 0; i < 4; i++)
            {
                string elem = LocalizationMgr.Pick(namesUz[i], namesEn[i]);
                _barTitles[i].text = $"{elem}\n{WaveTags[i]}";
            }
        }

        private void OnBarClicked(int index)
        {
            if (_answered) return;
            _answered = true;
            for (int i = 0; i < 4; i++)
                if (_barButtons[i] != null) _barButtons[i].interactable = false;

            bool isCorrect = index == _dominantIndex;
            if (isCorrect)
            {
                _feedbackText.text = LocalizationMgr.Pick(
                    $"TASDIQLANDI ({ElementCodes[index]})! 2x BONUS: +8% Ilmiy • +5% Yoqilg'i!",
                    $"CONFIRMED ({ElementCodes[index]})! 2x BONUS: +8% Science • +5% Fuel!");
                _feedbackText.color = new Color(0.25f, 0.96f, 0.58f);
            }
            else
            {
                _feedbackText.text = LocalizationMgr.Pick(
                    $"Asosiy cho'qqi {ElementCodes[_dominantIndex]} edi. Standart signal qabul qilindi.",
                    $"Dominant peak was {ElementCodes[_dominantIndex]}. Standard telemetry logged.");
                _feedbackText.color = new Color(0.98f, 0.52f, 0.32f);
            }

            StartCoroutine(AutoCloseRoutine(isCorrect, ElementCodes[_dominantIndex]));
        }

        private void HandleSkipClose()
        {
            if (_answered) return;
            _answered = true;
            Close();
            _onResult?.Invoke(false, ElementCodes[_dominantIndex]);
        }

        private IEnumerator AutoCloseRoutine(bool isCorrect, string elem)
        {
            yield return new WaitForSecondsRealtime(0.95f);
            Close();
            _onResult?.Invoke(isCorrect, elem);
        }

        public void Close()
        {
            if (_root != null) _root.SetActive(false);
        }

        private void Update()
        {
            if (!IsOpen) return;

            for (int i = 0; i < 4; i++)
            {
                if (_barFillRts[i] == null) continue;
                float shimmer = Mathf.Sin(Time.unscaledTime * (4.2f + i * 0.9f) + i) * 0.03f;
                float h = Mathf.Clamp(_targetHeights[i] + shimmer, 0.15f, 0.98f);
                _barFillRts[i].anchorMax = new Vector2(0.92f, h);
                _barPercents[i].text = $"{Mathf.RoundToInt(h * 100f)}%";
            }
        }

        private static Text CreateText(
            RectTransform parent, Font font, string name,
            Vector2 aMin, Vector2 aMax, int size, FontStyle style,
            TextAnchor align, Color color)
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

            var txt = go.GetComponent<Text>();
            txt.font = font;
            txt.fontSize = Mathf.RoundToInt(size * 2.90f);
            txt.fontStyle = style;
            txt.alignment = align;
            txt.color = color;
            txt.verticalOverflow = VerticalWrapMode.Truncate;
            return txt;
        }
    }
}
