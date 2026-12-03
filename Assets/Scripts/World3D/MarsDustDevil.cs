using System;
using UnityEngine;
using MarsOutpost.Gameplay;

namespace MarsOutpost.World3D
{
    /// <summary>
    /// Living Martian Dust Devil vortex roaming Jezero Crater:
    /// swirls red Martian sand, brushes dust onto solar arrays when crossing them,
    /// and shakes the camera mildly if passing right near the astronaut.
    /// </summary>
    public class MarsDustDevil : MonoBehaviour
    {
        public event Action OnSolarArrayDusted;

        private Transform _vortexRoot;
        private readonly Transform[] _rings = new Transform[5];
        private ParticleSystem _dustSwirl;
        private float _orbitAngle = 0.8f;
        private float _solarWarnCooldown;
        private float _shakeCooldown;
        private bool _built;

        private Transform _astronaut;
        private HybridCameraController _camCtrl;
        private OutpostResourceSystem _resources;

        public void Initialize(Transform astro, HybridCameraController cam, OutpostResourceSystem res)
        {
            _astronaut = astro;
            _camCtrl = cam;
            _resources = res;
            EnsureBuilt();
        }

        private void Start()
        {
            EnsureBuilt();
        }

        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;

            var root = new GameObject("JezeroDustDevilVortex");
            root.transform.SetParent(transform, false);
            _vortexRoot = root.transform;

            var dustMat = new Material(Shader.Find("Standard"));
            dustMat.SetFloat("_Mode", 2f); // Fade / transparent
            dustMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            dustMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            dustMat.SetInt("_ZWrite", 0);
            dustMat.DisableKeyword("_ALPHATEST_ON");
            dustMat.EnableKeyword("_ALPHABLEND_ON");
            dustMat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            dustMat.renderQueue = 3000;
            dustMat.color = new Color(0.84f, 0.44f, 0.26f, 0.14f);

            // 5 stacked funnel rings widening upward for dramatic tornado silhouette
            for (int i = 0; i < _rings.Length; i++)
            {
                float h = 1.2f + i * 3.1f;
                float rad = Mathf.Lerp(1.6f, 6.2f, i / (float)(_rings.Length - 1));
                var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                ring.name = $"DevilRing_{i}";
                ring.transform.SetParent(_vortexRoot, false);
                ring.transform.localPosition = new Vector3(0f, h, 0f);
                ring.transform.localScale = new Vector3(rad, 1.35f, rad * 0.82f);
                var c = ring.GetComponent<Collider>();
                if (c != null) Destroy(c);
                var r = ring.GetComponent<Renderer>();
                if (r != null)
                {
                    r.sharedMaterial = dustMat;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                _rings[i] = ring.transform;
            }

            // Swirling ochre dust particles spiraling upward
            var psGo = new GameObject("DustDevilParticles");
            psGo.transform.SetParent(_vortexRoot, false);
            _dustSwirl = psGo.AddComponent<ParticleSystem>();
            var main = _dustSwirl.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3.5f, 7.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.8f, 2.2f);
            main.startColor = new Color(0.86f, 0.48f, 0.28f, 0.48f);

            var shape = _dustSwirl.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 16f;
            shape.radius = 1.4f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var em = _dustSwirl.emission;
            em.rateOverTime = 36f;

            var vel = _dustSwirl.velocityOverLifetime;
            vel.enabled = true;
            vel.orbitalY = new ParticleSystem.MinMaxCurve(4.5f);

            var psRend = psGo.GetComponent<ParticleSystemRenderer>();
            if (psRend != null)
            {
                psRend.renderMode = ParticleSystemRenderMode.Billboard;
                psRend.sharedMaterial = CreateSoftParticleMaterial();
            }
        }

        private static Material CreateSoftParticleMaterial()
        {
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < 64; y++)
            {
                for (int x = 0; x < 64; x++)
                {
                    float dx = (x - 31.5f) / 31.5f;
                    float dy = (y - 31.5f) / 31.5f;
                    float d = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    float a = d * d * (3f - 2f * d);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Particles/Standard Unlit") ?? Shader.Find("Standard");
            var mat = new Material(shader);
            mat.mainTexture = tex;
            mat.color = Color.white;
            return mat;
        }

        private void Update()
        {
            if (!_built || _vortexRoot == null) return;

            _orbitAngle += Time.deltaTime * 0.11f;
            float x = Mathf.Cos(_orbitAngle) * 34f + Mathf.Sin(_orbitAngle * 2.3f) * 10f;
            float z = Mathf.Sin(_orbitAngle * 0.85f) * 38f;
            float y = MarsTerrainBuilder.SampleHeight(x, z);
            _vortexRoot.position = Vector3.Lerp(_vortexRoot.position, new Vector3(x, y, z), Time.deltaTime * 2.5f);

            for (int i = 0; i < _rings.Length; i++)
            {
                if (_rings[i] == null) continue;
                _rings[i].Rotate(Vector3.up, (260f - i * 28f) * Time.deltaTime, Space.Self);
                float wobble = Mathf.Sin(Time.time * 2.6f + i * 0.9f) * 0.35f;
                _rings[i].localPosition = new Vector3(wobble, 1.2f + i * 3.1f, Mathf.Cos(Time.time * 2.1f + i) * 0.25f);
            }

            if (_solarWarnCooldown > 0f) _solarWarnCooldown -= Time.deltaTime;
            if (_shakeCooldown > 0f) _shakeCooldown -= Time.deltaTime;

            // If Dust Devil sweeps close to the Solar Array (approx X: -4..14, Z: -26..-14), coat panels gently
            if (_resources != null)
            {
                float solarDist = Vector2.Distance(new Vector2(x, z), new Vector2(4f, -20f));
                if (solarDist < 12.5f)
                {
                    _resources.solarDust = Mathf.Clamp01(_resources.solarDust + Time.deltaTime * 0.045f);
                    if (_solarWarnCooldown <= 0f)
                    {
                        _solarWarnCooldown = 28f;
                        _resources.dustDevilsWeathered++;
                        OnSolarArrayDusted?.Invoke();
                    }
                }
            }

            if (_astronaut != null && _camCtrl != null)
            {
                float astroDist = Vector3.Distance(_astronaut.position, _vortexRoot.position);
                if (astroDist < 11.5f && _shakeCooldown <= 0f)
                {
                    _shakeCooldown = 4.5f;
                    _camCtrl.TriggerCameraShake(0.14f, 0.35f);
                }
            }
        }
    }
}
