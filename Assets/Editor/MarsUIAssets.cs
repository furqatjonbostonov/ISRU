#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

namespace MarsOutpost.Editor
{
    /// <summary>
    /// Procedurally generates crisp anti-aliased rounded UI sprites (9-sliced)
    /// and clean kid-friendly vector-style icons into Assets/Generated/UI/.
    /// </summary>
    public static class MarsUIAssets
    {
        private const string Dir = "Assets/Resources/UI";

        public static Sprite RoundedCardSprite { get; private set; }
        public static Sprite RoundedPillSprite { get; private set; }
        public static Sprite IconPower { get; private set; }
        public static Sprite IconLife { get; private set; }
        public static Sprite IconShield { get; private set; }
        public static Sprite IconScience { get; private set; }
        public static Sprite IconRover { get; private set; }
        public static Sprite IconCamera { get; private set; }
        public static Sprite IconInfo { get; private set; }

        public static void EnsureAllGenerated()
        {
            Directory.CreateDirectory(Dir);

            RoundedCardSprite = CreateRoundedRectSprite("UI_RoundedCard.png", 512, 256, 36, new Vector4(44, 44, 44, 44));
            RoundedPillSprite = CreateRoundedRectSprite("UI_RoundedPill.png", 512, 128, 60, new Vector4(62, 62, 62, 62));

            IconPower = CreatePowerIcon("Icon_Power.png");
            IconLife = CreateLifeIcon("Icon_Life.png");
            IconShield = CreateShieldIcon("Icon_Shield.png");
            IconScience = CreateScienceIcon("Icon_Science.png");
            IconRover = CreateRoverIcon("Icon_Rover.png");
            IconCamera = CreateCameraIcon("Icon_Camera.png");
            IconInfo = CreateInfoIcon("Icon_Info.png");

            ConfigureCertificateTextures();

            AssetDatabase.Refresh();
        }

        private static void ConfigureCertificateTextures()
        {
            string[] paths =
            {
                "Assets/Resources/Certificate/MarsCertBackground.png",
                "Assets/Resources/Certificate/MarsCommanderCrest.png"
            };

            foreach (string path in paths)
            {
                if (!File.Exists(path)) continue;
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                if (imp != null)
                {
                    imp.textureType = TextureImporterType.Default;
                    imp.maxTextureSize = 2048;
                    imp.mipmapEnabled = false;
                    imp.filterMode = FilterMode.Bilinear;
                    imp.wrapMode = TextureWrapMode.Clamp;
                    imp.alphaIsTransparency = true;
                    imp.textureCompression = TextureImporterCompression.Uncompressed;
                    imp.npotScale = TextureImporterNPOTScale.None;
                    imp.SaveAndReimport();
                }
            }
        }

        private static Sprite CreateRoundedRectSprite(string fileName, int width, int height, int radius, Vector4 border)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            float halfW = (width - 1) * 0.5f;
            float halfH = (height - 1) * 0.5f;
            float innerHalfW = width * 0.5f - radius;
            float innerHalfH = height * 0.5f - radius;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Abs(x - halfW) - innerHalfW);
                    float dy = Mathf.Max(0f, Mathf.Abs(y - halfH) - innerHalfH);
                    float dist = Mathf.Sqrt(dx * dx + dy * dy) - radius;
                    float alpha = Mathf.Clamp01(0.5f - dist * 0.9f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply();
            return SaveSprite(fileName, tex, border);
        }

        private static Sprite CreatePowerIcon(string fileName)
        {
            const int s = 64;
            var tex = ClearTex(s);
            // Lightning bolt polygon approximation using two triangles
            FillTri(tex, new Vector2(36, 58), new Vector2(16, 30), new Vector2(34, 30), Color.white);
            FillTri(tex, new Vector2(30, 34), new Vector2(48, 34), new Vector2(26, 6), Color.white);
            tex.Apply();
            return SaveSprite(fileName, tex, Vector4.zero);
        }

        private static Sprite CreateLifeIcon(string fileName)
        {
            const int s = 64;
            var tex = ClearTex(s);
            // O2 / Leaf-droplet shape
            FillCircle(tex, new Vector2(32, 24), 17f, Color.white);
            FillTri(tex, new Vector2(16, 28), new Vector2(48, 28), new Vector2(32, 56), Color.white);
            // Inner cut-out highlight
            FillCircle(tex, new Vector2(27, 25), 4.5f, new Color(1, 1, 1, 0));
            tex.Apply();
            return SaveSprite(fileName, tex, Vector4.zero);
        }

        private static Sprite CreateShieldIcon(string fileName)
        {
            const int s = 64;
            var tex = ClearTex(s);
            // Classic crisp heraldic shield
            FillRect(tex, 14, 28, 36, 26, Color.white);
            FillTri(tex, new Vector2(14, 28), new Vector2(50, 28), new Vector2(32, 6), Color.white);
            FillCircle(tex, new Vector2(32, 52), 4f, Color.white);
            tex.Apply();
            return SaveSprite(fileName, tex, Vector4.zero);
        }

        private static Sprite CreateScienceIcon(string fileName)
        {
            const int s = 64;
            var tex = ClearTex(s);
            // Flask / Beaker
            FillTri(tex, new Vector2(10, 10), new Vector2(54, 10), new Vector2(32, 42), Color.white);
            FillRect(tex, 25, 34, 14, 20, Color.white);
            FillRect(tex, 21, 52, 22, 5, Color.white);
            tex.Apply();
            return SaveSprite(fileName, tex, Vector4.zero);
        }

        private static Sprite CreateRoverIcon(string fileName)
        {
            const int s = 64;
            var tex = ClearTex(s);
            FillRect(tex, 12, 24, 40, 14, Color.white);
            FillRect(tex, 38, 38, 6, 12, Color.white);
            FillCircle(tex, new Vector2(41, 52), 5f, Color.white);
            FillCircle(tex, new Vector2(18, 17), 7f, Color.white);
            FillCircle(tex, new Vector2(32, 17), 7f, Color.white);
            FillCircle(tex, new Vector2(46, 17), 7f, Color.white);
            tex.Apply();
            return SaveSprite(fileName, tex, Vector4.zero);
        }

        private static Sprite CreateCameraIcon(string fileName)
        {
            const int s = 64;
            var tex = ClearTex(s);
            FillRect(tex, 10, 16, 44, 28, Color.white);
            FillRect(tex, 22, 44, 20, 7, Color.white);
            FillCircle(tex, new Vector2(32, 30), 8f, new Color(1, 1, 1, 0));
            FillCircle(tex, new Vector2(32, 30), 4f, Color.white);
            tex.Apply();
            return SaveSprite(fileName, tex, Vector4.zero);
        }

        private static Sprite CreateInfoIcon(string fileName)
        {
            const int s = 64;
            var tex = ClearTex(s);
            FillCircle(tex, new Vector2(32, 32), 24f, Color.white);
            FillRect(tex, 29, 16, 6, 20, new Color(1, 1, 1, 0));
            FillCircle(tex, new Vector2(32, 44), 3.8f, new Color(1, 1, 1, 0));
            tex.Apply();
            return SaveSprite(fileName, tex, Vector4.zero);
        }

        private static Texture2D ClearTex(int logicalSize)
        {
            int px = logicalSize * 8;
            var tex = new Texture2D(px, px, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            var cols = new Color[px * px];
            var whiteClear = new Color(1f, 1f, 1f, 0f);
            for (int i = 0; i < cols.Length; i++) cols[i] = whiteClear;
            tex.SetPixels(cols);
            return tex;
        }

        private static void FillCircle(Texture2D tex, Vector2 c, float r, Color col)
        {
            int px = tex.width;
            float scale = px / 64f;
            for (int y = 0; y < px; y++)
            {
                for (int x = 0; x < px; x++)
                {
                    Vector2 p = new Vector2((x + 0.5f) / scale, (y + 0.5f) / scale);
                    float dist = (Vector2.Distance(p, c) - r) * scale;
                    float cov = Mathf.Clamp01(0.5f - dist * 0.8f);
                    if (cov <= 0.001f) continue;
                    BlendPixel(tex, x, y, col, cov);
                }
            }
        }

        private static void FillRect(Texture2D tex, int rx, int ry, int rw, int rh, Color col)
        {
            int px = tex.width;
            float scale = px / 64f;
            int minX = Mathf.Max(0, Mathf.FloorToInt((rx - 1) * scale));
            int maxX = Mathf.Min(px - 1, Mathf.CeilToInt((rx + rw + 1) * scale));
            int minY = Mathf.Max(0, Mathf.FloorToInt((ry - 1) * scale));
            int maxY = Mathf.Min(px - 1, Mathf.CeilToInt((ry + rh + 1) * scale));
            float cx = rx + rw * 0.5f;
            float cy = ry + rh * 0.5f;
            float hx = rw * 0.5f;
            float hy = rh * 0.5f;

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float pxCoord = (x + 0.5f) / scale;
                    float pyCoord = (y + 0.5f) / scale;
                    float dx = (Mathf.Abs(pxCoord - cx) - hx) * scale;
                    float dy = (Mathf.Abs(pyCoord - cy) - hy) * scale;
                    float dist = Mathf.Max(dx, dy);
                    float cov = Mathf.Clamp01(0.5f - dist * 0.8f);
                    if (cov > 0.001f) BlendPixel(tex, x, y, col, cov);
                }
            }
        }

        private static void FillTri(Texture2D tex, Vector2 a, Vector2 b, Vector2 c, Color col)
        {
            int px = tex.width;
            float scale = px / 64f;
            for (int y = 0; y < px; y++)
            {
                for (int x = 0; x < px; x++)
                {
                    Vector2 p = new Vector2((x + 0.5f) / scale, (y + 0.5f) / scale);
                    float dist = SignedDistToTri(p, a, b, c) * scale;
                    float cov = Mathf.Clamp01(0.5f - dist * 0.8f);
                    if (cov > 0.001f) BlendPixel(tex, x, y, col, cov);
                }
            }
        }

        private static void BlendPixel(Texture2D tex, int x, int y, Color col, float cov)
        {
            Color cur = tex.GetPixel(x, y);
            if (col.a <= 0.01f)
            {
                cur.a *= (1f - cov);
                tex.SetPixel(x, y, cur);
            }
            else
            {
                float outA = Mathf.Max(cur.a, cov * col.a);
                tex.SetPixel(x, y, new Color(col.r, col.g, col.b, outA));
            }
        }

        private static float SignedDistToTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d = Mathf.Min(DistSeg(p, a, b), Mathf.Min(DistSeg(p, b, c), DistSeg(p, c, a)));
            return PointInTri(p, a, b, c) ? -d : d;
        }

        private static float DistSeg(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 pa = p - a;
            Vector2 ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(0.0001f, Vector2.Dot(ba, ba)));
            return (pa - ba * h).magnitude;
        }

        private static bool PointInTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = Sign(p, a, b);
            float d2 = Sign(p, b, c);
            float d3 = Sign(p, c, a);
            bool hasNeg = (d1 < 0) || (d2 < 0) || (d3 < 0);
            bool hasPos = (d1 > 0) || (d2 > 0) || (d3 > 0);
            return !(hasNeg && hasPos);
        }

        private static float Sign(Vector2 p1, Vector2 p2, Vector2 p3)
        {
            return (p1.x - p3.x) * (p2.y - p3.y) - (p2.x - p3.x) * (p1.y - p3.y);
        }

        private static Sprite SaveSprite(string fileName, Texture2D tex, Vector4 border)
        {
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            string path = $"{Dir}/{fileName}";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.spriteBorder = border;
                imp.mipmapEnabled = false;
                imp.filterMode = FilterMode.Bilinear;
                imp.alphaIsTransparency = true;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.npotScale = TextureImporterNPOTScale.None;
                imp.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
#endif
