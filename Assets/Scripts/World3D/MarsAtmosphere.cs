using UnityEngine;
using UnityEngine.Rendering;

namespace MarsOutpost.World3D
{
    /// <summary>
    /// Controls Mars procedural skybox, Sol sun movement, gradient ambient lighting,
    /// Martian dust storm fog/particles, and DONKI solar flare VFX.
    /// </summary>
    public class MarsAtmosphere : MonoBehaviour
    {
        [Header("Scene References")]
        public Light sunLight;
        public Material marsSkybox;
        public ParticleSystem dustStormParticles;
        public ParticleSystem solarFlareParticles;

        private float _solNormalizedTime = 0.22f; // Start in crisp Martian morning
        private float _dustStormLevel;
        private float _targetDustLevel = 0.04f;
        private float _solarFlarePulse;

        public float SolNormalizedTime => _solNormalizedTime;

        private void Awake()
        {
            EnsureSkyboxMaterial();
        }

        private void Start()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.fog = false;
            RenderSettings.fogMode = FogMode.Linear;
            ApplyAtmosphere(0.22f, 0.04f, 0f);
        }

        private void EnsureSkyboxMaterial()
        {
            if (marsSkybox == null)
            {
                var shader = Shader.Find("Skybox/Procedural");
                if (shader != null)
                {
                    marsSkybox = new Material(shader);
                    marsSkybox.name = "MarsProceduralSky";
                    marsSkybox.SetFloat("_SunSize", 0.032f);
                    marsSkybox.SetFloat("_SunSizeConvergence", 6f);
                    marsSkybox.SetFloat("_AtmosphereThickness", 0.85f);
                    marsSkybox.SetFloat("_Exposure", 1.15f);
                }
            }

            if (marsSkybox != null)
                RenderSettings.skybox = marsSkybox;
        }

        public void SetSolTime(float normalized01)
        {
            _solNormalizedTime = Mathf.Repeat(normalized01, 1f);
        }

        public void SetDustOpacity(float dust01)
        {
            _targetDustLevel = Mathf.Clamp01(dust01);
        }

        public void TriggerSolarFlare(float duration = 5.5f)
        {
            _solarFlarePulse = Mathf.Max(_solarFlarePulse, duration);
            if (solarFlareParticles != null)
                solarFlareParticles.Play();
        }

        private void Update()
        {
            _dustStormLevel = Mathf.Lerp(_dustStormLevel, _targetDustLevel, Time.deltaTime * 1.4f);
            if (_solarFlarePulse > 0f)
                _solarFlarePulse = Mathf.Max(0f, _solarFlarePulse - Time.deltaTime);

            ApplyAtmosphere(_solNormalizedTime, _dustStormLevel, _solarFlarePulse);
        }

        private void ApplyAtmosphere(float solTime, float dust, float flareTimer)
        {
            // Arc sun across Mars sky: 0.0 = dawn, 0.35 = noon, 0.72 = sunset, 0.85 = night
            float angle = Mathf.Lerp(18f, 195f, solTime);
            float dayFactor = Mathf.Clamp01(Mathf.Sin(solTime * Mathf.PI * 1.18f));

            if (sunLight != null)
            {
                sunLight.transform.rotation = Quaternion.Euler(angle, 38f, 0f);
                Color dayColor = Color.Lerp(MarsPalette.SunSunset, MarsPalette.SunDay, dayFactor);
                Color nightColor = MarsPalette.SunNight;
                sunLight.color = Color.Lerp(nightColor, dayColor, dayFactor);
                sunLight.intensity = Mathf.Lerp(0.42f, 1.72f, dayFactor) * (1f - dust * 0.32f);

                if (flareTimer > 0f)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 8f);
                    sunLight.color = Color.Lerp(sunLight.color, MarsPalette.WarningAmber, 0.45f * pulse);
                    sunLight.intensity += 0.45f * pulse;
                }
            }

            // Gradient ambient keeps shadow faces rich rust/indigo instead of flat gray
            Color skyAmb = Color.Lerp(MarsPalette.SkyNightTop, MarsPalette.AmbientSkyDay, dayFactor);
            Color eqAmb = Color.Lerp(MarsPalette.SkyNightHorizon, MarsPalette.AmbientEquatorDay, dayFactor);
            Color gndAmb = Color.Lerp(MarsPalette.TerrainBasalt * 0.6f, MarsPalette.AmbientGroundDay, dayFactor);
            RenderSettings.ambientSkyColor = skyAmb;
            RenderSettings.ambientEquatorColor = eqAmb;
            RenderSettings.ambientGroundColor = gndAmb;

            if (marsSkybox != null)
            {
                Color skyTint = Color.Lerp(MarsPalette.SkyNightTop, MarsPalette.SkyDayTop, dayFactor);
                Color horizon = Color.Lerp(MarsPalette.SkyNightHorizon, MarsPalette.SkyDayHorizon, dayFactor);
                skyTint = Color.Lerp(skyTint, MarsPalette.StormFog, dust * 0.65f);
                horizon = Color.Lerp(horizon, MarsPalette.StormFog, dust * 0.75f);

                if (flareTimer > 0f)
                    skyTint = Color.Lerp(skyTint, MarsPalette.AccentOrange, 0.35f);

                marsSkybox.SetColor("_SkyTint", skyTint);
                marsSkybox.SetColor("_GroundColor", horizon);
                marsSkybox.SetFloat("_AtmosphereThickness", Mathf.Lerp(0.42f, 1.35f, dust));
                marsSkybox.SetFloat("_Exposure", Mathf.Lerp(0.58f, 1.05f, dayFactor));
            }

            Color fogCol = Color.Lerp(MarsPalette.SkyNightHorizon, MarsPalette.SkyDayHorizon, dayFactor);
            fogCol = Color.Lerp(fogCol, MarsPalette.StormFog, dust * 0.8f);
            RenderSettings.fog = dust > 0.22f;
            RenderSettings.fogColor = fogCol;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = Mathf.Lerp(85f, 22f, dust);
            RenderSettings.fogEndDistance = Mathf.Lerp(260f, 88f, dust);

            if (dustStormParticles != null)
            {
                var emission = dustStormParticles.emission;
                if (dust <= 0.14f)
                {
                    emission.rateOverTime = 0f;
                    if (dustStormParticles.isPlaying)
                        dustStormParticles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
                else
                {
                    emission.rateOverTime = Mathf.Lerp(16f, 155f, dust);
                    if (!dustStormParticles.isPlaying) dustStormParticles.Play();
                }
            }

            if (solarFlareParticles != null && flareTimer <= 0f && solarFlareParticles.isPlaying)
            {
                solarFlareParticles.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            }
        }
    }
}
