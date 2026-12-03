#if UNITY_EDITOR
using System.IO;
using MarsOutpost.World3D;
using UnityEditor;
using UnityEngine;

namespace MarsOutpost.Editor
{
    /// <summary>
    /// Generates crisp seamless PBR albedo + tangent-space normal maps into Assets/Generated/Textures/
    /// with Trilinear filtering, 16x Anisotropy, and negative mip bias for sharp 3D detail at all distances.
    /// </summary>
    public static class MarsPbrTextures
    {
        private const string Dir = "Assets/Generated/Textures";
        private const string VersionStamp = "v3_ultra_crisp";

        public static Texture2D TerrainDetailAlbedo { get; private set; }
        public static Texture2D TerrainDetailNormal { get; private set; }
        public static Texture2D TerrainMacroNormal { get; private set; }
        public static Texture2D CeramicAlbedo { get; private set; }
        public static Texture2D CeramicNormal { get; private set; }
        public static Texture2D GoldTrimAlbedo { get; private set; }
        public static Texture2D GoldTrimNormal { get; private set; }
        public static Texture2D TechDeckAlbedo { get; private set; }
        public static Texture2D TechDeckNormal { get; private set; }
        public static Texture2D SolarCellAlbedo { get; private set; }
        public static Texture2D SolarCellNormal { get; private set; }
        public static Texture2D BasaltAlbedo { get; private set; }
        public static Texture2D BasaltNormal { get; private set; }

        public static void EnsureAllGenerated()
        {
            Directory.CreateDirectory(Dir);
            string stampPath = $"{Dir}/.stamp";
            bool needsRegen = !File.Exists(stampPath) || File.ReadAllText(stampPath) != VersionStamp;

            if (needsRegen)
            {
                BuildTerrainDetailMaps();
                BuildTerrainMacroNormal();
                BuildCeramicPanelMaps();
                BuildGoldTrimMaps();
                BuildTechDeckMaps();
                BuildSolarCellMaps();
                BuildBasaltRockMaps();
                File.WriteAllText(stampPath, VersionStamp);
                AssetDatabase.Refresh();
            }

            TerrainDetailAlbedo = LoadTex("TerrainDetail_Albedo.png");
            TerrainDetailNormal = LoadTex("TerrainDetail_Normal.png");
            TerrainMacroNormal  = LoadTex("TerrainMacro_Normal.png");
            CeramicAlbedo       = LoadTex("CeramicPanel_Albedo.png");
            CeramicNormal       = LoadTex("CeramicPanel_Normal.png");
            GoldTrimAlbedo      = LoadTex("GoldTrim_Albedo.png");
            GoldTrimNormal      = LoadTex("GoldTrim_Normal.png");
            TechDeckAlbedo      = LoadTex("TechDeck_Albedo.png");
            TechDeckNormal      = LoadTex("TechDeck_Normal.png");
            SolarCellAlbedo     = LoadTex("SolarCell_Albedo.png");
            SolarCellNormal     = LoadTex("SolarCell_Normal.png");
            BasaltAlbedo        = LoadTex("BasaltRock_Albedo.png");
            BasaltNormal        = LoadTex("BasaltRock_Normal.png");
        }

        private static Texture2D LoadTex(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}/{name}");

        private static float TileNoise(float u, float v, float scale)
        {
            // Seamless periodic noise approximation via 2D torus blending
            float a = Mathf.PerlinNoise(u * scale + 11.3f, v * scale + 7.1f);
            float b = Mathf.PerlinNoise((u - 1f) * scale + 11.3f, v * scale + 7.1f);
            float c = Mathf.PerlinNoise(u * scale + 11.3f, (v - 1f) * scale + 7.1f);
            float d = Mathf.PerlinNoise((u - 1f) * scale + 11.3f, (v - 1f) * scale + 7.1f);
            float x0 = Mathf.Lerp(a, b, u);
            float x1 = Mathf.Lerp(c, d, u);
            return Mathf.Lerp(x0, x1, v);
        }

        private static void BuildTerrainDetailMaps()
        {
            const int s = 1024;
            var h = new float[s * s];
            var albedo = new Color[s * s];

            for (int y = 0; y < s; y++)
            {
                float v = y / (float)s;
                for (int x = 0; x < s; x++)
                {
                    float u = x / (float)s;
                    float ripple = Mathf.Sin((u * 6f + v * 2f) * Mathf.PI * 2f + TileNoise(u, v, 5f) * 2.4f) * 0.25f;
                    float grit = TileNoise(u, v, 24f) * 0.45f + TileNoise(u, v, 56f) * 0.30f;
                    float pebble = Mathf.Pow(TileNoise(u, v, 14f), 3.2f) * 0.65f;
                    float val = 0.5f + ripple * 0.28f + (grit - 0.38f) * 0.55f + pebble * 0.35f;
                    h[y * s + x] = val;

                    // Standard _DetailAlbedoMap multiplies around 0.5 (gamma) for crisp bright/dark grain
                    float shade = Mathf.Clamp(0.42f + (val - 0.5f) * 0.34f, 0.22f, 0.78f);
                    albedo[y * s + x] = new Color(shade, shade * 0.96f, shade * 0.92f, 1f);
                }
            }

            SaveColorPng("TerrainDetail_Albedo.png", s, s, albedo, true, true);
            SaveNormalFromHeight("TerrainDetail_Normal.png", s, s, h, 3.8f, true);
        }

        private static void BuildTerrainMacroNormal()
        {
            const int s = 1024;
            var h = new float[s * s];
            float size = MarsTerrainBuilder.Size;
            float half = size * 0.5f;

            for (int y = 0; y < s; y++)
            {
                float wz = -half + (y / (float)(s - 1)) * size;
                for (int x = 0; x < s; x++)
                {
                    float wx = -half + (x / (float)(s - 1)) * size;
                    float baseH = MarsTerrainBuilder.SampleHeight(wx, wz);
                    float fineRock = (Mathf.PerlinNoise(wx * 0.65f + 12f, wz * 0.65f + 19f) - 0.5f) * 0.10f;
                    h[y * s + x] = baseH * 0.10f + fineRock;
                }
            }

            SaveNormalFromHeight("TerrainMacro_Normal.png", s, s, h, 1.5f, false);
        }

        private static void BuildCeramicPanelMaps()
        {
            const int s = 512;
            var h = new float[s * s];
            var albedo = new Color[s * s];

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    // 2x2 crisp modular spacecraft hull panels with recessed seam grooves & corner fasteners
                    int px = x % 256;
                    int py = y % 256;
                    int distEdge = Mathf.Min(Mathf.Min(px, 255 - px), Mathf.Min(py, 255 - py));

                    float heightVal = 0.72f;
                    float shade = 0.985f;

                    if (distEdge <= 3)
                    {
                        heightVal = 0.15f;
                        shade = 0.80f;
                    }
                    else if (distEdge <= 6)
                    {
                        heightVal = Mathf.Lerp(0.25f, 0.72f, (distEdge - 3) / 3f);
                        shade = 0.93f;
                    }

                    // Corner rivets
                    int rx = Mathf.Min(Mathf.Abs(px - 18), Mathf.Abs(px - 238));
                    int ry = Mathf.Min(Mathf.Abs(py - 18), Mathf.Abs(py - 238));
                    float rDist = Mathf.Sqrt(rx * rx + ry * ry);
                    if (rDist < 4.5f)
                    {
                        heightVal = 0.90f;
                        shade = rDist > 3.2f ? 0.84f : 0.94f;
                    }

                    // Subtle ceramic brushed micro-grain
                    float grain = (Mathf.PerlinNoise(x * 0.25f, y * 0.08f) - 0.5f) * 0.025f;
                    h[y * s + x] = heightVal + grain;
                    float c = Mathf.Clamp01(shade + grain);
                    albedo[y * s + x] = new Color(c, c, Mathf.Clamp01(c + 0.01f), 1f);
                }
            }

            SaveColorPng("CeramicPanel_Albedo.png", s, s, albedo, true, true);
            SaveNormalFromHeight("CeramicPanel_Normal.png", s, s, h, 2.4f, true);
        }

        private static void BuildGoldTrimMaps()
        {
            const int s = 256;
            var h = new float[s * s];
            var albedo = new Color[s * s];

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    int py = y % 64;
                    float crinkle = Mathf.PerlinNoise(x * 0.12f, y * 0.12f) * 0.22f
                                  + Mathf.PerlinNoise(x * 0.45f, y * 0.45f) * 0.12f;
                    bool seam = py <= 2 || py >= 62;
                    h[y * s + x] = seam ? 0.15f : 0.58f + crinkle;
                    float c = seam ? 0.78f : Mathf.Clamp01(0.94f + (crinkle - 0.15f) * 0.35f);
                    albedo[y * s + x] = new Color(c, c * 0.97f, c * 0.90f, 1f);
                }
            }

            SaveColorPng("GoldTrim_Albedo.png", s, s, albedo, true, true);
            SaveNormalFromHeight("GoldTrim_Normal.png", s, s, h, 2.2f, true);
        }

        private static void BuildTechDeckMaps()
        {
            const int s = 512;
            var h = new float[s * s];
            var albedo = new Color[s * s];

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    int gx = x % 128;
                    int gy = y % 128;
                    int d = Mathf.Min(Mathf.Min(gx, 127 - gx), Mathf.Min(gy, 127 - gy));
                    bool diamond = ((x + y) % 32 < 4) && d > 8;

                    float heightVal = d <= 2 ? 0.12f : (diamond ? 0.84f : 0.65f);
                    float c = d <= 2 ? 0.65f : (diamond ? 1.0f : 0.90f);
                    h[y * s + x] = heightVal;
                    albedo[y * s + x] = new Color(c, c, c, 1f);
                }
            }

            SaveColorPng("TechDeck_Albedo.png", s, s, albedo, true, true);
            SaveNormalFromHeight("TechDeck_Normal.png", s, s, h, 2.5f, true);
        }

        private static void BuildSolarCellMaps()
        {
            const int s = 512;
            var h = new float[s * s];
            var albedo = new Color[s * s];

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    int cx = x % 128;
                    int cy = y % 64;
                    bool majorBar = cx <= 3 || cx >= 125 || cy <= 2 || cy >= 62;
                    bool fingerLine = (x % 16 == 0) && !majorBar;

                    if (majorBar)
                    {
                        h[y * s + x] = 0.25f;
                        albedo[y * s + x] = new Color(0.84f, 0.89f, 0.95f, 1f); // crisp metallic busbars
                    }
                    else if (fingerLine)
                    {
                        h[y * s + x] = 0.76f;
                        albedo[y * s + x] = new Color(0.70f, 0.80f, 0.92f, 1f);
                    }
                    else
                    {
                        h[y * s + x] = 0.70f;
                        albedo[y * s + x] = new Color(0.95f, 0.97f, 1.0f, 1f);
                    }
                }
            }

            SaveColorPng("SolarCell_Albedo.png", s, s, albedo, true, true);
            SaveNormalFromHeight("SolarCell_Normal.png", s, s, h, 2.8f, true);
        }

        private static void BuildBasaltRockMaps()
        {
            const int s = 512;
            var h = new float[s * s];
            var albedo = new Color[s * s];

            for (int y = 0; y < s; y++)
            {
                float v = y / (float)s;
                for (int x = 0; x < s; x++)
                {
                    float u = x / (float)s;
                    float strata = Mathf.Abs(TileNoise(u, v, 8f) - 0.5f) * 2f;
                    float crack = TileNoise(u, v, 20f);
                    float val = strata * 0.65f + crack * 0.35f;
                    h[y * s + x] = val;
                    float c = Mathf.Clamp01(0.76f + val * 0.32f);
                    albedo[y * s + x] = new Color(c, c * 0.94f, c * 0.90f, 1f);
                }
            }

            SaveColorPng("BasaltRock_Albedo.png", s, s, albedo, true, true);
            SaveNormalFromHeight("BasaltRock_Normal.png", s, s, h, 4.0f, true);
        }

        private static void SaveColorPng(string fileName, int w, int h, Color[] pixels, bool sRgb, bool repeat)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false, !sRgb);
            tex.SetPixels(pixels);
            tex.Apply();

            string path = $"{Dir}/{fileName}";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = TextureImporterType.Default;
                imp.sRGBTexture = sRgb;
                imp.mipmapEnabled = true;
                imp.mipMapBias = -0.85f;
                imp.filterMode = FilterMode.Trilinear;
                imp.anisoLevel = 16;
                imp.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.SaveAndReimport();
            }
        }

        private static void SaveNormalFromHeight(string fileName, int w, int h, float[] height, float strength, bool repeat)
        {
            var pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                int ym = repeat ? (y - 1 + h) % h : Mathf.Max(0, y - 1);
                int yp = repeat ? (y + 1) % h : Mathf.Min(h - 1, y + 1);
                for (int x = 0; x < w; x++)
                {
                    int xm = repeat ? (x - 1 + w) % w : Mathf.Max(0, x - 1);
                    int xp = repeat ? (x + 1) % w : Mathf.Min(w - 1, x + 1);

                    float dx = (height[y * w + xp] - height[y * w + xm]) * strength;
                    float dy = (height[yp * w + x] - height[ym * w + x]) * strength;

                    Vector3 n = new Vector3(-dx, -dy, 1f).normalized;
                    pixels[y * w + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            }

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
            tex.SetPixels(pixels);
            tex.Apply();

            string path = $"{Dir}/{fileName}";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = TextureImporterType.NormalMap;
                imp.convertToNormalmap = false;
                imp.mipmapEnabled = true;
                imp.mipMapBias = -0.85f;
                imp.filterMode = FilterMode.Trilinear;
                imp.anisoLevel = 16;
                imp.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.SaveAndReimport();
            }
        }
    }
}
#endif
