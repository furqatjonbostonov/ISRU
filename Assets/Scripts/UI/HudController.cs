using System.Text;
using UnityEngine;
using UnityEngine.UI;
using MarsOutpost.Core;
using MarsOutpost.Data;
using MarsOutpost.Gameplay;
using MarsOutpost.World3D;

namespace MarsOutpost.UI
{
    public class HudController : MonoBehaviour
    {
        [Header("Core 3 Resource Bars + Science")]
        public Image powerFill;
        public Text powerText;
        public Image lifeFill;
        public Text lifeText;
        public Image shieldFill;
        public Text shieldText;
        public Image scienceFill;
        public Text scienceText;

        [Header("Top Info & Buttons")]
        public Text solClockText;
        public Text weatherText;
        public Text nasaBadgeText;
        public Image nasaBadgeBg;
        public Text langBtnText;
        public Text dataBtnText;

        [Header("Cadet Quests (Zadaniyalar) & Discovery Toast")]
        public Text questHeaderText;
        public Text questBodyText;
        public GameObject toastPanelGo;
        public Text toastText;

        [Header("Bottom Action Bar")]
        public Text controlsHintText;
        public Text cameraBtnText;
        public Text roverBtnText;
        public Text nextSolBtnText;
        public Text finishBtnText;

        [Header("Walk-up Prompt")]
        public GameObject interactPromptGo;
        public Text interactPromptText;

        [Header("Systems Strip & NASA Sol Comparison")]
        public Text fuelChipText;
        public Text moraleChipText;
        public Image heaterBtnBg;
        public Text heaterBtnText;
        public Image telescopeBtnBg;
        public Text telescopeBtnText;
        public Image bunkerBtnBg;
        public Text bunkerBtnText;
        public Text nasaCompareTitleText;
        public Text nasaCompareBodyText;

        private float _toastTimer;
        private AstronautController _cachedAstro;

        private void Awake()
        {
            // Studio-grade minimal HUD layout: keep 80%+ of the 3D Mars view open for kids (ages 7-15)
            // without destroying any serialized scene objects or references.
            if (interactPromptGo != null)
            {
                var rt = interactPromptGo.GetComponent<RectTransform>();
                if (rt != null)
                {
                    rt.anchorMin = new Vector2(0.355f, 0.122f);
                    rt.anchorMax = new Vector2(0.645f, 0.184f);
                    rt.offsetMin = Vector2.zero;
                    rt.offsetMax = Vector2.zero;
                }
                var btn = interactPromptGo.GetComponent<UnityEngine.UI.Button>() ?? interactPromptGo.AddComponent<UnityEngine.UI.Button>();
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(() =>
                {
                    if (_cachedAstro == null) _cachedAstro = FindObjectOfType<AstronautController>();
                    _cachedAstro?.TriggerContextInteract();
                });
            }

            // Hide dense multi-line NASA Comparison card from gameplay view (still accessible via [NASA] modal)
            if (nasaCompareBodyText != null && nasaCompareBodyText.transform.parent != null)
            {
                nasaCompareBodyText.transform.parent.gameObject.SetActive(false);
            }

            // Compact top-left Goal strip instead of a tall multi-line quest panel
            if (questBodyText != null && questBodyText.transform.parent != null)
            {
                var qCard = questBodyText.transform.parent.GetComponent<RectTransform>();
                if (qCard != null)
                {
                    qCard.anchorMin = new Vector2(0.015f, 0.772f);
                    qCard.anchorMax = new Vector2(0.298f, 0.868f);
                    qCard.offsetMin = Vector2.zero;
                    qCard.offsetMax = Vector2.zero;
                }
            }
            if (questHeaderText != null)
            {
                var qhRt = questHeaderText.GetComponent<RectTransform>();
                if (qhRt != null)
                {
                    qhRt.anchorMin = new Vector2(0.05f, 0.56f);
                    qhRt.anchorMax = new Vector2(0.95f, 0.94f);
                }
            }
            if (questBodyText != null)
            {
                var qbRt = questBodyText.GetComponent<RectTransform>();
                if (qbRt != null)
                {
                    qbRt.anchorMin = new Vector2(0.05f, 0.08f);
                    qbRt.anchorMax = new Vector2(0.95f, 0.56f);
                }
            }

            // Clean top-right Systems Strip spacing
            if (fuelChipText != null && fuelChipText.transform.parent != null)
            {
                var sysRt = fuelChipText.transform.parent.GetComponent<RectTransform>();
                if (sysRt != null)
                {
                    sysRt.anchorMin = new Vector2(0.310f, 0.812f);
                    sysRt.anchorMax = new Vector2(0.985f, 0.868f);
                    sysRt.offsetMin = Vector2.zero;
                    sysRt.offsetMax = Vector2.zero;
                }
            }

            // Reposition Discovery Toast neatly at top-center below SystemsBar
            if (toastPanelGo != null)
            {
                var tRt = toastPanelGo.GetComponent<RectTransform>();
                if (tRt != null)
                {
                    tRt.anchorMin = new Vector2(0.310f, 0.732f);
                    tRt.anchorMax = new Vector2(0.690f, 0.798f);
                    tRt.offsetMin = Vector2.zero;
                    tRt.offsetMax = Vector2.zero;
                }
            }
        }

        public void ShowToast(string msgUz, string msgEn, float duration = 4.2f)
        {
            if (toastPanelGo == null || toastText == null) return;
            toastText.text = LocalizationMgr.Pick(msgUz, msgEn);
            toastPanelGo.SetActive(true);
            _toastTimer = duration;
        }

        private void Update()
        {
            if (toastPanelGo != null && toastPanelGo.activeSelf && _toastTimer > 0f)
            {
                _toastTimer -= Time.deltaTime;
                if (_toastTimer <= 0f)
                    toastPanelGo.SetActive(false);
            }
        }

        public void UpdateHud(
            int sol,
            int maxSols,
            float solProgress,
            OutpostResourceSystem res,
            MarsSolWeather weather,
            NasaDataClient nasa,
            bool isOverviewCam,
            ModuleType? nearbyModule,
            FieldLandmarkType? nearbyLandmark = null,
            FieldMissionSystem missions = null,
            string customInteractPrompt = null)
        {
            if (res == null) return;

            SetBar(powerFill, powerText, LocalizationMgr.Pick("QUVVAT", "POWER"), res.power, MarsPalette.PowerGold, true);
            SetBar(lifeFill, lifeText, LocalizationMgr.Pick("HAYOT", "LIFE"), res.lifeSupport, MarsPalette.LifeGreen, true);
            SetBar(shieldFill, shieldText, LocalizationMgr.Pick("QALQON", "SHIELD"), res.shielding, MarsPalette.ShieldCyan, true);
            SetBar(scienceFill, scienceText, LocalizationMgr.Pick("ILMIY", "SCIENCE"), res.scienceGoal, MarsPalette.SciencePurple, false);

            int totalMins = Mathf.RoundToInt(Mathf.Lerp(360, 1440, solProgress));
            int hr = (totalMins / 60) % 24;
            int min = totalMins % 60;
            if (solClockText != null)
            {
                solClockText.text = $"SOL {sol}/{maxSols} • {hr:00}:{min:00}";
            }

            if (weatherText != null && weather != null)
            {
                bool isNight = solProgress >= 0.66f;
                int dispTemp = isNight ? Mathf.RoundToInt(Mathf.Lerp(-48f, weather.tempMinC, Mathf.InverseLerp(0.66f, 0.94f, solProgress))) : weather.tempMaxC;
                weatherText.text = res.nightFreezeActive
                    ? $"! -80°C {LocalizationMgr.Pick("MUZLASH!", "FREEZE!")}"
                    : $"Jezero {dispTemp}°C";
                weatherText.color = res.nightFreezeActive ? new Color(1f, 0.42f, 0.36f, 1f) : Color.white;
            }

            if (nasaBadgeText != null && nasa != null)
            {
                nasaBadgeText.text = nasa.IsLive ? "LIVE" : "NASA";
                if (nasaBadgeBg != null)
                    nasaBadgeBg.color = nasa.IsLive ? new Color(0.10f, 0.56f, 0.30f, 0.96f) : new Color(0.20f, 0.34f, 0.52f, 0.96f);
            }

            if (langBtnText != null)
                langBtnText.text = LocalizationMgr.Current == Language.UZ ? "UZ" : "EN";

            if (dataBtnText != null)
                dataBtnText.text = "INFO";

            UpdateQuestCard(missions);
            UpdateSystemsStrip(res, solProgress);

            if (controlsHintText != null)
            {
                controlsHintText.text = Application.isMobilePlatform
                    ? LocalizationMgr.Pick("Chap: Yurish • O'ng: Sakrash / Bosish", "Left: Move • Right: Jump / Use")
                    : LocalizationMgr.Pick("WASD Yurish • Space Sakrash • E Bosish", "WASD Move • Space Jump • E Use");
            }

            if (cameraBtnText != null)
            {
                cameraBtnText.text = isOverviewCam
                    ? LocalizationMgr.Pick("Qahramon", "Follow")
                    : LocalizationMgr.Pick("Xarita", "Map");
            }

            if (roverBtnText != null)
                roverBtnText.text = GetRoverTaskLabel(res.currentRoverTask);

            if (nextSolBtnText != null)
                nextSolBtnText.text = LocalizationMgr.Pick("Keyingi Sol >>", "Next Sol >>");

            if (finishBtnText != null)
                finishBtnText.text = res.rocketFuel >= 100f
                    ? LocalizationMgr.Pick("UCHISH!", "LAUNCH!")
                    : LocalizationMgr.Pick("Tugatish", "Finish");

            if (interactPromptGo != null)
            {
                bool hasCustom = !string.IsNullOrEmpty(customInteractPrompt);
                bool showPrompt = hasCustom || nearbyModule.HasValue || nearbyLandmark.HasValue;
                interactPromptGo.SetActive(showPrompt);
                if (interactPromptText != null)
                {
                    if (hasCustom)
                    {
                        interactPromptText.text = customInteractPrompt;
                    }
                    else if (nearbyModule.HasValue)
                    {
                        interactPromptText.text = LocalizationMgr.Pick(
                            $"[E] {GetModuleNameUz(nearbyModule.Value)}",
                            $"[E] {GetModuleNameEn(nearbyModule.Value)}");
                    }
                    else if (nearbyLandmark.HasValue)
                    {
                        interactPromptText.text = LocalizationMgr.Pick(
                            $"[E] Skanerlash: {GetLandmarkNameUz(nearbyLandmark.Value)}",
                            $"[E] Scan: {GetLandmarkNameEn(nearbyLandmark.Value)}");
                    }
                }
            }
        }

        private void UpdateQuestCard(FieldMissionSystem missions)
        {
            if (missions == null || questBodyText == null) return;
            if (questHeaderText != null)
            {
                questHeaderText.text = LocalizationMgr.Pick(
                    $"MAQSAD ({missions.CompletedTotalCount} tayyor)",
                    $"GOAL ({missions.CompletedTotalCount} done)");
            }

            // Show ONLY 1 primary active goal cleanly for ages 7-15 (no multi-line text overload)
            if (missions.ActiveQuests.Count > 0)
            {
                var q = missions.ActiveQuests[0];
                string t = LocalizationMgr.Pick(q.titleUz, q.titleEn);
                string prog = q.targetCount > 1 ? $" [{q.currentCount}/{q.targetCount}]" : "";
                questBodyText.text = $"▸ {t}{prog}";
            }
            else
            {
                questBodyText.text = LocalizationMgr.Pick("▸ Mars bazasini kuzating", "▸ Explore the Mars outpost");
            }
        }

        private void UpdateSystemsStrip(OutpostResourceSystem res, float solProgress)
        {
            if (fuelChipText != null)
            {
                bool ready = res.rocketFuel >= 100f;
                fuelChipText.text = ready
                    ? LocalizationMgr.Pick("RAKETA: TAYYOR!", "ROCKET READY!")
                    : LocalizationMgr.Pick($"YOQILG'I {res.rocketFuel:F0}%", $"FUEL {res.rocketFuel:F0}%");
                fuelChipText.color = ready ? new Color(0.55f, 1f, 0.68f, 1f) : new Color(0.98f, 0.85f, 0.45f, 1f);
            }

            if (moraleChipText != null)
            {
                bool boost = res.crewMorale >= 85f;
                moraleChipText.text = boost
                    ? LocalizationMgr.Pick($"RUH {res.crewMorale:F0}% +30%", $"MOOD {res.crewMorale:F0}% +30%")
                    : LocalizationMgr.Pick($"RUH {res.crewMorale:F0}%", $"MOOD {res.crewMorale:F0}%");
                moraleChipText.color = boost ? new Color(1f, 0.72f, 0.96f, 1f) : new Color(0.88f, 0.92f, 1f, 1f);
            }

            if (heaterBtnText != null)
            {
                heaterBtnText.text = res.heatersEnabled
                    ? LocalizationMgr.Pick("ISITISH: ON", "HEAT: ON")
                    : (res.nightFreezeActive
                        ? LocalizationMgr.Pick("! ISITISH -80°C", "! HEAT -80°C")
                        : LocalizationMgr.Pick("ISITISH: OFF", "HEAT: OFF"));
            }
            if (heaterBtnBg != null)
            {
                heaterBtnBg.color = res.nightFreezeActive
                    ? new Color(0.85f, 0.22f, 0.16f, 0.96f)
                    : (res.heatersEnabled ? new Color(0.86f, 0.44f, 0.12f, 0.96f) : new Color(0.16f, 0.22f, 0.34f, 0.96f));
            }

            if (telescopeBtnText != null)
            {
                telescopeBtnText.text = res.telescopeMode
                    ? LocalizationMgr.Pick("OSMON: ON", "SKY: ON")
                    : LocalizationMgr.Pick("TELESKOP", "SKY CAM");
            }
            if (telescopeBtnBg != null)
            {
                telescopeBtnBg.color = res.telescopeMode
                    ? new Color(0.32f, 0.24f, 0.68f, 0.96f)
                    : new Color(0.15f, 0.20f, 0.34f, 0.96f);
            }

            if (bunkerBtnText != null)
            {
                bunkerBtnText.text = res.IsBunkerActive
                    ? LocalizationMgr.Pick($"BUNKER {res.bunkerTimer:F0}s", $"BUNKER {res.bunkerTimer:F0}s")
                    : LocalizationMgr.Pick("BUNKER", "BUNKER");
            }
            if (bunkerBtnBg != null)
            {
                bunkerBtnBg.color = res.IsBunkerActive
                    ? new Color(0.18f, 0.62f, 0.36f, 0.96f)
                    : new Color(0.56f, 0.16f, 0.16f, 0.96f);
            }
        }

        private void UpdateNasaComparisonCard(int sol, MarsSolWeather weather, float solProgress)
        {
            if (nasaCompareTitleText != null)
            {
                nasaCompareTitleText.text = LocalizationMgr.Pick(
                    $"NASA REAL-VAQT TAQQOSLASH • SOL {sol}",
                    $"NASA REAL-TIME SOL COMPARE • SOL {sol}");
            }

            if (nasaCompareBodyText != null && weather != null)
            {
                bool isNight = solProgress >= 0.66f;
                int playerTemp = isNight
                    ? Mathf.RoundToInt(Mathf.Lerp(-48f, weather.tempMinC, Mathf.InverseLerp(0.66f, 0.94f, solProgress)))
                    : weather.tempMaxC;
                int realPerseveranceSol = 1094 + sol * 3;
                int realCuriositySol = 4120 + sol * 3;
                float playerWind = 5.5f + weather.dustOpacity * 16.0f;
                float nasaWind = Mathf.Clamp(playerWind + (sol % 2 == 0 ? 1.8f : -1.2f), 3.2f, 24f);

                nasaCompareBodyText.text = LocalizationMgr.Pick(
                    $"Siz (Jezero Sol {sol}): {playerTemp}°C | Shamol {playerWind:F1} m/s\n" +
                    $"Perseverance (Sol {realPerseveranceSol}): {weather.tempMinC + 2}°C..{weather.tempMaxC - 1}°C\n" +
                    $"Curiosity (Gale Sol {realCuriositySol}): {nasaWind:F1} m/s ({weather.pressurePa:F0} Pa)",
                    $"You (Jezero Sol {sol}): {playerTemp}°C | Wind {playerWind:F1} m/s\n" +
                    $"Perseverance (Sol {realPerseveranceSol}): {weather.tempMinC + 2}°C..{weather.tempMaxC - 1}°C\n" +
                    $"Curiosity (Gale Sol {realCuriositySol}): {nasaWind:F1} m/s ({weather.pressurePa:F0} Pa)");
            }
        }

        private static void SetBar(Image fill, Text lbl, string title, float val, Color normalCol, bool dangerWarning)
        {
            float clamped = Mathf.Clamp(val, 0f, 100f);
            if (fill != null)
            {
                fill.rectTransform.anchorMax = new Vector2(Mathf.Max(0.03f, clamped / 100f), 1f);
                fill.color = (dangerWarning && clamped < 25f) ? MarsPalette.DangerRed : normalCol;
            }
            if (lbl != null)
                lbl.text = $"{title}  {Mathf.RoundToInt(clamped)}%";
        }

        public static string GetRoverTaskLabel(RoverTaskType task)
        {
            switch (task)
            {
                case RoverTaskType.CleanSolar: return LocalizationMgr.Pick("Panel Tozalash", "Clean Solar");
                case RoverTaskType.MineWaterIce: return LocalizationMgr.Pick("Muz Qazish", "Mine Ice");
                case RoverTaskType.HaulRegolith: return LocalizationMgr.Pick("Regolit Tashish", "Haul Regolith");
                default: return LocalizationMgr.Pick("Patrul", "Patrol");
            }
        }

        public static string GetModuleNameUz(ModuleType t)
        {
            switch (t)
            {
                case ModuleType.Habitat: return "Asosiy Baza (O2 & Suv)";
                case ModuleType.Greenhouse: return "Gidroponik Issiqxona";
                case ModuleType.SolarField: return "Quyosh Panellari";
                case ModuleType.ShieldTower: return "Radiatsiya Qalqoni";
                case ModuleType.CommsLab: return "Ilmiy Lab & Aloqa";
                default: return "Modul";
            }
        }

        public static string GetModuleNameEn(ModuleType t)
        {
            switch (t)
            {
                case ModuleType.Habitat: return "Habitat (O2 & Water)";
                case ModuleType.Greenhouse: return "Hydroponic Greenhouse";
                case ModuleType.SolarField: return "Solar Power Array";
                case ModuleType.ShieldTower: return "Radiation Shield Tower";
                case ModuleType.CommsLab: return "Science & Comms Lab";
                default: return "Module";
            }
        }

        public static string GetLandmarkNameUz(FieldLandmarkType l)
        {
            switch (l)
            {
                case FieldLandmarkType.IceCoreDrill: return "Muz Burg'ulash Qudug'i";
                case FieldLandmarkType.MeteorSampleSite: return "Meteorit Krateri";
                case FieldLandmarkType.AncientLakebedFossil: return "Qadimgi Mars Ko'li Toshi";
                case FieldLandmarkType.MarsWeatherMast: return "Mars Ob-havo Minorasi";
                case FieldLandmarkType.RegolithQuarry: return "Regolit Karyeri";
                case FieldLandmarkType.SupplyDropCrate: return "Yuk Kemasi Ta'minoti";
                default: return "Tadqiqot Nuqtasi";
            }
        }

        public static string GetLandmarkNameEn(FieldLandmarkType l)
        {
            switch (l)
            {
                case FieldLandmarkType.IceCoreDrill: return "Ice Core Drill Rig";
                case FieldLandmarkType.MeteorSampleSite: return "Meteorite Sample Site";
                case FieldLandmarkType.AncientLakebedFossil: return "Ancient Lakebed Rock";
                case FieldLandmarkType.MarsWeatherMast: return "Mars Weather Mast";
                case FieldLandmarkType.RegolithQuarry: return "Regolith Quarry";
                case FieldLandmarkType.SupplyDropCrate: return "Cargo Supply Crate";
                default: return "Field Site";
            }
        }
    }
}
