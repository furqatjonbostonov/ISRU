using UnityEngine;

namespace MarsOutpost.World3D
{
    /// <summary>
    /// Generates a sculpted Jezero Crater basin mesh with vertex colors so the outpost sits
    /// on a flat landing pad surrounded by walkable dunes, dig craters, and a Martian ridge.
    /// </summary>
    public static class MarsTerrainBuilder
    {
        public const float Size = 220f;
        public const int Resolution = 240;

        public static float SampleHeight(float x, float z)
        {
            float dist = Mathf.Sqrt(x * x + z * z);

            // Central flat mega-outpost basin (r <= 56m)
            float basinBlend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(56f, 74f, dist));

            // Natural undulating Martian dunes outside the main pad
            float dunes =
                Mathf.Sin(x * 0.065f + 0.4f) * Mathf.Cos(z * 0.06f) * 1.45f +
                Mathf.Sin((x + z) * 0.12f) * 0.55f;

            // Dramatic Jezero crater rim rising toward the horizon
            float rim = Mathf.Pow(Mathf.InverseLerp(74f, 108f, dist), 1.75f) * 19.5f;

            // Ice Mining Crater near (-50, 36)
            float iceDist = Vector2.Distance(new Vector2(x, z), new Vector2(-50f, 36f));
            float iceCrater = -Mathf.Exp(-(iceDist * iceDist) / 46f) * 2.5f +
                              Mathf.Exp(-Mathf.Pow(iceDist - 8.5f, 2f) / 6.5f) * 1.10f;

            // Regolith Dig Crater near (50, -32)
            float regDist = Vector2.Distance(new Vector2(x, z), new Vector2(50f, -32f));
            float regCrater = -Mathf.Exp(-(regDist * regDist) / 42f) * 2.2f +
                              Mathf.Exp(-Mathf.Pow(regDist - 8.0f, 2f) / 6.0f) * 1.00f;

            // Meteor Impact Crater near (44, 42)
            float metDist = Vector2.Distance(new Vector2(x, z), new Vector2(44f, 42f));
            float metCrater = -Mathf.Exp(-(metDist * metDist) / 34f) * 1.9f +
                              Mathf.Exp(-Mathf.Pow(metDist - 7.0f, 2f) / 5.0f) * 0.95f;

            return basinBlend * (dunes + rim) + iceCrater + regCrater + metCrater;
        }

        public static GameObject CreateTerrain(Transform parent)
        {
            var go = new GameObject("JezeroCraterTerrain");
            if (parent != null) go.transform.SetParent(parent, false);

            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            var mc = go.AddComponent<MeshCollider>();

            Mesh mesh = BuildMesh();
            mf.sharedMesh = mesh;
            mc.sharedMesh = mesh;

            var std = Shader.Find("Standard");
            var mat = new Material(std);
            mat.name = "MarsTerrainLitMat";
            mat.SetFloat("_Glossiness", 0.14f);
            mat.SetFloat("_Metallic", 0.02f);
            mat.mainTexture = GenerateTerrainTexture(2048);
            mr.sharedMaterial = mat;

            go.isStatic = true;
            return go;
        }

        private static Mesh BuildMesh()
        {
            int vertsPerSide = Resolution + 1;
            var vertices = new Vector3[vertsPerSide * vertsPerSide];
            var uvs = new Vector2[vertices.Length];
            var triangles = new int[Resolution * Resolution * 6];

            float half = Size * 0.5f;
            float step = Size / Resolution;

            for (int z = 0; z < vertsPerSide; z++)
            {
                for (int x = 0; x < vertsPerSide; x++)
                {
                    int idx = z * vertsPerSide + x;
                    float wx = -half + x * step;
                    float wz = -half + z * step;
                    float wy = SampleHeight(wx, wz);

                    vertices[idx] = new Vector3(wx, wy, wz);
                    uvs[idx] = new Vector2(x / (float)Resolution, z / (float)Resolution);
                }
            }

            int t = 0;
            for (int z = 0; z < Resolution; z++)
            {
                for (int x = 0; x < Resolution; x++)
                {
                    int bl = z * vertsPerSide + x;
                    int br = bl + 1;
                    int tl = bl + vertsPerSide;
                    int tr = tl + 1;

                    triangles[t++] = bl;
                    triangles[t++] = tl;
                    triangles[t++] = tr;

                    triangles[t++] = bl;
                    triangles[t++] = tr;
                    triangles[t++] = br;
                }
            }

            var mesh = new Mesh();
            mesh.name = "JezeroTerrainMesh";
            mesh.vertices = vertices;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Texture2D GenerateTerrainTexture(int texSize)
        {
            var tex = new Texture2D(texSize, texSize, TextureFormat.RGBA32, true);
            tex.name = "MarsJezeroAlbedo";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 16;
            tex.mipMapBias = -0.8f;

            float half = Size * 0.5f;
            for (int y = 0; y < texSize; y++)
            {
                for (int x = 0; x < texSize; x++)
                {
                    float wx = -half + (x / (float)(texSize - 1)) * Size;
                    float wz = -half + (y / (float)(texSize - 1)) * Size;
                    float h = SampleHeight(wx, wz);
                    float dist = Mathf.Sqrt(wx * wx + wz * wz);

                    // Multi-scale crisp noise + Martian wind ripples
                    float n = Mathf.PerlinNoise(wx * 0.18f + 10f, wz * 0.18f + 10f);
                    float fine = Mathf.PerlinNoise(wx * 1.15f + 40f, wz * 1.15f + 40f) * 0.16f;
                    float grain = Mathf.PerlinNoise(wx * 4.5f + 85f, wz * 4.5f + 85f) * 0.08f;
                    float ripple = Mathf.Sin(wx * 1.35f + wz * 0.65f + n * 3.0f) * 0.035f;

                    Color col = Color.Lerp(MarsPalette.TerrainBasin, MarsPalette.TerrainDune, n);
                    if (h > 2.2f)
                        col = Color.Lerp(col, MarsPalette.TerrainRim, Mathf.InverseLerp(2.2f, 9f, h));
                    else if (h < -0.5f)
                        col = Color.Lerp(col, MarsPalette.TerrainBasalt, Mathf.InverseLerp(-0.5f, -1.8f, h));

                    // Crisp outpost landing pad boundary & dusty central apron
                    if (dist < 54f)
                    {
                        col = Color.Lerp(col, MarsPalette.TerrainBasin * 1.05f, 0.28f);
                        if (dist > 51.0f && dist < 52.4f)
                            col *= 0.82f;
                    }

                    float detail = fine + grain + ripple - 0.10f;
                    col.r = Mathf.Clamp01(col.r + detail);
                    col.g = Mathf.Clamp01(col.g + detail * 0.65f);
                    col.b = Mathf.Clamp01(col.b + detail * 0.45f);
                    col.a = 1f;

                    tex.SetPixel(x, y, col);
                }
            }

            tex.Apply();
            return tex;
        }
    }
}
