using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using MarsOutpost.Core;
using MarsOutpost.Data;
using MarsOutpost.Gameplay;

namespace MarsOutpost.UI
{
    public class DataGlossaryModalUI : MonoBehaviour
    {
        public GameObject modalRoot;
        public Text titleText;
        public Text bodyText;
        public Text closeBtnText;

        private NasaDataClient _client;
        private bool _chartsBuilt;
        private RawImage _medaChartImg;
        private RawImage _donkiChartImg;
        private Text _medaHeaderText;
        private Text _medaLegendText;
        private Text _donkiHeaderText;
        private Text _donkiLegendText;
        private Texture2D _medaTex;
        private Texture2D _donkiTex;

        public void Show(NasaDataClient client)
        {
            _client = client;
            if (modalRoot != null)
            {
                modalRoot.SetActive(true);
                modalRoot.transform.SetAsLastSibling();
            }
            EnsureChartsBuilt();
            RenderContent();
        }

        public void Hide()
        {
            if (modalRoot != null) modalRoot.SetActive(false);
        }

        public void RefreshIfOpen()
        {
            if (modalRoot != null && modalRoot.activeSelf)
                RenderContent();
        }

        private void OnDestroy()
        {
            if (_medaTex != null) Destroy(_medaTex);
            if (_donkiTex != null) Destroy(_donkiTex);
        }

        private void EnsureChartsBuilt()
        {
            if (_chartsBuilt || modalRoot == null) return;
            _chartsBuilt = true;

            var cardSprite = Resources.Load<Sprite>("UI/UI_RoundedCard");

            // Re-anchor bodyText cleanly into the Right Column (preserving 2x supersampling)
            if (bodyText != null)
            {
                SetSupersampledAnchors(bodyText.rectTransform, 0.505f, 0.055f, 0.968f, 0.865f);
                bodyText.verticalOverflow = VerticalWrapMode.Truncate;
                bodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
            }

            // Left Top Chart Card: Perseverance MEDA Temperature Curve
            var medaCard = MakeBox("MedaChartCard", modalRoot.transform,
                0.03f, 0.475f, 0.485f, 0.865f, new Color(0.05f, 0.08f, 0.16f, 0.94f), cardSprite);
            _medaHeaderText = MakeChartText("MedaHeader", medaCard.transform,
                "NASA PERSEVERANCE MEDA • JEZERO HARORAT GRAFIGI (°C)",
                10, new Color(0.98f, 0.80f, 0.36f), TextAnchor.MiddleLeft, 0.04f, 0.84f, 0.96f, 0.96f);
            _medaChartImg = MakeRawChart("MedaRaw", medaCard.transform, 0.04f, 0.16f, 0.96f, 0.83f);
            _medaLegendText = MakeChartText("MedaLegend", medaCard.transform,
                "Sariq: Kunduz Max (-19°C)  |  Moviy: Tun Min (-82°C)  |  Qizil chiziq: -60°C Muzlash",
                9, new Color(0.76f, 0.84f, 0.96f), TextAnchor.MiddleCenter, 0.04f, 0.03f, 0.96f, 0.15f);

            // Left Bottom Chart Card: DONKI Solar Flare Radiation Bars
            var donkiCard = MakeBox("DonkiChartCard", modalRoot.transform,
                0.03f, 0.055f, 0.485f, 0.450f, new Color(0.05f, 0.08f, 0.16f, 0.94f), cardSprite);
            _donkiHeaderText = MakeChartText("DonkiHeader", donkiCard.transform,
                "NASA DONKI QUYOSH CHAQNASHLARI (SOLAR FLUX)",
                10, new Color(0.56f, 0.90f, 1f), TextAnchor.MiddleLeft, 0.04f, 0.84f, 0.96f, 0.96f);
            _donkiChartImg = MakeRawChart("DonkiRaw", donkiCard.transform, 0.04f, 0.16f, 0.96f, 0.83f);
            _donkiLegendText = MakeChartText("DonkiLegend", donkiCard.transform,
                "C-Class (Past)  •  M-Class (O'rta)  •  X-Class (Kuchli Radiatsiya!)",
                9, new Color(0.76f, 0.84f, 0.96f), TextAnchor.MiddleCenter, 0.04f, 0.03f, 0.96f, 0.15f);
        }

        private void RenderContent()
        {
            if (_client == null) return;

            if (titleText != null)
            {
                titleText.text = LocalizationMgr.Pick(
                    "NASA REAL DATA TELEMETRY & ILMIY LUG'AT",
                    "NASA REAL DATA TELEMETRY & SPACE GLOSSARY");
            }

            if (closeBtnText != null)
                closeBtnText.text = LocalizationMgr.Pick("Yopish", "Close");

            RenderCharts();

            var sb = new StringBuilder();
            sb.AppendLine(LocalizationMgr.Pick(
                $"<color=#FFD275><b>1. NASA DONKI Kosmik Ob-havo:</b></color> [{_client.StatusBadgeUz}]",
                $"<color=#FFD275><b>1. NASA DONKI Space Weather:</b></color> [{_client.StatusBadgeEn}]"));
            int maxEv = Mathf.Min(3, _client.Events.Count);
            for (int i = 0; i < maxEv; i++)
            {
                var ev = _client.Events[i];
                string note = LocalizationMgr.Pick(ev.noteUz, ev.noteEn);
                sb.AppendLine($"• <b>{ev.classType}</b> ({ev.peakTime}) — {note}");
            }

            sb.AppendLine();
            sb.AppendLine(LocalizationMgr.Pick(
                "<color=#74F2CE><b>2. NASA OSDR Biologiya Tadqiqotlari:</b></color>",
                "<color=#74F2CE><b>2. NASA OSDR Biology Findings:</b></color>"));
            int maxOsdr = Mathf.Min(2, _client.OsdrFindings.Count);
            for (int i = 0; i < maxOsdr; i++)
            {
                var f = _client.OsdrFindings[i];
                sb.AppendLine($"• <b>{LocalizationMgr.Pick(f.titleUz, f.titleEn)}:</b> {LocalizationMgr.Pick(f.summaryUz, f.summaryEn)}");
            }

            sb.AppendLine();
            sb.AppendLine(LocalizationMgr.Pick(
                "<color=#8FD3FF><b>3. Mars Perseverance MEDA (Jezero):</b></color>",
                "<color=#8FD3FF><b>3. Mars Perseverance MEDA (Jezero):</b></color>"));
            sb.AppendLine(LocalizationMgr.Pick(
                $"• Gravitatsiya: 0.38g | 1 Sol = {_client.MarsMeda.solDuration} | Radio kechikish: ~{_client.MarsMeda.oneWayCommDelayMinutes} daqiqa",
                $"• Gravity: 0.38g | 1 Sol = {_client.MarsMeda.solDuration} | Radio delay: ~{_client.MarsMeda.oneWayCommDelayMinutes} min"));

            sb.AppendLine();
            sb.AppendLine(LocalizationMgr.Pick(
                "<color=#FFAD66><b>4. Kosmik Lug'at:</b></color>",
                "<color=#FFAD66><b>4. Kid-Friendly Glossary:</b></color>"));
            int maxGloss = Mathf.Min(4, _client.GlossaryTerms.Count);
            for (int i = 0; i < maxGloss; i++)
            {
                var g = _client.GlossaryTerms[i];
                sb.AppendLine($"• <b>{g.term}:</b> {LocalizationMgr.Pick(g.descUz, g.descEn)}");
            }

            if (bodyText != null)
                bodyText.text = sb.ToString();
        }

        private void RenderCharts()
        {
            var gm = FindObjectOfType<MarsGameManager>();
            var res = FindObjectOfType<OutpostResourceSystem>();
            int curSol = gm != null ? Mathf.Clamp(gm.CurrentSol, 1, MarsGameManager.MaxSols) : 1;
            float shield = res != null ? res.shielding : 75f;

            if (_medaHeaderText != null)
            {
                _medaHeaderText.text = LocalizationMgr.Pick(
                    $"PERSEVERANCE MEDA HARORAT GRAFIGI (HOZIR: SOL {curSol})",
                    $"PERSEVERANCE MEDA TEMPERATURE TELEMETRY (ACTIVE: SOL {curSol})");
            }
            if (_medaLegendText != null)
            {
                _medaLegendText.text = LocalizationMgr.Pick(
                    "Sariq: Kunduz Max  |  Moviy: Tun Min  |  Qizil: -60°C Muzlash",
                    "Gold: Day Max  |  Cyan: Night Min  |  Red: -60°C Pipe Freeze");
            }
            if (_donkiHeaderText != null)
            {
                _donkiHeaderText.text = LocalizationMgr.Pick(
                    $"NASA DONKI RADIATSIYA OQIMI  •  QALQON: {shield:0}%",
                    $"NASA DONKI SOLAR FLARE FLUX  •  SHIELD: {shield:0}%");
            }
            if (_donkiLegendText != null)
            {
                _donkiLegendText.text = LocalizationMgr.Pick(
                    "Yashil: C-Class  |  Sariq: M-Class  |  Qizil: X-Class Bo'ron",
                    "Green: C-Class  |  Amber: M-Class  |  Red: X-Class Storm");
            }

            DrawMedaTemperatureChart(curSol);
            DrawDonkiFlareChart(shield);
        }

        private void DrawMedaTemperatureChart(int activeSol)
        {
            const int W = 560, H = 220;
            if (_medaTex == null)
            {
                _medaTex = new Texture2D(W, H, TextureFormat.RGBA32, false);
                _medaTex.filterMode = FilterMode.Bilinear;
                _medaTex.wrapMode = TextureWrapMode.Clamp;
                if (_medaChartImg != null) _medaChartImg.texture = _medaTex;
            }

            Color[] px = new Color[W * H];
            Color bg = new Color(0.04f, 0.07f, 0.14f, 1f);
            for (int i = 0; i < px.Length; i++) px[i] = bg;

            Color grid = new Color(0.14f, 0.21f, 0.34f, 1f);
            for (int g = 1; g < 5; g++) DrawLine(px, W, H, 18, H * g / 5, W - 14, H * g / 5, grid, 1);

            // -60C freeze danger line (range mapped: -95C .. -10C)
            int freezeY = TempToY(-60f, H);
            for (int x = 18; x < W - 14; x += 14)
                DrawLine(px, W, H, x, freezeY, Mathf.Min(W - 14, x + 7), freezeY, new Color(0.90f, 0.28f, 0.28f, 0.85f), 2);

            int n = 7;
            var maxPts = new Vector2[n];
            var minPts = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                var w = _client.GetWeatherForSol(i + 1);
                float tMax = w != null ? w.tempMaxC : -24f;
                float tMin = w != null ? w.tempMinC : -78f;
                float pxX = Mathf.Lerp(32f, W - 26f, i / (float)(n - 1));
                maxPts[i] = new Vector2(pxX, TempToY(tMax, H));
                minPts[i] = new Vector2(pxX, TempToY(tMin, H));

                // Sol vertical tick + highlight active Sol
                bool isActive = (i + 1) == activeSol;
                DrawLine(px, W, H, (int)pxX, 14, (int)pxX, H - 12, isActive ? new Color(0.95f, 0.82f, 0.35f, 0.55f) : grid, isActive ? 3 : 1);
            }

            for (int i = 0; i < n - 1; i++)
            {
                DrawLine(px, W, H, (int)maxPts[i].x, (int)maxPts[i].y, (int)maxPts[i + 1].x, (int)maxPts[i + 1].y, new Color(1f, 0.74f, 0.24f), 3);
                DrawLine(px, W, H, (int)minPts[i].x, (int)minPts[i].y, (int)minPts[i + 1].x, (int)minPts[i + 1].y, new Color(0.28f, 0.84f, 1f), 3);
            }

            for (int i = 0; i < n; i++)
            {
                DrawDot(px, W, H, (int)maxPts[i].x, (int)maxPts[i].y, 5, new Color(1f, 0.85f, 0.40f));
                DrawDot(px, W, H, (int)minPts[i].x, (int)minPts[i].y, 5, new Color(0.42f, 0.92f, 1f));
            }

            _medaTex.SetPixels(px);
            _medaTex.Apply(false);
        }

        private void DrawDonkiFlareChart(float shieldPct)
        {
            const int W = 560, H = 220;
            if (_donkiTex == null)
            {
                _donkiTex = new Texture2D(W, H, TextureFormat.RGBA32, false);
                _donkiTex.filterMode = FilterMode.Bilinear;
                _donkiTex.wrapMode = TextureWrapMode.Clamp;
                if (_donkiChartImg != null) _donkiChartImg.texture = _donkiTex;
            }

            Color[] px = new Color[W * H];
            Color bg = new Color(0.04f, 0.07f, 0.14f, 1f);
            for (int i = 0; i < px.Length; i++) px[i] = bg;

            Color grid = new Color(0.14f, 0.21f, 0.34f, 1f);
            for (int g = 1; g < 4; g++) DrawLine(px, W, H, 18, H * g / 4, W - 14, H * g / 4, grid, 1);

            // Shield threshold line
            int shieldY = (int)Mathf.Lerp(20f, H - 20f, Mathf.Clamp01(shieldPct / 100f));
            DrawLine(px, W, H, 18, shieldY, W - 14, shieldY, new Color(0.32f, 0.92f, 1f, 0.85f), 2);

            int bars = Mathf.Max(4, _client.Events.Count);
            bars = Mathf.Min(bars, 7);
            float step = (W - 70f) / bars;
            for (int i = 0; i < bars; i++)
            {
                string cls = i < _client.Events.Count ? (_client.Events[i].classType ?? "C1.0") : "C2.0";
                float mag = 0.28f;
                Color barCol = new Color(0.28f, 0.86f, 0.56f);
                if (cls.StartsWith("X", StringComparison.OrdinalIgnoreCase))
                {
                    mag = 0.90f;
                    barCol = new Color(0.96f, 0.28f, 0.32f);
                }
                else if (cls.StartsWith("M", StringComparison.OrdinalIgnoreCase))
                {
                    mag = 0.58f;
                    barCol = new Color(0.98f, 0.68f, 0.22f);
                }

                int x0 = (int)(36 + i * step);
                int x1 = x0 + (int)(step * 0.58f);
                int yTop = (int)Mathf.Lerp(24f, H - 18f, mag);
                FillRect(px, W, H, x0, 18, x1, yTop, barCol);
            }

            _donkiTex.SetPixels(px);
            _donkiTex.Apply(false);
        }

        private static int TempToY(float tempC, int h)
        {
            float t = Mathf.InverseLerp(-95f, -10f, tempC);
            return (int)Mathf.Lerp(18f, h - 18f, t);
        }

        private static void FillRect(Color[] px, int w, int h, int x0, int y0, int x1, int y1, Color c)
        {
            for (int y = Mathf.Max(0, y0); y <= Mathf.Min(h - 1, y1); y++)
                for (int x = Mathf.Max(0, x0); x <= Mathf.Min(w - 1, x1); x++)
                    px[y * w + x] = c;
        }

        private static void DrawDot(Color[] px, int w, int h, int cx, int cy, int r, Color c)
        {
            for (int dy = -r; dy <= r; dy++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    if (dx * dx + dy * dy <= r * r)
                    {
                        int x = cx + dx, y = cy + dy;
                        if (x >= 0 && x < w && y >= 0 && y < h) px[y * w + x] = c;
                    }
                }
            }
        }

        private static void DrawLine(Color[] px, int w, int h, int x0, int y0, int x1, int y1, Color c, int thickness)
        {
            int steps = Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0));
            if (steps == 0) { DrawDot(px, w, h, x0, y0, thickness, c); return; }
            int r = Mathf.Max(0, thickness / 2);
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                int x = Mathf.RoundToInt(Mathf.Lerp(x0, x1, t));
                int y = Mathf.RoundToInt(Mathf.Lerp(y0, y1, t));
                DrawDot(px, w, h, x, y, r, c);
            }
        }

        private GameObject MakeBox(string name, Transform parent, float minX, float minY, float maxX, float maxY, Color col, Sprite sprite)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(minX, minY);
            rt.anchorMax = new Vector2(maxX, maxY);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var img = go.AddComponent<Image>();
            img.color = col;
            img.raycastTarget = false;
            if (sprite != null)
            {
                img.sprite = sprite;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 1.75f;
            }
            return go;
        }

        private RawImage MakeRawChart(string name, Transform parent, float minX, float minY, float maxX, float maxY)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(minX, minY);
            rt.anchorMax = new Vector2(maxX, maxY);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var raw = go.AddComponent<RawImage>();
            raw.color = Color.white;
            raw.raycastTarget = false;
            return raw;
        }

        private Text MakeChartText(string name, Transform parent, string content, int size, Color col, TextAnchor align, float minX, float minY, float maxX, float maxY)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.localScale = new Vector3(0.5f, 0.5f, 1f);
            SetSupersampledAnchors(rt, minX, minY, maxX, maxY);
            var t = go.AddComponent<Text>();
            t.font = bodyText != null && bodyText.font != null
                ? bodyText.font
                : (Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf"));
            t.text = content;
            t.fontSize = Mathf.RoundToInt(size * 2.90f);
            t.fontStyle = FontStyle.Bold;
            t.alignment = align;
            t.color = col;
            t.raycastTarget = false;
            t.supportRichText = true;
            return t;
        }

        private static void SetSupersampledAnchors(RectTransform rt, float minX, float minY, float maxX, float maxY)
        {
            if (rt == null) return;
            if (rt.localScale.x < 0.75f)
            {
                Vector2 aMin = new Vector2(minX, minY);
                Vector2 aMax = new Vector2(maxX, maxY);
                Vector2 aMid = (aMin + aMax) * 0.5f;
                Vector2 aHalf = (aMax - aMin) * 0.5f;
                rt.anchorMin = aMid - aHalf * 2f;
                rt.anchorMax = aMid + aHalf * 2f;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
            }
            else
            {
                rt.anchorMin = new Vector2(minX, minY);
                rt.anchorMax = new Vector2(maxX, maxY);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
            }
        }
    }
}
