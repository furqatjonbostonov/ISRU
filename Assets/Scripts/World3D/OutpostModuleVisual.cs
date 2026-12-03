using UnityEngine;
using MarsOutpost.Core;

namespace MarsOutpost.World3D
{
    /// <summary>
    /// Controls interactive feedback and living 3D visuals on each Mars Outpost module.
    /// </summary>
    public class OutpostModuleVisual : MonoBehaviour
    {
        public ModuleType moduleType;

        [Header("Common Highlight")]
        public Renderer ringRenderer;
        public Renderer[] statusBeacons;
        public Light interiorLight;

        [Header("Greenhouse Specific")]
        public Transform[] plantTransforms;
        public Renderer[] plantRenderers;

        [Header("Solar Field Specific")]
        public Transform[] solarTilts;
        public Renderer[] dustOverlays;

        [Header("Shield Tower Specific")]
        public Transform shieldDome;
        public Renderer shieldDomeRenderer;
        public GameObject[] regolithBlocks;

        [Header("Comms Lab Specific")]
        public Transform dishHead;
        public Transform radioPulseSphere;

        private bool _highlighted;
        private float _radioPulseTimer;
        private float _shieldFlareBoost;

        public void SetHighlighted(bool highlighted)
        {
            _highlighted = highlighted;
        }

        public void TriggerRadioPulse()
        {
            _radioPulseTimer = 1.8f;
        }

        public void TriggerShieldFlareBoost()
        {
            _shieldFlareBoost = 3.5f;
        }

        public void UpdateModuleState(
            int powerLevel,
            float lifeSupport,
            float shielding,
            bool cropsWilted,
            float solarDust,
            int regolithCount,
            float solNormalizedTime)
        {
            // Highlight ring pulse
            if (ringRenderer != null && ringRenderer.material != null)
            {
                Color baseCol = GetModuleAccentColor();
                float alpha = _highlighted ? (0.48f + 0.25f * Mathf.Sin(Time.time * 5f)) : 0.16f;
                Color c = new Color(baseCol.r, baseCol.g, baseCol.b, alpha);
                ringRenderer.material.color = c;
                if (ringRenderer.material.HasProperty("_EmissionColor"))
                    ringRenderer.material.SetColor("_EmissionColor", c * (_highlighted ? 1.3f : 0.35f));
            }

            // Status beacons & interior light
            Color beaconColor = powerLevel == 0
                ? MarsPalette.DangerRed
                : (powerLevel == 1 ? MarsPalette.WarningAmber : MarsPalette.LifeGreen);

            if (moduleType == ModuleType.Habitat && lifeSupport < 35f)
                beaconColor = MarsPalette.DangerRed;
            else if (moduleType == ModuleType.ShieldTower && shielding < 35f)
                beaconColor = MarsPalette.DangerRed;

            if (statusBeacons != null)
            {
                foreach (var r in statusBeacons)
                {
                    if (r == null) continue;
                    r.material.color = beaconColor;
                    if (r.material.HasProperty("_EmissionColor"))
                        r.material.SetColor("_EmissionColor", beaconColor * 1.4f);
                }
            }

            if (interiorLight != null)
            {
                interiorLight.color = Color.Lerp(MarsPalette.DangerRed, beaconColor, 0.7f);
                interiorLight.intensity = powerLevel > 0 ? (0.8f + powerLevel * 0.4f) : 0.25f;
            }

            // Greenhouse plants visibly thrive or wilt
            if (moduleType == ModuleType.Greenhouse && plantTransforms != null)
            {
                float targetScale = cropsWilted ? 0.52f : (powerLevel >= 2 ? 1.15f : 0.88f);
                Color plantColor = cropsWilted ? MarsPalette.PlantWilted : MarsPalette.LifeGreen;

                for (int i = 0; i < plantTransforms.Length; i++)
                {
                    if (plantTransforms[i] == null) continue;
                    float sway = cropsWilted ? 0f : Mathf.Sin(Time.time * 1.6f + i) * 3f;
                    plantTransforms[i].localScale = Vector3.Lerp(
                        plantTransforms[i].localScale,
                        Vector3.one * targetScale,
                        Time.deltaTime * 3f);
                    plantTransforms[i].localRotation = Quaternion.Euler(sway, i * 45f, 0f);
                }

                if (plantRenderers != null)
                {
                    foreach (var pr in plantRenderers)
                    {
                        if (pr == null) continue;
                        pr.material.color = Color.Lerp(pr.material.color, plantColor, Time.deltaTime * 3f);
                        if (pr.material.HasProperty("_EmissionColor"))
                            pr.material.SetColor("_EmissionColor", plantColor * (cropsWilted ? 0.05f : 0.3f));
                    }
                }
            }

            // Solar panels track the sun & accumulate visible Mars dust
            if (moduleType == ModuleType.SolarField)
            {
                if (solarTilts != null)
                {
                    float sunTilt = Mathf.Lerp(-28f, 28f, solNormalizedTime);
                    foreach (var st in solarTilts)
                    {
                        if (st == null) continue;
                        st.localRotation = Quaternion.Lerp(st.localRotation, Quaternion.Euler(sunTilt, 0f, 0f), Time.deltaTime * 2f);
                    }
                }

                if (dustOverlays != null)
                {
                    foreach (var d in dustOverlays)
                    {
                        if (d == null) continue;
                        Color dc = MarsPalette.StormFog;
                        dc.a = Mathf.Clamp01(solarDust * 0.88f);
                        d.material.color = dc;
                    }
                }
            }

            // Shield dome energy field & Rover-hauled regolith blocks
            if (moduleType == ModuleType.ShieldTower)
            {
                if (_shieldFlareBoost > 0f)
                    _shieldFlareBoost = Mathf.Max(0f, _shieldFlareBoost - Time.deltaTime);

                if (shieldDome != null && shieldDomeRenderer != null)
                {
                    bool active = shielding > 5f && (powerLevel > 0 || _shieldFlareBoost > 0f);
                    shieldDome.gameObject.SetActive(active);
                    if (active)
                    {
                        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * (_shieldFlareBoost > 0f ? 8f : 2.2f));
                        float alpha = Mathf.Clamp(0.24f + (shielding / 100f) * 0.22f + (_shieldFlareBoost > 0f ? 0.30f : 0f) + pulse * 0.12f, 0.18f, 0.85f);
                        Color sc = MarsPalette.ShieldCyan;
                        sc.a = alpha;
                        shieldDomeRenderer.material.color = sc;
                        if (shieldDomeRenderer.material.HasProperty("_EmissionColor"))
                            shieldDomeRenderer.material.SetColor("_EmissionColor", MarsPalette.ShieldCyan * (0.35f + pulse * 0.4f));
                    }
                }

                if (regolithBlocks != null)
                {
                    for (int i = 0; i < regolithBlocks.Length; i++)
                    {
                        if (regolithBlocks[i] != null)
                            regolithBlocks[i].SetActive(i < regolithCount);
                    }
                }
            }

            // Comms Dish rotation & Earth radio pulse
            if (moduleType == ModuleType.CommsLab)
            {
                if (dishHead != null)
                    dishHead.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 0.4f) * 12f - 28f, Time.time * 10f, 0f);

                if (radioPulseSphere != null)
                {
                    if (_radioPulseTimer > 0f)
                    {
                        _radioPulseTimer = Mathf.Max(0f, _radioPulseTimer - Time.deltaTime);
                        radioPulseSphere.gameObject.SetActive(true);
                        float progress = 1f - (_radioPulseTimer / 1.8f);
                        radioPulseSphere.localPosition = new Vector3(0f, 3f + progress * 24f, 0f);
                        radioPulseSphere.localScale = Vector3.one * Mathf.Lerp(0.6f, 2.4f, progress);
                    }
                    else
                    {
                        radioPulseSphere.gameObject.SetActive(false);
                    }
                }
            }
        }

        private Color GetModuleAccentColor()
        {
            switch (moduleType)
            {
                case ModuleType.Habitat: return MarsPalette.LifeGreen;
                case ModuleType.Greenhouse: return MarsPalette.LifeGreen;
                case ModuleType.SolarField: return MarsPalette.PowerGold;
                case ModuleType.ShieldTower: return MarsPalette.ShieldCyan;
                case ModuleType.CommsLab: return MarsPalette.SciencePurple;
                default: return MarsPalette.AccentOrange;
            }
        }
    }
}
