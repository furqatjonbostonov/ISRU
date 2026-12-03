using UnityEngine;

namespace MarsOutpost.World3D
{
    /// <summary>
    /// Controls 3D Day/Night module lights & illuminated windows, Dark-Sky Telescope blackout mode,
    /// Perseverance SuperCam crystal laser beam VFX, falling Meteor impact fireball VFX, and
    /// crooked vs aligned Earth Dish rotation.
    /// </summary>
    public class BaseNightAndVfxController : MonoBehaviour
    {
        [Header("Night & Telescope Lights")]
        public Light[] exteriorNightLights;
        public Renderer[] litWindowRenderers;
        public Transform commsDishPivot;

        [Header("Laser & Meteor VFX")]
        public LineRenderer laserLine;
        public Transform meteorFireball;
        public Light meteorFlashLight;
        public GameObject meteorWarningSpark;

        private float _laserTimer;
        private float _meteorTimer;
        private Vector3 _meteorStart;
        private Vector3 _meteorImpact;
        private float _flashTimer;
        private ParticleSystem _laserSparkFx;
        private Light _laserPointLight;
        private GameObject _holoRoot;
        private TextMesh _holoLabel;
        private float _holoTimer;
        private HybridCameraController _camCtrl;

        public bool OutroShowcaseActive { get; set; }

        private static readonly Color WindowDayColor = new Color(0.22f, 0.42f, 0.62f);
        private static readonly Color WindowNightGlow = new Color(1.0f, 0.80f, 0.42f);

        private void Start()
        {
            if (laserLine != null) laserLine.enabled = false;
            if (meteorFireball != null) meteorFireball.gameObject.SetActive(false);
            if (meteorFlashLight != null) meteorFlashLight.intensity = 0f;
            if (meteorWarningSpark != null) meteorWarningSpark.SetActive(false);
            _camCtrl = FindObjectOfType<HybridCameraController>();
            EnsureDynamicFxBuilt();
        }

        private void EnsureDynamicFxBuilt()
        {
            if (_laserSparkFx == null)
            {
                var sparkGo = new GameObject("SuperCamLaserSparks");
                sparkGo.transform.SetParent(transform, false);
                _laserSparkFx = sparkGo.AddComponent<ParticleSystem>();
                var main = _laserSparkFx.main;
                main.loop = false;
                main.playOnAwake = false;
                main.startLifetime = 0.55f;
                main.startSpeed = new ParticleSystem.MinMaxCurve(3.0f, 7.2f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.24f);
                main.startColor = new Color(0.32f, 0.96f, 1.0f, 1f);
                main.gravityModifier = 0.45f;
                var em = _laserSparkFx.emission;
                em.enabled = false;

                var sparkRend = sparkGo.GetComponent<ParticleSystemRenderer>();
                if (sparkRend != null)
                {
                    sparkRend.renderMode = ParticleSystemRenderMode.Billboard;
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
                    sparkRend.sharedMaterial = mat;
                }

                _laserPointLight = sparkGo.AddComponent<Light>();
                _laserPointLight.type = LightType.Point;
                _laserPointLight.color = new Color(0.25f, 0.95f, 1f);
                _laserPointLight.range = 8.5f;
                _laserPointLight.intensity = 0f;
            }

            if (_holoRoot == null)
            {
                _holoRoot = new GameObject("CrystalScanHologram3D");
                _holoRoot.transform.SetParent(transform, false);

                var core = GameObject.CreatePrimitive(PrimitiveType.Cube);
                core.name = "HoloDiamond";
                core.transform.SetParent(_holoRoot.transform, false);
                core.transform.localRotation = Quaternion.Euler(45f, 45f, 0f);
                core.transform.localScale = Vector3.one * 0.62f;
                var col = core.GetComponent<Collider>();
                if (col != null) Destroy(col);
                var r = core.GetComponent<Renderer>();
                if (r != null)
                {
                    var mat = new Material(Shader.Find("Standard"));
                    mat.color = new Color(0.18f, 0.95f, 0.85f, 0.85f);
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", new Color(0.20f, 1f, 0.88f) * 2.4f);
                    r.sharedMaterial = mat;
                }

                var txtGo = new GameObject("HoloTag");
                txtGo.transform.SetParent(_holoRoot.transform, false);
                txtGo.transform.localPosition = new Vector3(0f, 0.88f, 0f);
                _holoLabel = txtGo.AddComponent<TextMesh>();
                _holoLabel.text = "H2O / Fe2O3";
                _holoLabel.fontSize = 36;
                _holoLabel.characterSize = 0.085f;
                _holoLabel.anchor = TextAnchor.MiddleCenter;
                _holoLabel.alignment = TextAlignment.Center;
                _holoLabel.fontStyle = FontStyle.Bold;
                _holoLabel.color = new Color(0.65f, 1f, 0.92f);

                _holoRoot.SetActive(false);
            }
        }

        public void FireCrystalLaser(Vector3 fromWorld, Vector3 toWorld, string holoCaption = "H2O / Fe2O3!")
        {
            if (laserLine == null) return;
            EnsureDynamicFxBuilt();
            laserLine.positionCount = 2;
            laserLine.SetPosition(0, fromWorld);
            laserLine.SetPosition(1, toWorld);
            laserLine.enabled = true;
            _laserTimer = 1.05f;

            if (_laserSparkFx != null)
            {
                _laserSparkFx.transform.position = toWorld;
                _laserSparkFx.Emit(24);
            }
            if (_laserPointLight != null)
                _laserPointLight.intensity = 6.5f;

            if (_holoRoot != null)
            {
                _holoRoot.transform.position = toWorld + Vector3.up * 1.1f;
                if (_holoLabel != null) _holoLabel.text = holoCaption;
                _holoRoot.SetActive(true);
                _holoTimer = 2.8f;
            }
            _camCtrl?.TriggerCameraShake(0.14f, 0.18f);
        }

        public void TriggerMeteorImpact(Vector3 impactWorld)
        {
            _meteorImpact = impactWorld;
            _meteorStart = impactWorld + new Vector3(16f, 54f, 12f);
            _meteorTimer = 0.85f;
            if (meteorFireball != null)
            {
                meteorFireball.position = _meteorStart;
                meteorFireball.gameObject.SetActive(true);
            }
        }

        public void UpdateWorldState(float solNormalizedTime, bool telescopeDarkMode, bool bunkerActive, bool antennaMisaligned, bool meteorDamaged)
        {
            bool isNight = solNormalizedTime >= 0.66f;
            bool turnOnExteriorLights = OutroShowcaseActive || (isNight && !telescopeDarkMode && !bunkerActive);

            float targetLightIntensity = OutroShowcaseActive
                ? 4.2f
                : (turnOnExteriorLights ? 2.6f : (bunkerActive ? 0.1f : 0f));
            if (exteriorNightLights != null)
            {
                foreach (var l in exteriorNightLights)
                {
                    if (l == null) continue;
                    l.intensity = Mathf.Lerp(l.intensity, targetLightIntensity, Time.deltaTime * 4f);
                }
            }

            if (litWindowRenderers != null)
            {
                Color targetWin = turnOnExteriorLights ? WindowNightGlow : WindowDayColor;
                Color targetEm = turnOnExteriorLights ? WindowNightGlow * (OutroShowcaseActive ? 2.1f : 1.45f) : Color.black;
                foreach (var r in litWindowRenderers)
                {
                    if (r == null || r.material == null) continue;
                    r.material.color = Color.Lerp(r.material.color, targetWin, Time.deltaTime * 3.5f);
                    if (r.material.HasProperty("_EmissionColor"))
                    {
                        r.material.EnableKeyword("_EMISSION");
                        r.material.SetColor("_EmissionColor", Color.Lerp(r.material.GetColor("_EmissionColor"), targetEm, Time.deltaTime * 3.5f));
                    }
                }
            }

            if (commsDishPivot != null)
            {
                Quaternion targetRot = OutroShowcaseActive
                    ? Quaternion.Euler(-48f, 22f, 0f)
                    : (antennaMisaligned ? Quaternion.Euler(34f, 45f, -22f) : Quaternion.identity);
                commsDishPivot.localRotation = Quaternion.Slerp(commsDishPivot.localRotation, targetRot, Time.deltaTime * (OutroShowcaseActive ? 2.6f : 4f));
            }

            if (meteorWarningSpark != null)
                meteorWarningSpark.SetActive(meteorDamaged);

            // Timers
            if (_laserTimer > 0f)
            {
                _laserTimer -= Time.deltaTime;
                if (_laserPointLight != null)
                    _laserPointLight.intensity = Mathf.Lerp(0f, 6.5f, Mathf.Clamp01(_laserTimer / 1.05f));
                if (_laserTimer <= 0f)
                {
                    if (laserLine != null) laserLine.enabled = false;
                    if (_laserPointLight != null) _laserPointLight.intensity = 0f;
                }
            }

            if (_holoTimer > 0f && _holoRoot != null)
            {
                _holoTimer -= Time.deltaTime;
                _holoRoot.transform.position += Vector3.up * (Time.deltaTime * 0.42f);
                Transform coreT = _holoRoot.transform.Find("HoloDiamond");
                if (coreT != null) coreT.Rotate(Vector3.up, 145f * Time.deltaTime, Space.World);
                if (_holoLabel != null && Camera.main != null)
                    _holoLabel.transform.rotation = Quaternion.LookRotation(_holoLabel.transform.position - Camera.main.transform.position);
                if (_holoTimer <= 0f) _holoRoot.SetActive(false);
            }

            if (_meteorTimer > 0f && meteorFireball != null)
            {
                _meteorTimer -= Time.deltaTime;
                float t = 1f - Mathf.Clamp01(_meteorTimer / 0.85f);
                meteorFireball.position = Vector3.Lerp(_meteorStart, _meteorImpact, t * t);
                if (_meteorTimer <= 0f)
                {
                    meteorFireball.gameObject.SetActive(false);
                    _flashTimer = 0.7f;
                    _camCtrl?.TriggerCameraShake(0.65f, 0.45f);
                    if (meteorFlashLight != null)
                    {
                        meteorFlashLight.transform.position = _meteorImpact + Vector3.up * 2.5f;
                        meteorFlashLight.intensity = 9f;
                    }
                }
            }

            if (_flashTimer > 0f && meteorFlashLight != null)
            {
                _flashTimer -= Time.deltaTime;
                meteorFlashLight.intensity = Mathf.Lerp(0f, 9f, Mathf.Clamp01(_flashTimer / 0.7f));
            }
        }
    }
}
