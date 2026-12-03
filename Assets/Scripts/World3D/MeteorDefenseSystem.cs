using System;
using System.Collections.Generic;
using UnityEngine;
using MarsOutpost.Gameplay;
using MarsOutpost.UI;

namespace MarsOutpost.World3D
{
    public class MeteorDefenseSystem : MonoBehaviour
    {
        private class IncomingMeteor
        {
            public GameObject go;
            public GameObject ringGo;
            public Vector3 targetPos;
            public Vector3 startPos;
            public float t;
            public float duration;
            public bool intercepted;
            public float turretShotAt;
        }

        private OutpostResourceSystem _resources;
        private HybridCameraController _cam;
        private SfxPlayer _sfx;
        private Action<string, string> _toast;
        private Action _refreshUi;
        private Func<bool> _canPlay;

        private Transform _turretHead;
        private LineRenderer _defenseBeam;
        private float _beamHideTimer;
        private float _autoShowerTimer = 68f;
        private Material _softParticleMat;
        private readonly List<IncomingMeteor> _meteors = new List<IncomingMeteor>();

        public void Initialize(
            OutpostResourceSystem res,
            HybridCameraController cam,
            SfxPlayer sfx,
            Action<string, string> toast,
            Action refreshUi,
            Func<bool> canPlay)
        {
            _resources = res;
            _cam = cam;
            _sfx = sfx;
            _toast = toast;
            _refreshUi = refreshUi;
            _canPlay = canPlay;

            _softParticleMat = CreateSoftParticleMaterial();
            BuildShieldTurret();
        }

        private void BuildShieldTurret()
        {
            var shieldGo = GameObject.Find("Module_ShieldTower");
            Vector3 basePos = shieldGo != null
                ? shieldGo.transform.position + Vector3.up * 6.4f
                : new Vector3(22f, MarsTerrainBuilder.SampleHeight(22f, 20f) + 6.4f, 20f);

            var root = new GameObject("ShieldPointDefenseTurret");
            root.transform.SetParent(transform, false);
            root.transform.position = basePos;

            var metal = new Material(Shader.Find("Standard")) { color = new Color(0.28f, 0.34f, 0.44f) };
            var glow = new Material(Shader.Find("Standard")) { color = new Color(0.20f, 0.88f, 1f) };
            glow.EnableKeyword("_EMISSION");
            glow.SetColor("_EmissionColor", new Color(0.20f, 0.90f, 1f) * 1.8f);

            var baseCyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            baseCyl.transform.SetParent(root.transform, false);
            baseCyl.transform.localScale = new Vector3(1.1f, 0.35f, 1.1f);
            Destroy(baseCyl.GetComponent<Collider>());
            baseCyl.GetComponent<Renderer>().sharedMaterial = metal;

            var head = new GameObject("TurretHead");
            head.transform.SetParent(root.transform, false);
            head.transform.localPosition = new Vector3(0f, 0.55f, 0f);
            _turretHead = head.transform;

            var dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dome.transform.SetParent(_turretHead, false);
            dome.transform.localScale = new Vector3(0.85f, 0.65f, 0.95f);
            Destroy(dome.GetComponent<Collider>());
            dome.GetComponent<Renderer>().sharedMaterial = glow;

            var barrel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            barrel.transform.SetParent(_turretHead, false);
            barrel.transform.localPosition = new Vector3(0f, 0.1f, 0.7f);
            barrel.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            barrel.transform.localScale = new Vector3(0.22f, 0.55f, 0.22f);
            Destroy(barrel.GetComponent<Collider>());
            barrel.GetComponent<Renderer>().sharedMaterial = metal;

            var beamGo = new GameObject("DefenseBeam");
            beamGo.transform.SetParent(root.transform, false);
            _defenseBeam = beamGo.AddComponent<LineRenderer>();
            _defenseBeam.useWorldSpace = true;
            _defenseBeam.positionCount = 2;
            _defenseBeam.startWidth = 0.22f;
            _defenseBeam.endWidth = 0.08f;
            var beamShader = Shader.Find("Sprites/Default");
            var beamMat = new Material(beamShader);
            beamMat.color = new Color(0.25f, 0.95f, 1f, 0.95f);
            _defenseBeam.material = beamMat;
            _defenseBeam.enabled = false;
        }

        public void TriggerMeteorShower(int count = 3)
        {
            for (int i = 0; i < count; i++)
            {
                float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                float rad = UnityEngine.Random.Range(18f, 44f);
                float tx = Mathf.Cos(angle) * rad;
                float tz = Mathf.Sin(angle) * rad + 8f;
                float ty = MarsTerrainBuilder.SampleHeight(tx, tz);
                Vector3 target = new Vector3(tx, ty, tz);
                Vector3 start = target + new Vector3(UnityEngine.Random.Range(-22f, 22f), 58f + i * 8f, UnityEngine.Random.Range(-18f, 18f));

                var mGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                mGo.name = "FallingMeteor";
                mGo.transform.position = start;
                mGo.transform.localScale = Vector3.one * 1.15f;
                Destroy(mGo.GetComponent<Collider>());
                var mMat = new Material(Shader.Find("Standard")) { color = new Color(1f, 0.42f, 0.12f) };
                mMat.EnableKeyword("_EMISSION");
                mMat.SetColor("_EmissionColor", new Color(1f, 0.48f, 0.14f) * 2.4f);
                mGo.GetComponent<Renderer>().sharedMaterial = mMat;

                var trail = mGo.AddComponent<ParticleSystem>();
                var tm = trail.main;
                tm.startLifetime = 0.55f;
                tm.startSpeed = 0.8f;
                tm.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
                tm.startColor = new Color(1f, 0.55f, 0.18f, 0.78f);
                var em = trail.emission;
                em.rateOverTime = 28f;
                var tr = mGo.GetComponent<ParticleSystemRenderer>();
                if (tr != null)
                {
                    tr.renderMode = ParticleSystemRenderMode.Billboard;
                    tr.sharedMaterial = _softParticleMat;
                }

                // Red ground warning ring
                var ringGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                ringGo.name = "MeteorWarningRing";
                ringGo.transform.position = target + Vector3.up * 0.08f;
                ringGo.transform.localScale = new Vector3(4.6f, 0.04f, 4.6f);
                Destroy(ringGo.GetComponent<Collider>());
                var rMat = new Material(Shader.Find("Standard"));
                rMat.SetFloat("_Mode", 2f);
                rMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                rMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                rMat.SetInt("_ZWrite", 0);
                rMat.EnableKeyword("_ALPHABLEND_ON");
                rMat.EnableKeyword("_EMISSION");
                rMat.renderQueue = 3000;
                rMat.color = new Color(1f, 0.18f, 0.14f, 0.36f);
                rMat.SetColor("_EmissionColor", new Color(1f, 0.22f, 0.15f) * 1.1f);
                ringGo.GetComponent<Renderer>().sharedMaterial = rMat;

                bool canIntercept = _resources != null && _resources.power >= 20f && (i < count - 1 || UnityEngine.Random.value < 0.72f);
                _meteors.Add(new IncomingMeteor
                {
                    go = mGo,
                    ringGo = ringGo,
                    targetPos = target,
                    startPos = start,
                    t = 0f,
                    duration = 2.6f + i * 0.55f,
                    intercepted = canIntercept,
                    turretShotAt = UnityEngine.Random.Range(0.55f, 0.78f)
                });
            }
        }

        private void Update()
        {
            bool playing = _canPlay == null || _canPlay();
            if (playing)
            {
                _autoShowerTimer -= Time.deltaTime;
                if (_autoShowerTimer <= 0f)
                {
                    _autoShowerTimer = 78f;
                    TriggerMeteorShower(2);
                    _toast?.Invoke(
                        "METEORIT YOMG'IRI! Qalqon Lazer Turreti faollashdi!",
                        "METEOR SHOWER INCOMING! Shield Point-Defense Turret active!");
                }
            }

            if (_beamHideTimer > 0f)
            {
                _beamHideTimer -= Time.deltaTime;
                if (_beamHideTimer <= 0f && _defenseBeam != null)
                    _defenseBeam.enabled = false;
            }

            for (int i = _meteors.Count - 1; i >= 0; i--)
            {
                var m = _meteors[i];
                m.t += Time.deltaTime / m.duration;

                Vector3 pos = Vector3.Lerp(m.startPos, m.targetPos, m.t);
                if (m.go != null) m.go.transform.position = pos;

                if (m.ringGo != null)
                {
                    float pulse = 3.8f + Mathf.Sin(Time.time * 12f) * 0.8f;
                    m.ringGo.transform.localScale = new Vector3(pulse, 0.04f, pulse);
                }

                if (_turretHead != null)
                {
                    Vector3 look = pos - _turretHead.position;
                    if (look.sqrMagnitude > 0.1f)
                        _turretHead.rotation = Quaternion.Slerp(_turretHead.rotation, Quaternion.LookRotation(look), Time.deltaTime * 8f);
                }

                if (m.intercepted && m.t >= m.turretShotAt)
                {
                    InterceptMeteor(m);
                    _meteors.RemoveAt(i);
                    continue;
                }

                if (m.t >= 1f)
                {
                    ImpactMeteor(m);
                    _meteors.RemoveAt(i);
                }
            }
        }

        private void InterceptMeteor(IncomingMeteor m)
        {
            Vector3 hitPos = m.go != null ? m.go.transform.position : Vector3.Lerp(m.startPos, m.targetPos, m.t);
            if (_defenseBeam != null && _turretHead != null)
            {
                _defenseBeam.enabled = true;
                _defenseBeam.SetPosition(0, _turretHead.position);
                _defenseBeam.SetPosition(1, hitPos);
                _beamHideTimer = 0.25f;
            }
            _sfx?.PlayLaserZap();
            _resources?.ApplyDirectDelta(-1.5f, 0f, 0f, 3.5f);
            _refreshUi?.Invoke();

            if (m.go != null) Destroy(m.go);
            if (m.ringGo != null) Destroy(m.ringGo);
        }

        private void ImpactMeteor(IncomingMeteor m)
        {
            _cam?.TriggerCameraShake(0.22f, 0.45f);
            _sfx?.PlayAlert();
            if (m.go != null) Destroy(m.go);
            if (m.ringGo != null) Destroy(m.ringGo);

            // Spawn glowing collectible meteorite fragment on the ground
            var rockGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            rockGo.name = "MeteoriteFragmentNode";
            rockGo.transform.position = m.targetPos + Vector3.up * 0.45f;
            rockGo.transform.localScale = new Vector3(1.1f, 0.8f, 1.0f);
            var mat = new Material(Shader.Find("Standard")) { color = new Color(0.24f, 0.18f, 0.22f) };
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", new Color(0.98f, 0.38f, 0.12f) * 1.4f);
            rockGo.GetComponent<Renderer>().sharedMaterial = mat;

            var crys = rockGo.AddComponent<CrystalScanTarget>();
            crys.yieldsWaterIce = false;

            _toast?.Invoke(
                "METEORIT TUSHDI! Yerga tushgan parchani skanerlang (+Ilmiy)!",
                "METEOR IMPACT! Scan the glowing meteorite fragment for Science!");
        }

        private static Material CreateSoftParticleMaterial()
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
