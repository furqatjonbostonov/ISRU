using UnityEngine;
using UnityEngine.UI;
using MarsOutpost.Core;
using MarsOutpost.Data;

namespace MarsOutpost.UI
{
    /// <summary>
    /// Museum-grade Real-Time Sun-Earth-Mars Heliocentric Orbital Radar ([G] key):
    /// features glowing orbital tracks, dynamically moving floating planet badges (QUYOSH, YER, MARS),
    /// speed-of-light DSN telemetry beam, live CME shockwave test button, and a clear color legend.
    /// </summary>
    public class DeepSpaceRadarOverlay : MonoBehaviour
    {
        private MarsGameManager _gm;
        private GameObject _radarRoot;
        private RawImage _radarRaw;
        private RectTransform _radarMapContainer;
        private Texture2D _radarTex;

        private Text _titleText;
        private Text _closeText;
        private Text _distTitleText;
        private Text _distValText;
        private Text _delayValText;
        private Text _linkTitleText;
        private Text _linkBodyText;
        private Text _legendTitleText;
        private Text _legendBodyText;
        private Text _explainText;
        private Text _cmeTestBtnText;

        private RectTransform _sunLblRt;
        private RectTransform _earthLblRt;
        private RectTransform _marsLblRt;
        private Text _sunLblText;
        private Text _earthLblText;
        private Text _marsLblText;

        private float _cmeWaveTimer;
        private float _cmeRadius;
        private float _earthOrbit = 0.95f;
        private float _marsOrbit = 1.65f;
        private bool _isOpen;
        private bool _built;

        private const int TexSize = 512;
        private Color[] _pixels;

        public bool IsOpen => _isOpen;

        public void Initialize(MarsGameManager gm, Transform canvasTransform)
        {
            _gm = gm;
            if (_built || canvasTransform == null) return;
            _built = true;

            var cardSprite = Resources.Load<Sprite>("UI/UI_RoundedCard");
            var pillSprite = Resources.Load<Sprite>("UI/UI_RoundedPill");
            Font boldFont = Resources.Load<Font>("PlusJakartaSans-Bold") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Font regFont = Resources.Load<Font>("PlusJakartaSans-SemiBold") ?? boldFont;

            // Wide widescreen Radar Console Modal (zero overlap between title, map, and legend)
            _radarRoot = MakeBox("DeepSpaceOrbitalRadarModal", canvasTransform, 0.13f, 0.13f, 0.87f, 0.88f,
                new Color(0.03f, 0.055f, 0.12f, 0.97f), cardSprite);

            // Top Header Strip (y = 0.885 .. 0.975)
            _titleText = MakeText("RadarTitle", _radarRoot.transform,
                "NASA DEEP SPACE NETWORK  •  YER – MARS ORBITAL ALOQA RADARI",
                14, new Color(1f, 0.84f, 0.36f), TextAnchor.MiddleLeft, boldFont, 0.03f, 0.89f, 0.80f, 0.97f);

            var closeBtn = MakeButton("RadarCloseBtn", _radarRoot.transform, "Yopish [G]",
                0.83f, 0.895f, 0.97f, 0.965f, new Color(0.76f, 0.20f, 0.22f, 0.96f), pillSprite, boldFont, out _closeText);
            closeBtn.onClick.AddListener(Toggle);

            // Left Radar Map Viewport (strictly bounded inside 0.03..0.55 x 0.05..0.87)
            var mapPanel = MakeBox("RadarMapCard", _radarRoot.transform, 0.028f, 0.05f, 0.555f, 0.875f,
                new Color(0.02f, 0.04f, 0.085f, 0.98f), cardSprite);

            var squareSlot = new GameObject("RadarSquareSlot");
            squareSlot.transform.SetParent(mapPanel.transform, false);
            _radarMapContainer = squareSlot.AddComponent<RectTransform>();
            SetAnchors(_radarMapContainer, 0.03f, 0.03f, 0.97f, 0.97f);
            var fitter = squareSlot.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = 1f;
            _radarRaw = squareSlot.AddComponent<RawImage>();
            _radarRaw.raycastTarget = false;

            _radarTex = new Texture2D(TexSize, TexSize, TextureFormat.RGBA32, false);
            _radarTex.filterMode = FilterMode.Bilinear;
            _radarTex.wrapMode = TextureWrapMode.Clamp;
            _pixels = new Color[TexSize * TexSize];
            _radarRaw.texture = _radarTex;

            // Floating Dynamic Planet Tag Pills directly over the Radar square
            _sunLblRt = MakePlanetTag("TagSun", _radarMapContainer, "QUYOSH", new Color(0.45f, 0.28f, 0.05f, 0.88f), new Color(1f, 0.86f, 0.42f), boldFont, out _sunLblText);
            _earthLblRt = MakePlanetTag("TagEarth", _radarMapContainer, "YER (1.0 AU)", new Color(0.06f, 0.26f, 0.46f, 0.90f), new Color(0.55f, 0.90f, 1f), boldFont, out _earthLblText);
            _marsLblRt = MakePlanetTag("TagMars", _radarMapContainer, "MARS (SIZ!)", new Color(0.46f, 0.16f, 0.08f, 0.92f), new Color(1f, 0.68f, 0.48f), boldFont, out _marsLblText);

            // Right Telemetry & Clear Explanation Column (x = 0.57 .. 0.97)
            var distCard = MakeBox("DistCard", _radarRoot.transform, 0.572f, 0.65f, 0.972f, 0.875f,
                new Color(0.06f, 0.10f, 0.20f, 0.94f), cardSprite);
            _distTitleText = MakeText("DT", distCard.transform, "JONLI YER–MARS MASOFASI",
                10, new Color(0.68f, 0.80f, 0.96f), TextAnchor.MiddleLeft, boldFont, 0.05f, 0.72f, 0.95f, 0.94f);
            _distValText = MakeText("DV", distCard.transform, "225.4M km",
                20, new Color(0.38f, 0.92f, 1f), TextAnchor.MiddleLeft, boldFont, 0.05f, 0.36f, 0.95f, 0.72f);
            _delayValText = MakeText("DL", distCard.transform, "Signal kechikishi: 12 daq 31 son",
                12, new Color(1f, 0.82f, 0.36f), TextAnchor.MiddleLeft, boldFont, 0.05f, 0.08f, 0.95f, 0.36f);

            var linkCard = MakeBox("LinkCard", _radarRoot.transform, 0.572f, 0.44f, 0.972f, 0.635f,
                new Color(0.06f, 0.10f, 0.20f, 0.94f), cardSprite);
            _linkTitleText = MakeText("LT", linkCard.transform, "ALOQA HOLATI & RADIATSIYA",
                10, new Color(0.68f, 0.80f, 0.96f), TextAnchor.MiddleLeft, boldFont, 0.05f, 0.72f, 0.95f, 0.94f);
            _linkBodyText = MakeText("LB", linkCard.transform, "...",
                11, Color.white, TextAnchor.UpperLeft, regFont, 0.05f, 0.34f, 0.95f, 0.70f);
            var cmeBtn = MakeButton("CmePulseBtn", linkCard.transform, "Quyosh Bo'roni To'lqinini Ko'rish",
                0.05f, 0.08f, 0.95f, 0.31f, new Color(0.76f, 0.28f, 0.14f, 0.96f), pillSprite, boldFont, out _cmeTestBtnText);
            cmeBtn.onClick.AddListener(TriggerSolarCmePulse);

            var legCard = MakeBox("LegendCard", _radarRoot.transform, 0.572f, 0.175f, 0.972f, 0.425f,
                new Color(0.06f, 0.10f, 0.20f, 0.94f), cardSprite);
            _legendTitleText = MakeText("LegT", legCard.transform, "XARITADAGI BELGILAR (NIMA BU?)",
                10, new Color(1f, 0.84f, 0.36f), TextAnchor.MiddleLeft, boldFont, 0.05f, 0.76f, 0.95f, 0.94f);
            _legendBodyText = MakeText("LegB", legCard.transform, "",
                11, new Color(0.90f, 0.94f, 1f), TextAnchor.UpperLeft, regFont, 0.05f, 0.06f, 0.95f, 0.74f);

            var expCard = MakeBox("ExplainCard", _radarRoot.transform, 0.572f, 0.05f, 0.972f, 0.16f,
                new Color(0.05f, 0.16f, 0.24f, 0.92f), cardSprite);
            _explainText = MakeText("Exp", expCard.transform, "",
                10, new Color(0.76f, 0.96f, 1f), TextAnchor.MiddleLeft, regFont, 0.05f, 0.08f, 0.95f, 0.92f);

            _radarRoot.SetActive(false);
        }

        public void TriggerSolarCmePulse()
        {
            _cmeWaveTimer = 7.0f;
            _cmeRadius = 22f;
        }

        public void Toggle()
        {
            if (!_built) return;
            _isOpen = !_isOpen;
            if (_radarRoot != null)
            {
                _radarRoot.SetActive(_isOpen);
                if (_isOpen)
                {
                    _radarRoot.transform.SetAsLastSibling();
                    RenderRadarFrame();
                }
            }
        }

        public void Hide()
        {
            _isOpen = false;
            if (_radarRoot != null) _radarRoot.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_radarTex != null) Destroy(_radarTex);
        }

        private void Update()
        {
            if (!_built) return;
            bool playing = _gm != null && (_gm.Phase == GamePhase.Playing || _gm.Phase == GamePhase.DilemmaOpen);
            if (!playing && _isOpen) Hide();

            if (playing && Input.GetKeyDown(KeyCode.G))
                Toggle();

            if (!_isOpen) return;

            _earthOrbit += Time.deltaTime * 0.14f;
            _marsOrbit += Time.deltaTime * 0.074f;
            if (_cmeWaveTimer > 0f)
            {
                _cmeWaveTimer -= Time.deltaTime;
                _cmeRadius += Time.deltaTime * 58f;
                if (_cmeRadius > TexSize * 0.47f) _cmeRadius = 22f;
            }

            RenderRadarFrame();
        }

        private void RenderRadarFrame()
        {
            int c = TexSize / 2;
            Color bg = new Color(0.018f, 0.036f, 0.082f, 1f);
            for (int i = 0; i < _pixels.Length; i++) _pixels[i] = bg;

            // Subtle radar crosshairs & range circles
            Color axisCol = new Color(0.09f, 0.16f, 0.28f, 1f);
            DrawLine(20, c, TexSize - 20, c, axisCol);
            DrawLine(c, 20, c, TexSize - 20, axisCol);
            DrawCircleOutline(c, c, 65, axisCol);
            DrawCircleOutline(c, c, 226, axisCol);

            // Orbit rings: Earth (r=118), Mars (r=196)
            DrawCircleOutline(c, c, 118, new Color(0.20f, 0.50f, 0.86f, 0.9f));
            DrawCircleOutline(c, c, 196, new Color(0.84f, 0.36f, 0.18f, 0.9f));

            // CME Solar Storm Shockwave if active
            if (_cmeWaveTimer > 0f)
            {
                int cr = Mathf.RoundToInt(_cmeRadius);
                DrawCircleOutline(c, c, cr, new Color(1f, 0.42f, 0.18f, 0.95f));
                if (cr > 6) DrawCircleOutline(c, c, cr - 4, new Color(1f, 0.65f, 0.22f, 0.55f));
            }

            int earthX = c + Mathf.RoundToInt(Mathf.Cos(_earthOrbit) * 118f);
            int earthY = c + Mathf.RoundToInt(Mathf.Sin(_earthOrbit) * 118f);
            int marsX = c + Mathf.RoundToInt(Mathf.Cos(_marsOrbit) * 196f);
            int marsY = c + Mathf.RoundToInt(Mathf.Sin(_marsOrbit) * 196f);

            // Laser DSN link beam + 3 travelling light packets
            DrawLine(earthX, earthY, marsX, marsY, new Color(0.18f, 0.88f, 0.74f, 0.85f));
            for (int p = 0; p < 3; p++)
            {
                float pulseT = Mathf.Repeat(Time.time * 0.45f + p * 0.33f, 1f);
                int pktX = Mathf.RoundToInt(Mathf.Lerp(marsX, earthX, pulseT));
                int pktY = Mathf.RoundToInt(Mathf.Lerp(marsY, earthY, pulseT));
                DrawFilledCircle(pktX, pktY, 4, new Color(0.75f, 1f, 0.92f));
            }

            // Soft glows + crisp bodies: Sun, Earth, Mars
            DrawFilledCircle(c, c, 25, new Color(0.45f, 0.25f, 0.04f, 0.5f));
            DrawFilledCircle(c, c, 17, new Color(1f, 0.78f, 0.18f));
            DrawFilledCircle(earthX, earthY, 14, new Color(0.12f, 0.38f, 0.62f, 0.5f));
            DrawFilledCircle(earthX, earthY, 9, new Color(0.28f, 0.78f, 1f));
            DrawFilledCircle(marsX, marsY, 13, new Color(0.55f, 0.20f, 0.10f, 0.5f));
            DrawFilledCircle(marsX, marsY, 8, new Color(0.95f, 0.40f, 0.18f));

            _radarTex.SetPixels(_pixels);
            _radarTex.Apply(false);

            // Position moving floating labels cleanly above each celestial body
            PositionPlanetTag(_sunLblRt, c / (float)TexSize, c / (float)TexSize + 0.065f);
            PositionPlanetTag(_earthLblRt, earthX / (float)TexSize, earthY / (float)TexSize + 0.055f);
            PositionPlanetTag(_marsLblRt, marsX / (float)TexSize, marsY / (float)TexSize + 0.055f);

            // Authentic 1.0 AU vs 1.524 AU distance + light-time physics calculation
            float dPhi = _marsOrbit - _earthOrbit;
            float distAu = Mathf.Sqrt(1f + 1.524f * 1.524f - 2f * 1.524f * Mathf.Cos(dPhi));
            float distMkm = distAu * 149.6f;
            float delaySec = distMkm * 1e6f / 299792.458f;
            int min = Mathf.FloorToInt(delaySec / 60f);
            int sec = Mathf.FloorToInt(delaySec % 60f);

            UpdateAllTexts(distMkm, distAu, min, sec);
        }

        private void UpdateAllTexts(float distMkm, float distAu, int min, int sec)
        {
            if (_titleText != null)
                _titleText.text = LocalizationMgr.Pick("NASA DEEP SPACE NETWORK  •  YER – MARS ORBITAL RADARI", "NASA DEEP SPACE NETWORK  •  EARTH – MARS ORBITAL RADAR");
            if (_closeText != null)
                _closeText.text = LocalizationMgr.Pick("Yopish [G]", "Close [G]");

            if (_sunLblText != null) _sunLblText.text = LocalizationMgr.Pick("QUYOSH", "SUN");
            if (_earthLblText != null) _earthLblText.text = LocalizationMgr.Pick("YER (1.0 AU)", "EARTH (1.0 AU)");
            if (_marsLblText != null) _marsLblText.text = LocalizationMgr.Pick("MARS (JEZERO)", "MARS (JEZERO)");

            if (_distTitleText != null)
                _distTitleText.text = LocalizationMgr.Pick("JONLI YER–MARS MASOFASI", "LIVE EARTH–MARS DISTANCE");
            if (_distValText != null)
                _distValText.text = $"{distMkm:F1}M km  ({distAu:F2} AU)";
            if (_delayValText != null)
            {
                _delayValText.text = LocalizationMgr.Pick(
                    $"Radio kechikishi (1 tomon): {min} daq {sec:00} son",
                    $"One-way light delay: {min}m {sec:00}s");
            }

            bool cmeOn = _cmeWaveTimer > 0f;
            if (_linkTitleText != null)
                _linkTitleText.text = LocalizationMgr.Pick("ALOQA HOLATI & RADIATSIYA", "DSN LINK & SOLAR WEATHER");
            if (_linkBodyText != null)
            {
                _linkBodyText.text = cmeOn
                    ? LocalizationMgr.Pick(
                        "<color=#FF7E67>HOLAT: CME QUYOSH BO'RONI TO'LQINI!</color>\nYorug'lik tezligi: 300,000 km/s",
                        "<color=#FF7E67>STATUS: CME SOLAR STORM WAVE!</color>\nSignal speed: 300,000 km/s")
                    : LocalizationMgr.Pick(
                        "<color=#6CF5A8>HOLAT: ALOQA BARQAROR (GOLDSTONE DSN)</color>\nYorug'lik tezligi: 300,000 km/s",
                        "<color=#6CF5A8>STATUS: DSN LINK NOMINAL (GOLDSTONE)</color>\nSignal speed: 300,000 km/s");
            }
            if (_cmeTestBtnText != null)
                _cmeTestBtnText.text = LocalizationMgr.Pick("Quyosh Bo'roni To'lqinini Ko'rish", "Simulate Solar CME Shockwave");

            if (_legendTitleText != null)
                _legendTitleText.text = LocalizationMgr.Pick("XARITADAGI BELGILAR (NIMA BU?)", "ORBITAL MAP LEGEND");
            if (_legendBodyText != null)
            {
                _legendBodyText.text = LocalizationMgr.Pick(
                    "<color=#FFD25A>● Sariq markaz — QUYOSH:</color> Energiya va CME bo'roni manbai\n" +
                    "<color=#4CC9FF>● Moviy sayyora — YER:</color> NASA Boshqaruv Markazi (1.0 AU)\n" +
                    "<color=#FF784F>● Qizil sayyora — MARS:</color> Jezero Krateri Bazangiz (1.52 AU)\n" +
                    "<color=#5CF5CB>━━ Yashil chiziq:</color> Yerga ketayotgan lazer radio signali",
                    "<color=#FFD25A>● Gold center — SUN:</color> Solar light & CME radiation source\n" +
                    "<color=#4CC9FF>● Blue orb — EARTH:</color> NASA Mission Control DSN (1.0 AU)\n" +
                    "<color=#FF784F>● Red orb — MARS:</color> Jezero Crater Outpost (1.52 AU)\n" +
                    "<color=#5CF5CB>━━ Cyan beam:</color> Speed-of-light telemetry packet stream");
            }

            if (_explainText != null)
            {
                _explainText.text = LocalizationMgr.Pick(
                    "Nega bu muhim? Mars–Yer masofasi 55M–400M km gacha o'zgaradi — javob kelguncha ekipaj mustaqil qaror qilishi shart!",
                    "Why it matters: Earth & Mars drift 55M–400M km apart — crew must solve crises autonomously without waiting for Earth!");
            }
        }

        private static void PositionPlanetTag(RectTransform rt, float normX, float normY)
        {
            if (rt == null) return;
            float cx = Mathf.Clamp(normX, 0.14f, 0.86f);
            float cy = Mathf.Clamp(normY, 0.08f, 0.93f);
            rt.anchorMin = new Vector2(cx - 0.14f, cy - 0.032f);
            rt.anchorMax = new Vector2(cx + 0.14f, cy + 0.032f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private RectTransform MakePlanetTag(string name, Transform parent, string label, Color bgCol, Color txtCol, Font font, out Text lblText)
        {
            var pillSprite = Resources.Load<Sprite>("UI/UI_RoundedPill");
            var go = MakeBox(name, parent, 0.4f, 0.4f, 0.6f, 0.46f, bgCol, pillSprite);
            go.GetComponent<Image>().raycastTarget = false;
            lblText = MakeText("Txt", go.transform, label, 9, txtCol, TextAnchor.MiddleCenter, font, 0.04f, 0.05f, 0.96f, 0.95f);
            return go.GetComponent<RectTransform>();
        }

        private void DrawFilledCircle(int cx, int cy, int r, Color col)
        {
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                    if (dx * dx + dy * dy <= r * r)
                        SetPx(cx + dx, cy + dy, col);
        }

        private void DrawCircleOutline(int cx, int cy, int r, Color col)
        {
            int steps = Mathf.Max(96, r * 6);
            for (int i = 0; i < steps; i++)
            {
                float a = i / (float)steps * Mathf.PI * 2f;
                SetPx(cx + Mathf.RoundToInt(Mathf.Cos(a) * r), cy + Mathf.RoundToInt(Mathf.Sin(a) * r), col);
            }
        }

        private void DrawLine(int x0, int y0, int x1, int y1, Color col)
        {
            int steps = Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0));
            if (steps == 0) return;
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                SetPx(Mathf.RoundToInt(Mathf.Lerp(x0, x1, t)), Mathf.RoundToInt(Mathf.Lerp(y0, y1, t)), col);
            }
        }

        private void SetPx(int x, int y, Color col)
        {
            if (x >= 0 && x < TexSize && y >= 0 && y < TexSize)
            {
                if (col.a < 0.99f)
                {
                    Color dst = _pixels[y * TexSize + x];
                    _pixels[y * TexSize + x] = Color.Lerp(dst, new Color(col.r, col.g, col.b, 1f), col.a);
                }
                else
                {
                    _pixels[y * TexSize + x] = col;
                }
            }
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
            lblText = MakeText("Text", go.transform, label, 10, Color.white, TextAnchor.MiddleCenter, font, 0.04f, 0.06f, 0.96f, 0.94f);
            return btn;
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
            t.lineSpacing = 1.20f;
            t.alignment = align;
            t.color = col;
            t.raycastTarget = false;
            t.supportRichText = true;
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
