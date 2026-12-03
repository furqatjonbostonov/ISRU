using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using MarsOutpost.Data;

namespace MarsOutpost.UI
{
    public static class CommanderLeaderboardStore
    {
        private const string PrefKey = "MarsOutpost_Top5_v1";

        [Serializable]
        public class LeaderboardEntry
        {
            public string name;
            public int score;
            public int sols;
            public int science;
            public int stars;
            public string date;
        }

        [Serializable]
        private class LeaderboardList
        {
            public List<LeaderboardEntry> entries = new List<LeaderboardEntry>();
        }

        public static List<LeaderboardEntry> GetTopEntries()
        {
            string json = PlayerPrefs.GetString(PrefKey, "");
            if (string.IsNullOrEmpty(json)) return new List<LeaderboardEntry>();
            try
            {
                var wrapper = JsonUtility.FromJson<LeaderboardList>(json);
                return wrapper != null && wrapper.entries != null ? wrapper.entries : new List<LeaderboardEntry>();
            }
            catch
            {
                return new List<LeaderboardEntry>();
            }
        }

        public static void RecordRun(string cadetName, int score, int sols, int science, int stars)
        {
            var list = GetTopEntries();
            string cleanName = string.IsNullOrWhiteSpace(cadetName) ? "KADET" : cadetName.Trim().ToUpperInvariant();
            if (cleanName.Length > 18) cleanName = cleanName.Substring(0, 18);

            list.Add(new LeaderboardEntry
            {
                name = cleanName,
                score = Mathf.Max(0, score),
                sols = Mathf.Max(1, sols),
                science = Mathf.Clamp(science, 0, 100),
                stars = Mathf.Clamp(stars, 1, 5),
                date = DateTime.Now.ToString("MM/dd HH:mm")
            });

            list.Sort((a, b) =>
            {
                int cmp = b.score.CompareTo(a.score);
                if (cmp != 0) return cmp;
                return b.science.CompareTo(a.science);
            });

            if (list.Count > 5)
                list.RemoveRange(5, list.Count - 5);

            var wrapper = new LeaderboardList { entries = list };
            PlayerPrefs.SetString(PrefKey, JsonUtility.ToJson(wrapper));
            PlayerPrefs.Save();
        }

        public static string FormatLeaderboardSummary(bool isUz)
        {
            var list = GetTopEntries();
            if (list.Count == 0)
            {
                return isUz
                    ? "REKORDLAR TAXTASI: Hozircha natija yo'q."
                    : "TOP COMMANDERS LEADERBOARD: No records yet.";
            }

            var sb = new System.Text.StringBuilder();
            sb.AppendLine(isUz
                ? "<b>TOP-5 MARS KOMANDIRLARI REKORDI:</b>"
                : "<b>TOP-5 MARS COMMANDERS LEADERBOARD:</b>");

            for (int i = 0; i < list.Count; i++)
            {
                var e = list[i];
                string starsStr = new string('*', e.stars).Replace("*", "\u2605");
                sb.AppendLine($"#{i + 1} <b>{e.name}</b> — {e.score} pts • {starsStr} (Sol {e.sols}/7, Ilm {e.science}%)");
            }
            return sb.ToString().TrimEnd();
        }
    }

    public class MissionPhotoCapturer : MonoBehaviour
    {
        private Image _flashOverlay;
        private bool _capturing;

        public void Build(Transform canvasTransform)
        {
            if (_flashOverlay != null) return;
            var go = new GameObject("PhotoFlashOverlay", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(canvasTransform, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            _flashOverlay = go.GetComponent<Image>();
            _flashOverlay.color = new Color(1f, 1f, 1f, 0f);
            _flashOverlay.raycastTarget = false;
        }

        public void CaptureMarsPhoto(string cadetName, int sol, Action<string> onSaved)
        {
            if (_capturing) return;
            StartCoroutine(CaptureRoutine(cadetName, sol, onSaved));
        }

        private IEnumerator CaptureRoutine(string cadetName, int sol, Action<string> onSaved)
        {
            _capturing = true;
            yield return new WaitForEndOfFrame();

            int w = Screen.width;
            int h = Screen.height;
            Texture2D tex = null;
            string savedPath = "";

            try
            {
                tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                StampTelemetryBar(tex, cadetName, sol);
                tex.Apply();

                byte[] png = tex.EncodeToPNG();
                string dir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
                    dir = Application.persistentDataPath;

                string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                savedPath = Path.Combine(dir, $"Mars_Photo_Sol{sol}_{stamp}.png");
                File.WriteAllBytes(savedPath, png);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[MarsPhoto] Capture error: " + ex.Message);
            }
            finally
            {
                if (tex != null) Destroy(tex);
            }

            // Camera shutter flash fade
            if (_flashOverlay != null)
            {
                _flashOverlay.transform.SetAsLastSibling();
                float t = 0f;
                while (t < 0.35f)
                {
                    t += Time.unscaledDeltaTime;
                    float a = Mathf.Lerp(0.85f, 0f, t / 0.35f);
                    _flashOverlay.color = new Color(1f, 0.98f, 0.95f, a);
                    yield return null;
                }
                _flashOverlay.color = new Color(1f, 1f, 1f, 0f);
            }

            _capturing = false;
            onSaved?.Invoke(savedPath);
        }

        private static void StampTelemetryBar(Texture2D tex, string cadetName, int sol)
        {
            int w = tex.width;
            int h = tex.height;
            int barH = Mathf.Clamp(Mathf.RoundToInt(h * 0.065f), 34, 68);
            if (barH >= h) return;

            var bg = new Color32(10, 18, 34, 235);
            var gold = new Color32(249, 115, 22, 255);
            var barPixels = new Color32[w * barH];
            for (int y = 0; y < barH; y++)
            {
                Color32 c = y >= barH - 3 ? gold : bg;
                for (int x = 0; x < w; x++)
                    barPixels[y * w + x] = c;
            }
            tex.SetPixels32(0, 0, w, barH, barPixels);

            string cmd = string.IsNullOrWhiteSpace(cadetName) ? "KADET" : cadetName.Trim().ToUpperInvariant();
            string line = $"NASA/JPL JEZERO CRATER * SOL {sol}/7 * CMD {cmd} * {DateTime.Now:yyyy-MM-dd HH:mm}";
            int scale = Mathf.Max(2, barH / 16);
            DrawBitmapString(tex, line, 18, (barH - 7 * scale) / 2, scale, new Color32(226, 240, 255, 255));
        }

        private static void DrawBitmapString(Texture2D tex, string text, int startX, int startY, int scale, Color32 col)
        {
            int x = startX;
            int maxW = tex.width;
            int maxH = tex.height;
            for (int i = 0; i < text.Length; i++)
            {
                byte[] glyph = GetGlyph(text[i]);
                for (int gx = 0; gx < 5; gx++)
                {
                    byte bits = glyph[gx];
                    for (int gy = 0; gy < 7; gy++)
                    {
                        if ((bits & (1 << gy)) == 0) continue;
                        int pyBase = startY + (6 - gy) * scale;
                        int pxBase = x + gx * scale;
                        for (int sy = 0; sy < scale; sy++)
                        {
                            for (int sx = 0; sx < scale; sx++)
                            {
                                int px = pxBase + sx;
                                int py = pyBase + sy;
                                if (px >= 0 && px < maxW && py >= 0 && py < maxH)
                                    tex.SetPixel(px, py, col);
                            }
                        }
                    }
                }
                x += 6 * scale;
            }
        }

        private static byte[] GetGlyph(char c)
        {
            switch (c)
            {
                case 'A': return new byte[] { 0x7E, 0x09, 0x09, 0x09, 0x7E };
                case 'B': return new byte[] { 0x7F, 0x49, 0x49, 0x49, 0x36 };
                case 'C': return new byte[] { 0x3E, 0x41, 0x41, 0x41, 0x22 };
                case 'D': return new byte[] { 0x7F, 0x41, 0x41, 0x22, 0x1C };
                case 'E': return new byte[] { 0x7F, 0x49, 0x49, 0x49, 0x41 };
                case 'F': return new byte[] { 0x7F, 0x09, 0x09, 0x09, 0x01 };
                case 'G': return new byte[] { 0x3E, 0x41, 0x49, 0x49, 0x3A };
                case 'H': return new byte[] { 0x7F, 0x08, 0x08, 0x08, 0x7F };
                case 'I': return new byte[] { 0x00, 0x41, 0x7F, 0x41, 0x00 };
                case 'J': return new byte[] { 0x20, 0x40, 0x41, 0x3F, 0x01 };
                case 'K': return new byte[] { 0x7F, 0x08, 0x14, 0x22, 0x41 };
                case 'L': return new byte[] { 0x7F, 0x40, 0x40, 0x40, 0x40 };
                case 'M': return new byte[] { 0x7F, 0x02, 0x0C, 0x02, 0x7F };
                case 'N': return new byte[] { 0x7F, 0x04, 0x08, 0x10, 0x7F };
                case 'O': return new byte[] { 0x3E, 0x41, 0x41, 0x41, 0x3E };
                case 'P': return new byte[] { 0x7F, 0x09, 0x09, 0x09, 0x06 };
                case 'Q': return new byte[] { 0x3E, 0x41, 0x51, 0x21, 0x5E };
                case 'R': return new byte[] { 0x7F, 0x09, 0x19, 0x29, 0x46 };
                case 'S': return new byte[] { 0x46, 0x49, 0x49, 0x49, 0x31 };
                case 'T': return new byte[] { 0x01, 0x01, 0x7F, 0x01, 0x01 };
                case 'U': return new byte[] { 0x3F, 0x40, 0x40, 0x40, 0x3F };
                case 'V': return new byte[] { 0x1F, 0x20, 0x40, 0x20, 0x1F };
                case 'W': return new byte[] { 0x3F, 0x40, 0x38, 0x40, 0x3F };
                case 'X': return new byte[] { 0x63, 0x14, 0x08, 0x14, 0x63 };
                case 'Y': return new byte[] { 0x07, 0x08, 0x70, 0x08, 0x07 };
                case 'Z': return new byte[] { 0x61, 0x51, 0x49, 0x45, 0x43 };
                case '0': return new byte[] { 0x3E, 0x51, 0x49, 0x45, 0x3E };
                case '1': return new byte[] { 0x00, 0x42, 0x7F, 0x40, 0x00 };
                case '2': return new byte[] { 0x42, 0x61, 0x51, 0x49, 0x46 };
                case '3': return new byte[] { 0x21, 0x41, 0x45, 0x4B, 0x31 };
                case '4': return new byte[] { 0x18, 0x14, 0x12, 0x7F, 0x10 };
                case '5': return new byte[] { 0x27, 0x45, 0x45, 0x45, 0x39 };
                case '6': return new byte[] { 0x3C, 0x4A, 0x49, 0x49, 0x30 };
                case '7': return new byte[] { 0x01, 0x71, 0x09, 0x05, 0x03 };
                case '8': return new byte[] { 0x36, 0x49, 0x49, 0x49, 0x36 };
                case '9': return new byte[] { 0x06, 0x49, 0x49, 0x29, 0x1E };
                case '/': return new byte[] { 0x20, 0x10, 0x08, 0x04, 0x02 };
                case '-': return new byte[] { 0x08, 0x08, 0x08, 0x08, 0x08 };
                case ':': return new byte[] { 0x00, 0x36, 0x36, 0x00, 0x00 };
                case '*': return new byte[] { 0x14, 0x08, 0x3E, 0x08, 0x14 };
                default: return new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00 };
            }
        }
    }
}
