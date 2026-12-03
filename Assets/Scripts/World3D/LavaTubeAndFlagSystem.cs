using System;
using UnityEngine;
using MarsOutpost.Gameplay;
using MarsOutpost.UI;

namespace MarsOutpost.World3D
{
    public class LavaTubeAndFlagSystem : MonoBehaviour
    {
        private Transform _astronaut;
        private OutpostResourceSystem _resources;
        private SfxPlayer _sfx;
        private Action<string, string> _toast;
        private Action _refreshUi;
        private Func<bool> _canPlay;

        private Vector3 _cavePos;
        private bool _caveExplored;
        private Mesh _flagMesh;
        private Vector3[] _flagBaseVerts;
        private int _flagsPlanted;
        public Transform LatestFlagTransform { get; private set; }

        public void Initialize(
            Transform astronaut,
            OutpostResourceSystem res,
            SfxPlayer sfx,
            Action<string, string> toast,
            Action refreshUi,
            Func<bool> canPlay)
        {
            _astronaut = astronaut;
            _resources = res;
            _sfx = sfx;
            _toast = toast;
            _refreshUi = refreshUi;
            _canPlay = canPlay;

            BuildLavaTubeCave();
        }

        private void BuildLavaTubeCave()
        {
            float x = -34f;
            float z = -26f;
            float y = MarsTerrainBuilder.SampleHeight(x, z);
            _cavePos = new Vector3(x, y, z);

            var root = new GameObject("LavaTubeThermalVent");
            root.transform.SetParent(transform, false);
            root.transform.position = _cavePos;

            var basalt = new Material(Shader.Find("Standard")) { color = new Color(0.22f, 0.14f, 0.12f) };
            var ventGlow = new Material(Shader.Find("Standard")) { color = new Color(0.22f, 0.90f, 0.98f) };
            ventGlow.EnableKeyword("_EMISSION");
            ventGlow.SetColor("_EmissionColor", new Color(0.18f, 0.85f, 1f) * 1.6f);

            // Basalt cave arch
            for (int i = 0; i < 5; i++)
            {
                float ang = Mathf.Lerp(-68f, 68f, i / 4f) * Mathf.Deg2Rad;
                var rock = GameObject.CreatePrimitive(PrimitiveType.Cube);
                rock.transform.SetParent(root.transform, false);
                rock.transform.localPosition = new Vector3(Mathf.Sin(ang) * 3.1f, Mathf.Cos(ang) * 2.5f, 0f);
                rock.transform.localRotation = Quaternion.Euler(0f, i * 14f, -ang * Mathf.Rad2Deg);
                rock.transform.localScale = new Vector3(2.2f, 2.3f, 3.2f);
                rock.GetComponent<Renderer>().sharedMaterial = basalt;
            }

            // Thermal biosignature vent core
            var pool = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pool.transform.SetParent(root.transform, false);
            pool.transform.localPosition = new Vector3(0f, 0.15f, 0f);
            pool.transform.localScale = new Vector3(3.4f, 0.15f, 2.8f);
            pool.GetComponent<Renderer>().sharedMaterial = ventGlow;

            var ptLight = root.AddComponent<Light>();
            ptLight.type = LightType.Point;
            ptLight.color = new Color(0.20f, 0.88f, 1f);
            ptLight.intensity = 3.2f;
            ptLight.range = 12f;

            // Soft rising geothermal steam particles
            var steamGo = new GameObject("GeothermalSteamVfx");
            steamGo.transform.SetParent(root.transform, false);
            steamGo.transform.localPosition = new Vector3(0f, 0.4f, 0f);
            var ps = steamGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 3.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 2.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.8f);
            main.startColor = new Color(0.55f, 0.92f, 1f, 0.42f);
            var em = ps.emission;
            em.rateOverTime = 16f;
            var psr = steamGo.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                psr.renderMode = ParticleSystemRenderMode.Billboard;
                psr.sharedMaterial = CreateSoftSteamMaterial();
            }
        }

        public void PlantCeremonialFlag()
        {
            if (_flagsPlanted >= 3)
            {
                _toast?.Invoke(
                    "Maksimal 3 ta tarixiy Mars Bayrog'i o'rnatildi!",
                    "Maximum 3 ceremonial Mars Flags planted!");
                return;
            }

            Vector3 pos = _astronaut != null
                ? _astronaut.position + _astronaut.right * 1.4f + _astronaut.forward * 1.1f
                : new Vector3(0f, 0f, 14f);
            pos.y = MarsTerrainBuilder.SampleHeight(pos.x, pos.z);

            var root = new GameObject("CeremonialMarsFlag_" + _flagsPlanted);
            root.transform.position = pos;

            var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pole.transform.SetParent(root.transform, false);
            pole.transform.localPosition = new Vector3(0f, 1.85f, 0f);
            pole.transform.localScale = new Vector3(0.09f, 1.85f, 0.09f);
            pole.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Standard")) { color = new Color(0.88f, 0.90f, 0.94f) };

            var crossBar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            crossBar.transform.SetParent(root.transform, false);
            crossBar.transform.localPosition = new Vector3(0.75f, 3.55f, 0f);
            crossBar.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            crossBar.transform.localScale = new Vector3(0.05f, 0.78f, 0.05f);
            crossBar.GetComponent<Renderer>().sharedMaterial = pole.GetComponent<Renderer>().sharedMaterial;

            // Segmented waving cloth mesh
            var clothGo = new GameObject("WavingFlagCloth", typeof(MeshFilter), typeof(MeshRenderer));
            clothGo.transform.SetParent(root.transform, false);
            clothGo.transform.localPosition = new Vector3(0.06f, 2.55f, 0f);

            Mesh m = BuildFlagGridMesh(1.5f, 0.95f, 12, 6);
            clothGo.GetComponent<MeshFilter>().sharedMesh = m;
            var clothMat = new Material(Shader.Find("Standard"));
            clothMat.mainTexture = CreateMissionFlagTexture();
            clothMat.SetFloat("_Glossiness", 0.25f);
            clothGo.GetComponent<MeshRenderer>().sharedMaterial = clothMat;

            _flagMesh = m;
            _flagBaseVerts = m.vertices;
            _flagsPlanted++;
            LatestFlagTransform = root.transform;

            _sfx?.PlayQuestComplete();
            _resources?.ApplyDirectDelta(0f, 0f, 0f, 5f, 0f, 10f);
            _resources?.AddTimeCapsuleArtifact(
                "Mars yuzasiga O'zbekiston + NASA hamkorlik bayrog'i o'rnatildi!",
                "Planted Uzbekistan + NASA Ceremonial Flag on Mars surface!");
            _toast?.Invoke(
                "TARIXIY QADAM! Mars Bayrog'i o'rnatildi (+5% Ilmiy • +10% Kayfiyat)!",
                "HISTORIC MOMENT! Mars Flag planted (+5% Science • +10% Morale)!");
            _refreshUi?.Invoke();
        }

        private void Update()
        {
            // Animate latest flag cloth ripple in Martian breeze
            if (_flagMesh != null && _flagBaseVerts != null)
            {
                var verts = new Vector3[_flagBaseVerts.Length];
                for (int i = 0; i < verts.Length; i++)
                {
                    Vector3 v = _flagBaseVerts[i];
                    float pin = Mathf.Clamp01(v.x / 1.5f);
                    v.z += Mathf.Sin(Time.time * 5.2f - v.x * 4.5f) * 0.14f * pin;
                    v.y += Mathf.Cos(Time.time * 3.8f - v.x * 3.0f) * 0.04f * pin;
                    verts[i] = v;
                }
                _flagMesh.vertices = verts;
                _flagMesh.RecalculateNormals();
            }

            bool playing = _canPlay == null || _canPlay();
            if (!playing) return;

            if (Input.GetKeyDown(KeyCode.F))
                PlantCeremonialFlag();

            if (!_caveExplored && _astronaut != null)
            {
                float d = Vector3.Distance(_astronaut.position, _cavePos);
                if (d < 5.5f && Input.GetKeyDown(KeyCode.E))
                {
                    _caveExplored = true;
                    _sfx?.PlayQuestComplete();
                    _resources?.ApplyDirectDelta(0f, 0f, 0f, 16f, 0f, 8f);
                    _resources?.AddTimeCapsuleArtifact(
                        "Lava Tubasida Qadimiy Ekstremofil Biosignatura Topildi!",
                        "Discovered Extremophile Biosignatures in Mars Lava Tube!");
                    _toast?.Invoke(
                        "KASHFIYOT! Jezero G'orida Qadimiy Hayot Izlari Topildi (+16% Ilmiy)!",
                        "DISCOVERY! Ancient Biosignatures found in Jezero Lava Tube (+16% Science)!");
                    _refreshUi?.Invoke();
                }
            }
        }

        private static Mesh BuildFlagGridMesh(float w, float h, int segX, int segY)
        {
            var mesh = new Mesh();
            int vx = segX + 1;
            int vy = segY + 1;
            var verts = new Vector3[vx * vy];
            var uvs = new Vector2[vx * vy];
            var tris = new int[segX * segY * 12];

            for (int y = 0; y < vy; y++)
            {
                for (int x = 0; x < vx; x++)
                {
                    float u = x / (float)segX;
                    float v = y / (float)segY;
                    verts[y * vx + x] = new Vector3(u * w, v * h, 0f);
                    uvs[y * vx + x] = new Vector2(u, v);
                }
            }

            int ti = 0;
            for (int y = 0; y < segY; y++)
            {
                for (int x = 0; x < segX; x++)
                {
                    int a = y * vx + x;
                    int b = a + 1;
                    int c = a + vx;
                    int d = c + 1;
                    // Front + back double-sided tris so visible from all camera angles
                    tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                    tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
                    tris[ti++] = a; tris[ti++] = b; tris[ti++] = c;
                    tris[ti++] = b; tris[ti++] = d; tris[ti++] = c;
                }
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            return mesh;
        }

        private static Texture2D CreateMissionFlagTexture()
        {
            const int w = 96;
            const int h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++)
            {
                Color c;
                if (y >= 44) c = new Color(0.08f, 0.62f, 0.88f);      // Sky blue band
                else if (y >= 42) c = new Color(0.86f, 0.18f, 0.22f); // Red hairline
                else if (y >= 22) c = new Color(0.97f, 0.98f, 1.00f); // White center
                else if (y >= 20) c = new Color(0.86f, 0.18f, 0.22f); // Red hairline
                else c = new Color(0.14f, 0.68f, 0.34f);              // Emerald green band

                for (int x = 0; x < w; x++)
                {
                    // Gold crescent + star emblem on upper-left canton
                    if (y >= 47 && y <= 60 && x >= 8 && x <= 26)
                    {
                        float dx = x - 14f;
                        float dy = y - 53.5f;
                        float dOuter = Mathf.Sqrt(dx * dx + dy * dy);
                        float dInner = Mathf.Sqrt((dx - 2.4f) * (dx - 2.4f) + dy * dy);
                        if (dOuter <= 5.5f && dInner >= 4.2f)
                            c = new Color(0.98f, 0.84f, 0.25f);
                        else if (x >= 21 && x <= 24 && y >= 52 && y <= 55)
                            c = new Color(0.98f, 0.84f, 0.25f);
                    }
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return tex;
        }

        private static Material CreateSoftSteamMaterial()
        {
            var tex = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < 32; y++)
            {
                for (int x = 0; x < 32; x++)
                {
                    float d = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(x, y), new Vector2(15.5f, 15.5f)) / 15.5f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, d * d));
                }
            }
            tex.Apply();
            var mat = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Standard"));
            mat.mainTexture = tex;
            mat.color = Color.white;
            return mat;
        }
    }
}
