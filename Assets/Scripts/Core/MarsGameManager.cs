using System.Collections;
using UnityEngine;
using MarsOutpost.Data;
using MarsOutpost.Gameplay;
using MarsOutpost.World3D;
using MarsOutpost.UI;

namespace MarsOutpost.Core
{
    /// <summary>
    /// Top-level coordinator for Mars Outpost: Sol-7.
    /// Drives the continuous Sol cycle, 3D Astronaut/Rover/Atmosphere updates,
    /// Cadet registration & countdown, interactive field quests, NASA data, dilemmas, and debrief.
    /// </summary>
    public class MarsGameManager : MonoBehaviour
    {
        public const int MaxSols = 7;
        public const float SolDurationSeconds = 52f;

        [Header("Core Systems")]
        public NasaDataClient nasaClient;
        public OutpostResourceSystem resources;
        public MarsDilemmaEngine dilemmaEngine;
        public FieldMissionSystem fieldMissions;

        [Header("3D World")]
        public MarsAtmosphere atmosphere;
        public AstronautController astronaut;
        public HeroShowcaseStage heroShowcase;
        public MarsRoverController rover;
        public HybridCameraController cameraController;
        public OutpostModuleVisual[] moduleVisuals;
        public FieldLandmarkInteractable[] landmarks;
        public BaseNightAndVfxController nightVfx;
        public MissionCinemaDirector cinemaDirector;

        [Header("UI & Audio")]
        public SfxPlayer sfx;
        public MarsAmbienceAudio ambienceAudio;
        public HudController hud;
        public ModuleInspectorUI inspectorUI;
        public DilemmaModalUI dilemmaUI;
        public DataGlossaryModalUI dataModalUI;
        public TitleAndDebriefUI titleDebriefUI;

        public GamePhase Phase { get; private set; } = GamePhase.Title;
        public int CurrentSol { get; private set; } = 1;
        public float SolElapsed { get; private set; }

        private bool _dilemmaTriggeredThisSol;
        private bool _nightFreezeToastShown;
        private bool _launching;
        private bool _outroRunning;
        private Vector3 _astronautSpawnPos;
        private IngenuityDroneController _drone;
        private JudgeDemoOverlay _judgeOverlay;
        private MarsNightSkyObjects _skyObjects;
        private MarsDustDevil _dustDevil;
        private DeepSpaceRadarOverlay _radarOverlay;
        private CapcomAdvisorOverlay _capcomOverlay;
        private CompassAndWaypointsOverlay _compassOverlay;
        private SpectrometerModalUI _spectrometerUI;
        private OutpostPowerConduits _powerConduits;
        private MissionPhotoCapturer _photoCapturer;
        private PipTelemetryCameraOverlay _pipOverlay;
        private OutpostBuilderSystem _builderSystem;
        private MeteorDefenseSystem _meteorDefense;
        private EmergencyOverrideModalUI _emergencyOverride;
        private LavaTubeAndFlagSystem _lavaAndFlag;
        private AutoShowcaseDirector _autoShowcase;
        private MobileTouchOverlay _mobileTouchOverlay;
        private int _crisisTriggeredSol = -1;
        private bool _judgeDustStormActive;

        private void Awake()
        {
#if UNITY_WEBGL || UNITY_ANDROID || UNITY_IOS
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1; // Browser requestAnimationFrame drives smooth pacing
            QualitySettings.antiAliasing = 0;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable;
            QualitySettings.shadowResolution = ShadowResolution.Medium;
            QualitySettings.shadowProjection = ShadowProjection.CloseFit;
            QualitySettings.shadowCascades = 1;
            QualitySettings.shadowDistance = 42f;
            QualitySettings.lodBias = 1.25f;
            QualitySettings.globalTextureMipmapLimit = 0;
#else
            QualitySettings.vSyncCount = 1;
            QualitySettings.antiAliasing = 2;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable;
            QualitySettings.shadowResolution = ShadowResolution.High;
            QualitySettings.shadowProjection = ShadowProjection.CloseFit;
            QualitySettings.shadowCascades = 2;
            QualitySettings.shadowDistance = 68f;
            QualitySettings.lodBias = 1.6f;
            QualitySettings.globalTextureMipmapLimit = 0;
#endif
        }

        private void Start()
        {
            if (fieldMissions == null) fieldMissions = GetComponent<FieldMissionSystem>();
            if (ambienceAudio == null) ambienceAudio = GetComponent<MarsAmbienceAudio>();
            if (nightVfx == null) nightVfx = FindObjectOfType<BaseNightAndVfxController>();
            if (cinemaDirector == null) cinemaDirector = GetComponent<MissionCinemaDirector>() ?? FindObjectOfType<MissionCinemaDirector>() ?? gameObject.AddComponent<MissionCinemaDirector>();
            if (landmarks == null || landmarks.Length == 0)
                landmarks = FindObjectsOfType<FieldLandmarkInteractable>();

            if (astronaut != null)
            {
                _astronautSpawnPos = astronaut.transform.position;
                astronaut.OnInspectRequested += HandleInspectModule;
                astronaut.OnLandmarkRequested += HandleScanLandmark;
                astronaut.OnCrystalScanRequested += HandleCrystalScan;
                astronaut.OnEngineeringRequested += HandleOutdoorEngineering;
                astronaut.OnDoorToggled += _ =>
                {
                    sfx?.PlayDoorSlide();
                    RefreshHud();
                };
                astronaut.OnWorkstationUsed += HandleInteriorWorkstation;
                astronaut.OnJumpTriggered += () =>
                {
                    sfx?.PlayJump();
                    fieldMissions?.RecordJump(resources);
                    RefreshHud();
                };
                astronaut.OnFootstep += () => sfx?.PlayFootstep();
                astronaut.OnWavePerformed += () =>
                {
                    sfx?.PlayRadioBlip();
                    fieldMissions?.RecordCrewGreeting(resources);
                    RefreshHud();
                };
                astronaut.SetControlsEnabled(false);
            }

            if (titleDebriefUI != null)
            {
                titleDebriefUI.OnHeroSelectionChanged += HandlePreviewHero;
                titleDebriefUI.OnSpecSelectionChanged += _ => sfx?.PlayClick();
                titleDebriefUI.OnStartMissionRequested += HandleLaunchRequested;
                titleDebriefUI.OnNewMissionRequested += HandleNewMissionWithFreshWeather;
                titleDebriefUI.OnOpenRealDataInfoRequested += OpenDataModal;
            }

            if (heroShowcase != null)
            {
                heroShowcase.OnHeroClicked3D += idx =>
                {
                    sfx?.PlayRadioBlip();
                    titleDebriefUI?.SelectHero(idx);
                };
            }

            if (fieldMissions != null)
            {
                fieldMissions.OnToastNotification += (uz, en, isQuest) =>
                {
                    if (isQuest) sfx?.PlayQuestComplete();
                    hud?.ShowToast(uz, en);
                    RefreshHud();
                };
                fieldMissions.OnQuestsChanged += RefreshHud;
            }

            if (nasaClient != null)
            {
                nasaClient.OnDataUpdated += RefreshHud;
                nasaClient.FetchLiveDonki();
            }

            _drone = FindObjectOfType<IngenuityDroneController>();
            if (_drone == null)
            {
                var droneHost = new GameObject("IngenuityMarsHelicopterSystem");
                _drone = droneHost.AddComponent<IngenuityDroneController>();
            }
            _drone.InitializeDrone(new Vector3(-15f, 0f, -15f));
            cameraController?.SetDroneTarget(_drone.DroneTransform);

            if (hud != null)
            {
                _judgeOverlay = GetComponent<JudgeDemoOverlay>() ?? gameObject.AddComponent<JudgeDemoOverlay>();
                _judgeOverlay.Initialize(this, cameraController, _drone, hud.transform.parent);

                _radarOverlay = GetComponent<DeepSpaceRadarOverlay>() ?? gameObject.AddComponent<DeepSpaceRadarOverlay>();
                _radarOverlay.Initialize(this, hud.transform.parent);

                _capcomOverlay = GetComponent<CapcomAdvisorOverlay>() ?? gameObject.AddComponent<CapcomAdvisorOverlay>();
                _capcomOverlay.Initialize(this, resources, hud.transform.parent);

                _compassOverlay = GetComponent<CompassAndWaypointsOverlay>() ?? gameObject.AddComponent<CompassAndWaypointsOverlay>();
                _compassOverlay.Initialize(
                    hud.transform.parent,
                    astronaut != null ? astronaut.transform : null,
                    rover != null ? rover.transform : null,
                    () => cameraController != null && cameraController.IsRoverDriveMode,
                    () => Phase == GamePhase.Playing);

                _spectrometerUI = GetComponent<SpectrometerModalUI>() ?? gameObject.AddComponent<SpectrometerModalUI>();
                _spectrometerUI.Build(hud.transform.parent);

                _photoCapturer = GetComponent<MissionPhotoCapturer>() ?? gameObject.AddComponent<MissionPhotoCapturer>();
                _photoCapturer.Build(hud.transform.parent);

                _pipOverlay = GetComponent<PipTelemetryCameraOverlay>() ?? gameObject.AddComponent<PipTelemetryCameraOverlay>();
                _pipOverlay.Initialize(
                    hud.transform.parent,
                    rover != null ? rover.transform : null,
                    _drone != null ? _drone.transform : null,
                    () => Phase == GamePhase.Playing);

                _emergencyOverride = GetComponent<EmergencyOverrideModalUI>() ?? gameObject.AddComponent<EmergencyOverrideModalUI>();
                _emergencyOverride.Build(hud.transform.parent);

                _mobileTouchOverlay = GetComponent<MobileTouchOverlay>() ?? gameObject.AddComponent<MobileTouchOverlay>();
                _mobileTouchOverlay.Initialize(hud.transform.parent, () => Phase == GamePhase.Playing);
            }

            _powerConduits = FindObjectOfType<OutpostPowerConduits>() ?? new GameObject("OutpostPowerConduits").AddComponent<OutpostPowerConduits>();
            _powerConduits.Initialize();

            if (hud != null)
            {
                _builderSystem = GetComponent<OutpostBuilderSystem>() ?? gameObject.AddComponent<OutpostBuilderSystem>();
                _builderSystem.Initialize(
                    hud.transform.parent,
                    astronaut != null ? astronaut.transform : null,
                    resources,
                    _powerConduits,
                    sfx,
                    (uz, en) => hud?.ShowToast(uz, en, 3.8f),
                    RefreshAllUI,
                    () => Phase == GamePhase.Playing);
            }

            _meteorDefense = FindObjectOfType<MeteorDefenseSystem>() ?? new GameObject("MeteorDefenseSystem").AddComponent<MeteorDefenseSystem>();
            _meteorDefense.Initialize(
                resources,
                cameraController,
                sfx,
                (uz, en) => hud?.ShowToast(uz, en, 4.0f),
                RefreshAllUI,
                () => Phase == GamePhase.Playing);

            _lavaAndFlag = FindObjectOfType<LavaTubeAndFlagSystem>() ?? new GameObject("LavaTubeAndFlagSystem").AddComponent<LavaTubeAndFlagSystem>();
            _lavaAndFlag.Initialize(
                astronaut != null ? astronaut.transform : null,
                resources,
                sfx,
                (uz, en) => hud?.ShowToast(uz, en, 4.2f),
                RefreshAllUI,
                () => Phase == GamePhase.Playing);

            _autoShowcase = GetComponent<AutoShowcaseDirector>() ?? gameObject.AddComponent<AutoShowcaseDirector>();
            _autoShowcase.Initialize(
                hud != null ? hud.transform.parent : null,
                cameraController,
                astronaut,
                _drone,
                rover,
                _meteorDefense,
                _builderSystem,
                _lavaAndFlag,
                nightVfx,
                sfx,
                () => Phase == GamePhase.Playing,
                RefreshAllUI);

            if (rover != null)
            {
                cameraController?.SetRoverTarget(rover.transform);
                rover.OnManualDrillTriggered += HandleRoverManualDrill;
            }

            _skyObjects = FindObjectOfType<MarsNightSkyObjects>() ?? new GameObject("MarsNightSkyObjects").AddComponent<MarsNightSkyObjects>();
            _skyObjects.EnsureBuilt();

            _dustDevil = FindObjectOfType<MarsDustDevil>() ?? new GameObject("MarsDustDevilSystem").AddComponent<MarsDustDevil>();
            _dustDevil.Initialize(astronaut != null ? astronaut.transform : null, cameraController, resources);
            _dustDevil.OnSolarArrayDusted += () =>
            {
                sfx?.PlayAlert();
                _capcomOverlay?.PulseComms();
                hud?.ShowToast(
                    "MARS QUYUNI (DUST DEVIL)! Quyosh panellariga chang o'tirmoqda — Rover'ni yuboring!",
                    "MARS DUST DEVIL! Vortex swept past Solar Array — assign Rover to Clean Solar!", 4.4f);
            };

            LocalizationMgr.OnLanguageChanged += RefreshAllUI;

            EnterTitleState();
        }

        private void OnDestroy()
        {
            LocalizationMgr.OnLanguageChanged -= RefreshAllUI;
            if (nasaClient != null)
                nasaClient.OnDataUpdated -= RefreshHud;
            if (titleDebriefUI != null)
            {
                titleDebriefUI.OnHeroSelectionChanged -= HandlePreviewHero;
                titleDebriefUI.OnStartMissionRequested -= HandleLaunchRequested;
                titleDebriefUI.OnNewMissionRequested -= HandleNewMissionWithFreshWeather;
                titleDebriefUI.OnOpenRealDataInfoRequested -= OpenDataModal;
            }
        }

        public void EnterTitleState()
        {
            Phase = GamePhase.Title;
            _launching = false;
            if (cameraController != null)
            {
                cameraController.IsTitleMode = true;
                cameraController.IsHeroPreviewMode = true;
            }
            int activeHero = titleDebriefUI != null ? titleDebriefUI.SelectedHeroIndex : 0;
            if (heroShowcase != null)
            {
                heroShowcase.SetShowcaseActive(true);
                heroShowcase.SelectHero(activeHero, triggerWave: true);
            }
            if (astronaut != null)
            {
                astronaut.SetControlsEnabled(false);
                astronaut.SelectHero(activeHero, true);
            }
            if (titleDebriefUI != null)
            {
                titleDebriefUI.ShowTitle();
                titleDebriefUI.PlayRealPhotoTransitionOnce();
            }
            if (hud != null) hud.gameObject.SetActive(false);
            if (inspectorUI != null) inspectorUI.Hide();
            if (dilemmaUI != null) dilemmaUI.Hide();
            if (dataModalUI != null) dataModalUI.Hide();
        }

        private void HandlePreviewHero(int heroIndex)
        {
            sfx?.PlayRadioBlip();
            heroShowcase?.SelectHero(heroIndex, triggerWave: true);
            astronaut?.SelectHero(heroIndex, true);
        }

        private void HandleLaunchRequested(string cadetName, int heroIdx, CadetSpecialization spec)
        {
            if (_launching) return;
            fieldMissions?.SetCadetProfile(cadetName, heroIdx, spec);
            StartCoroutine(LaunchCountdownSequence());
        }

        public void StartNewMission()
        {
            if (_launching) return;
            if (titleDebriefUI != null)
            {
                string nm = titleDebriefUI.GetCurrentCadetName();
                fieldMissions?.SetCadetProfile(nm, titleDebriefUI.SelectedHeroIndex, titleDebriefUI.SelectedSpec);
            }
            StartCoroutine(LaunchCountdownSequence());
        }

        private IEnumerator LaunchCountdownSequence()
        {
            _launching = true;
            _outroRunning = false;
            sfx?.PlayClick();
            heroShowcase?.SetShowcaseActive(false);

            if (cameraController != null)
            {
                cameraController.IsTitleMode = true;
                cameraController.IsHeroPreviewMode = false; // Pull back across whole base & rocket
            }

            string cadet = fieldMissions != null ? fieldMissions.CadetName : "Kadet";
            int heroIdx = fieldMissions != null ? fieldMissions.SelectedHeroIndex : 0;
            CadetSpecialization spec = fieldMissions != null ? fieldMissions.Specialization : CadetSpecialization.BotanyLife;

            // Step 2: Print & stamp NASA Commander ID Card
            sfx?.PlayCountdownTick(true);
            if (titleDebriefUI != null)
                yield return StartCoroutine(titleDebriefUI.ShowCommanderIdCardStampRoutine(cadet, heroIdx, spec));

            // Step 3: Entry Drop Capsule Landing Cutscene -> Hatch Opens -> Selected Hero Exits
            Phase = GamePhase.IntroLanding;
            titleDebriefUI?.HideAll();
            if (cameraController != null)
            {
                cameraController.IsTitleMode = false;
                cameraController.IsHeroPreviewMode = false;
            }

            if (astronaut != null)
                astronaut.SelectHero(heroIdx, false);

            if (cinemaDirector != null)
            {
                yield return StartCoroutine(cinemaDirector.PlayCapsuleLandingRoutine(
                    astronaut,
                    cameraController,
                    sfx,
                    _astronautSpawnPos,
                    (uz, en) => titleDebriefUI?.ShowCinemaSubtitle(uz, en)));
            }

            BeginPlayImmediately();
            _launching = false;
        }

        private void HandleNewMissionWithFreshWeather()
        {
            sfx?.PlayClick();
            nasaClient?.CycleWeatherScenario();
            StartNewMission();
        }

        private void BeginPlayImmediately()
        {
            cinemaDirector?.ResetMarsRocketPose();
            heroShowcase?.SetShowcaseActive(false);
            resources.ResetMission();
            fieldMissions?.ApplySpecializationBonus(resources);
            fieldMissions?.ResetQuests();

            if (landmarks != null)
            {
                foreach (var lm in landmarks)
                    lm?.ResetForNewMission();
            }

            CurrentSol = 1;
            SolElapsed = 0f;
            _dilemmaTriggeredThisSol = false;
            _nightFreezeToastShown = false;
            _judgeDustStormActive = false;

            if (astronaut != null)
            {
                if (!astronaut.gameObject.activeSelf) astronaut.gameObject.SetActive(true);
                var cc = astronaut.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                astronaut.transform.position = _astronautSpawnPos;
                if (cc != null) cc.enabled = true;
                astronaut.SelectHero(fieldMissions != null ? fieldMissions.SelectedHeroIndex : 0, true);
                astronaut.SetControlsEnabled(true);
            }

            if (rover != null) rover.SetTask(RoverTaskType.IdlePatrol);

            Phase = GamePhase.Playing;
            if (cameraController != null)
            {
                cameraController.IsTitleMode = false;
                cameraController.IsHeroPreviewMode = false;
                cameraController.SetOverviewMode(false);
            }

            if (titleDebriefUI != null) titleDebriefUI.HideAll();
            if (hud != null) hud.gameObject.SetActive(true);
            if (inspectorUI != null) inspectorUI.Hide();
            if (dilemmaUI != null) dilemmaUI.Hide();

            ApplyWeatherForCurrentSol();
            RefreshAllUI();

            string cName = fieldMissions != null ? fieldMissions.CadetName : "Kadet";
            hud?.ShowToast(
                $"Missiya boshlandi, {cName}! Binolarni bosing yoki krater nuqtalarini [E] bilan skanerlang.",
                $"Mission live, {cName}! Click buildings or scan crater sites with [E].", 5f);
        }

        private void Update()
        {
            Update3DWorldVisuals();

            if (rover != null && rover.ManualDriveEnabled && (cameraController == null || !cameraController.IsRoverDriveMode || Phase != GamePhase.Playing))
            {
                SetRoverManualDriveState(false);
            }

            if (!_outroRunning && Input.GetKeyDown(KeyCode.F9) && (Phase == GamePhase.Playing || Phase == GamePhase.DilemmaOpen))
            {
                TriggerOutroVictoryNow();
                return;
            }

            if (Phase != GamePhase.Playing) return;

            if (resources != null && (resources.power < 24f || resources.shielding < 24f) &&
                _crisisTriggeredSol != CurrentSol && _emergencyOverride != null && !_emergencyOverride.IsOpen)
            {
                _crisisTriggeredSol = CurrentSol;
                TriggerEmergencyCrisisModal();
            }

            var weather = nasaClient != null ? nasaClient.GetWeatherForSol(CurrentSol) : null;
            float baseDust = weather != null ? weather.dustOpacity : 0.35f;
            float dust = _judgeDustStormActive ? 0.94f : baseDust;
            ambienceAudio?.SetRadiationAlert(resources != null && (resources.shielding < 35f || _judgeDustStormActive));

            SolElapsed += Time.deltaTime;
            float solProgress = Mathf.Clamp01(SolElapsed / SolDurationSeconds);
            bool isNight = solProgress >= 0.66f;

            if (atmosphere != null)
                atmosphere.SetSolTime(Mathf.Lerp(0.14f, 0.94f, solProgress));

            resources.TickRealtime(Time.deltaTime, dust, isNight);

            if (resources.telescopeMode && !resources.paleBlueDotCaptured && resources.telescopeObsSeconds >= 2.2f)
                CapturePaleBlueDotReward();

            if (astronaut != null)
            {
                float darkPenalty = (isNight && resources.telescopeMode) ? 0.72f : 1f;
                astronaut.SpeedMultiplier = resources.EfficiencyMultiplier * darkPenalty;
            }

            if (resources.nightFreezeActive && !_nightFreezeToastShown)
            {
                _nightFreezeToastShown = true;
                sfx?.PlayAlert();
                hud?.ShowToast(
                    "-80°C TUNGI SOVUQ! Quvurlar muzlamasligi uchun ISITISH tugmasini yoqing!",
                    "-80°C NIGHT FREEZE! Turn ON Base HEATERS before water & O2 pipes burst!", 5.2f);
            }

            // Trigger daily NASA real-data dilemma around mid-Sol (~48%)
            if (!_dilemmaTriggeredThisSol && solProgress >= 0.48f)
            {
                _dilemmaTriggeredThisSol = true;
                OpenDailyDilemma();
                return;
            }

            if (SolElapsed >= SolDurationSeconds)
            {
                CompleteCurrentSol();
                return;
            }

            if (resources.IsFailed(out string failUz, out string failEn))
            {
                FinishMission(false, failUz, failEn);
                return;
            }

            RefreshHud();
        }

        public void ForceAdvanceSol()
        {
            if (Phase != GamePhase.Playing) return;
            sfx?.PlayClick();

            if (!_dilemmaTriggeredThisSol)
            {
                _dilemmaTriggeredThisSol = true;
                OpenDailyDilemma();
                return;
            }

            CompleteCurrentSol();
        }

        private void OpenDailyDilemma()
        {
            Phase = GamePhase.DilemmaOpen;
            if (astronaut != null) astronaut.SetControlsEnabled(false);
            if (inspectorUI != null) inspectorUI.Hide();

            var dilemma = dilemmaEngine.BuildDilemmaForSol(CurrentSol, nasaClient, resources);
            if (dilemma.isSolarFlare || dilemma.isMeteorStrike || dilemma.isSuitLeak)
            {
                sfx?.PlayAlert();
                if (dilemma.isSolarFlare)
                {
                    atmosphere?.TriggerSolarFlare(6f);
                    TriggerShieldVisualFlare();
                    if (resources.shielding < 45f && !resources.IsBunkerActive && !resources.cropsWilted)
                    {
                        resources.cropsWilted = true;
                        resources.AddLog(CurrentSol,
                            $"Sol {CurrentSol} (Radiatsiya Bo'roni): Qalqon pastligi sabab issiqxona o'simliklari kuydi!",
                            $"Sol {CurrentSol} (Radiation Storm): Low shield caused hydroponic crops to wilt!",
                            true);
                    }
                }
                if (dilemma.isMeteorStrike && nightVfx != null)
                {
                    nightVfx.TriggerMeteorImpact(new Vector3(11.5f, 0f, -2.5f));
                }
            }
            else
            {
                sfx?.PlayRadioBlip();
            }

            dilemmaUI?.Show(dilemma, OnDilemmaOptionChosen);
        }

        private void OnDilemmaOptionChosen(DilemmaOption opt, MarsDilemma dilemma)
        {
            sfx?.PlayClick();
            resources.ApplyDirectDelta(opt.dPower, opt.dLife, opt.dShield, opt.dScience, opt.dFuel, opt.dMorale);

            if (opt.wiltCrops) resources.cropsWilted = true;
            if (opt.clearDust) resources.solarDust = Mathf.Max(0f, resources.solarDust - 0.55f);
            if (opt.addRegolith && resources.regolithBlocks < 4) resources.regolithBlocks++;
            if (opt.triggerRadioPulse) TriggerCommsPulse();
            if (opt.activateBunker) resources.ActivateEmergencyBunker();
            if (opt.triggerMeteorDamage)
            {
                resources.meteorDamaged = true;
                nightVfx?.TriggerMeteorImpact(new Vector3(11.5f, 0f, -2.5f));
            }
            if (opt.triggerAntennaTilt) resources.antennaMisaligned = true;

            resources.AddLog(
                CurrentSol,
                $"Sol {CurrentSol} ({dilemma.titleUz}): {opt.labelUz} -> {opt.costHintUz}",
                $"Sol {CurrentSol} ({dilemma.titleEn}): {opt.labelEn} -> {opt.costHintEn}",
                opt.wiltCrops || opt.dPower <= -14f || opt.dLife <= -10f || opt.dShield <= -12f);

            dilemmaUI?.Hide();

            if (resources.IsFailed(out string failUz, out string failEn))
            {
                FinishMission(false, failUz, failEn);
                return;
            }

            Phase = GamePhase.Playing;
            if (astronaut != null) astronaut.SetControlsEnabled(true);
            RefreshAllUI();
        }

        private void CompleteCurrentSol()
        {
            var weather = nasaClient != null ? nasaClient.GetWeatherForSol(CurrentSol) : null;
            float baseDust = weather != null ? weather.dustOpacity : 0.35f;
            float dust = _judgeDustStormActive ? 0.94f : baseDust;
            ambienceAudio?.SetRadiationAlert(resources != null && (resources.shielding < 35f || _judgeDustStormActive));

            resources.ResolveEndOfSol(CurrentSol, dust);
            sfx?.PlaySolComplete();

            if (resources.IsFailed(out string failUz, out string failEn))
            {
                FinishMission(false, failUz, failEn);
                return;
            }

            if (CurrentSol >= MaxSols)
            {
                bool fuelOk = resources.rocketFuel >= 100f;
                string winUz = fuelOk
                    ? "AJOYIB! 7 Sol omon qoldingiz, Sabatier raketa yoqilg'isi 100% ga to'ldi va ekipaj Yerga uchishga tayyor!"
                    : "Ekipaj 7 Sol omon qoldi! Lekin Sabatier raketa yoqilg'isi 100% ga yetmagani uchun Yerga qaytishga yana 10 kun kutish kerak.";
                string winEn = fuelOk
                    ? "AWESOME! Crew survived 7 Sols with 100% Sabatier Rocket Fuel — cleared for launch home to Earth!"
                    : "Crew survived 7 Sols! However Sabatier Fuel < 100% — crew must wait 10 more Sols before launch home.";
                StartOutroSequence(winUz, winEn);
                return;
            }

            CurrentSol++;
            SolElapsed = 0f;
            _dilemmaTriggeredThisSol = false;
            _nightFreezeToastShown = false;
            if (landmarks != null)
            {
                foreach (var lm in landmarks) lm?.ResetForNewSol();
            }
            ApplyWeatherForCurrentSol();
            RefreshAllUI();
        }

        /// <summary>
        /// Triggers the full 3D Outro Sequence (Base illumination + Dish Earth Signal) anytime via F9 or HUD Finish button,
        /// then opens the Junior Mars Commander Certificate ONLY after the 3D cutscene finishes.
        /// </summary>
        public void TriggerOutroVictoryNow()
        {
            if (_outroRunning || Phase == GamePhase.Title || Phase == GamePhase.IntroLanding || Phase == GamePhase.OutroSequence || Phase == GamePhase.Debrief)
                return;

            sfx?.PlayClick();
            bool fuelOk = resources != null && resources.rocketFuel >= 100f;
            string winUz = fuelOk
                ? $"Missiya muvaffaqiyatli yakunlandi! Sol {CurrentSol} da Yerga to'liq telemetriya va Sabatier yoqilg'i hisoboti uzatildi."
                : $"Missiya muvaffaqiyatli yakunlandi! Sol {CurrentSol} natijalari va NASA ilmiy ma'lumotlari Yerga muvaffaqiyatli uzatildi.";
            string winEn = fuelOk
                ? $"Mission Victory! Sol {CurrentSol} telemetry & full Sabatier fuel logs transmitted to NASA Earth Station."
                : $"Mission Complete! Sol {CurrentSol} survival & NASA science telemetry safely transmitted to Earth Station.";
            StartOutroSequence(winUz, winEn);
        }

        private void StartOutroSequence(string reasonUz, string reasonEn)
        {
            if (_outroRunning) return;
            resources?.RecordBlackBoxPoint(CurrentSol);
            StartCoroutine(OutroSequenceRoutine(reasonUz, reasonEn));
        }

        private IEnumerator OutroSequenceRoutine(string reasonUz, string reasonEn)
        {
            _outroRunning = true;
            Phase = GamePhase.OutroSequence;
            if (astronaut != null) astronaut.SetControlsEnabled(false);
            if (hud != null) hud.gameObject.SetActive(false);
            if (inspectorUI != null) inspectorUI.Hide();
            if (dilemmaUI != null) dilemmaUI.Hide();
            if (dataModalUI != null) dataModalUI.Hide();

            if (cameraController != null)
                cameraController.SetOverviewMode(false);

            Transform centerT = cameraController != null ? cameraController.outpostCenter : null;
            if (cinemaDirector != null)
            {
                yield return StartCoroutine(cinemaDirector.PlayOutroEarthSignalRoutine(
                    nightVfx,
                    moduleVisuals,
                    centerT,
                    cameraController,
                    sfx,
                    (uz, en) => titleDebriefUI?.ShowCinemaSubtitle(uz, en)));
            }

            _outroRunning = false;
            FinishMission(true, reasonUz, reasonEn);
        }

        private void FinishMission(bool survived, string reasonUz, string reasonEn)
        {
            Phase = GamePhase.Debrief;
            if (astronaut != null) astronaut.SetControlsEnabled(false);
            if (inspectorUI != null) inspectorUI.Hide();
            if (dilemmaUI != null) dilemmaUI.Hide();
            if (cameraController != null) cameraController.SetOverviewMode(true);

            if (survived) sfx?.PlayVictory();
            else sfx?.PlayAlert();

            titleDebriefUI?.ShowDebrief(survived, CurrentSol, reasonUz, reasonEn, resources, fieldMissions);
        }

        public void HandleInspectModule(ModuleType type)
        {
            if (Phase != GamePhase.Playing) return;
            sfx?.PlayClick();
            inspectorUI?.Show(type, resources, AssignRoverTask, RefreshAllUI);
        }

        public void HandleScanLandmark(FieldLandmarkInteractable lm)
        {
            if (Phase != GamePhase.Playing || lm == null) return;
            sfx?.PlayScanPing();

            if (lm.TryScan(out _))
            {
                resources?.ApplyDirectDelta(lm.rewardPower, lm.rewardLife, lm.rewardShield, lm.rewardScience);
                if (lm.grantRegolithBlock && resources != null && resources.regolithBlocks < 4)
                    resources.regolithBlocks++;

                string nameUz = HudController.GetLandmarkNameUz(lm.landmarkType);
                string nameEn = HudController.GetLandmarkNameEn(lm.landmarkType);
                hud?.ShowToast(
                    $"NAMUNA SKANERLANDI: {nameUz} (+{lm.rewardScience:0}% Ilm)",
                    $"SITE SCANNED: {nameEn} (+{lm.rewardScience:0}% Sci)");
            }
            else
            {
                hud?.ShowToast(
                    "Bu nuqta ushbu Sol da skanerlangan — yangi Sol da yana tekshiring!",
                    "Already scanned this Sol — revisit next Sol for fresh readings!", 2.8f);
            }

            fieldMissions?.RecordLandmarkScan(lm.landmarkType, resources);
            RefreshAllUI();
        }

        public void HandleInteriorWorkstation(InteriorWorkstation ws)
        {
            if (Phase != GamePhase.Playing || ws == null) return;
            if (ws.TryExecute(resources, out string msgUz, out string msgEn))
            {
                sfx?.PlayQuestComplete();
                fieldMissions?.RecordInteriorTask(ws.taskKind, resources);
            }
            else
                sfx?.PlayClick();

            hud?.ShowToast(msgUz, msgEn, 3.8f);
            RefreshAllUI();
        }

        public void HandleCrystalScan(CrystalScanTarget crystal)
        {
            if (Phase != GamePhase.Playing || crystal == null) return;
            if (nightVfx != null && astronaut != null)
            {
                Vector3 from = astronaut.transform.position + Vector3.up * 1.45f;
                Vector3 to = crystal.transform.position + Vector3.up * 0.45f;
                string holoTag = crystal.yieldsWaterIce ? "H2O SUV-MUZ!" : "Fe2O3 MINERAL!";
                nightVfx.FireCrystalLaser(from, to, holoTag);
            }

            if (crystal.TryLaserScan(resources, CurrentSol, out string msgUz, out string msgEn))
            {
                sfx?.PlayLaserZap();
                sfx?.PlayScanPing();
                fieldMissions?.RecordLandmarkScan(
                    crystal.yieldsWaterIce ? FieldLandmarkType.IceCoreDrill : FieldLandmarkType.AncientLakebedFossil,
                    resources);

                if (_spectrometerUI != null && !_spectrometerUI.IsOpen)
                {
                    if (astronaut != null && (rover == null || !rover.ManualDriveEnabled))
                        astronaut.SetControlsEnabled(false);

                    _spectrometerUI.OpenForCrystal(crystal, (bonusWon, elem) =>
                    {
                        if (astronaut != null && Phase == GamePhase.Playing && (rover == null || !rover.ManualDriveEnabled))
                            astronaut.SetControlsEnabled(true);

                        if (bonusWon)
                        {
                            resources?.ApplyDirectDelta(0f, 0f, 0f, 8f, 5f, 3f);
                            sfx?.PlayQuestComplete();
                            hud?.ShowToast(
                                $"SPEKTROMETR 2x BONUS ({elem}): +8% Ilmiy • +5% Yoqilg'i!",
                                $"SPECTROMETER 2x BONUS ({elem}): +8% Science • +5% Fuel!", 3.8f);
                            RefreshAllUI();
                        }
                    });
                }
            }
            else
            {
                sfx?.PlayClick();
            }

            hud?.ShowToast(msgUz, msgEn, 4.2f);
            RefreshAllUI();
        }

        public void HandleOutdoorEngineering(OutdoorEngineeringTarget eng)
        {
            if (Phase != GamePhase.Playing || eng == null) return;
            if (eng.TryInteract(resources, CurrentSol, out string msgUz, out string msgEn))
                sfx?.PlayQuestComplete();
            else
                sfx?.PlayClick();

            hud?.ShowToast(msgUz, msgEn, 4.2f);
            RefreshAllUI();
        }

        public void ToggleHeaters()
        {
            if (Phase != GamePhase.Playing || resources == null) return;
            sfx?.PlayClick();
            resources.heatersEnabled = !resources.heatersEnabled;
            hud?.ShowToast(
                resources.heatersEnabled
                    ? "Baza Isitgichlari YOQILDI! (-80°C quvur muzlashidan himoya)"
                    : "Baza Isitgichlari O'CHIRILDI (energiya tejalmoqda).",
                resources.heatersEnabled
                    ? "Base Heaters TURNED ON! (Protected from -80°C Night Freeze)"
                    : "Base Heaters TURNED OFF (conserving power).",
                3.0f);
            RefreshHud();
        }

        public void ToggleTelescopeMode()
        {
            if (Phase != GamePhase.Playing || resources == null) return;
            sfx?.PlayRadioBlip();
            resources.telescopeMode = !resources.telescopeMode;
            hud?.ShowToast(
                resources.telescopeMode
                    ? "TELESKOP REJIMI YOQILDI! Tashqi chiroqlar o'chdi — tungi yulduzlar va Yer kuzatuvi +Ilm beradi (yurish biroz sekin)."
                    : "Teleskop rejimi o'chirildi — baza chiroqlari qayta yondi.",
                resources.telescopeMode
                    ? "TELESCOPE DARK-SKY MODE ON! Floodlights off — observing Earth & stars grants +Science (slower movement in dark)."
                    : "Telescope mode off — exterior floodlights restored.",
                3.6f);
            RefreshHud();
        }

        public void ActivateEmergencyBunker()
        {
            if (Phase != GamePhase.Playing || resources == null) return;
            if (resources.IsBunkerActive)
            {
                sfx?.PlayClick();
                hud?.ShowToast("Qutqaruv Bunkeri allaqachon faol!", "Emergency Bunker is already active!", 2.5f);
                return;
            }
            sfx?.PlayAlert();
            resources.ActivateEmergencyBunker();
            resources.AddLog(CurrentSol,
                $"Sol {CurrentSol}: Ekipaj yer osti QUTQARUV BUNKERIga yashirildi (14s radiatsiyadan 100% himoya!).",
                $"Sol {CurrentSol}: Crew sheltered in underground EMERGENCY BUNKER (14s 100% radiation shield!).",
                false);
            hud?.ShowToast(
                "QUTQARUV BUNKERI FAOL! Barcha tizimlar kutish rejimida — ekipaj radiatsiyadan 100% himoyalandi!",
                "EMERGENCY BUNKER ACTIVE! Systems powered down — crew 100% shielded from radiation!", 4.5f);
            RefreshAllUI();
        }

        public void AssignRoverTask(RoverTaskType task)
        {
            sfx?.PlayRadioBlip();
            SetRoverManualDriveState(false);
            resources.currentRoverTask = task;
            if (rover != null) rover.SetTask(task);
            fieldMissions?.RecordRoverTask(task, resources);
            RefreshAllUI();
        }

        public void ToggleRoverDriveMode()
        {
            if (Phase != GamePhase.Playing || rover == null) return;
            bool next = !(cameraController != null && cameraController.IsRoverDriveMode);
            sfx?.PlayRadioBlip();
            SetRoverManualDriveState(next);
            hud?.ShowToast(
                next ? "PERSEVERANCE ROVER BOSHQARUVI YOQILDI! [WASD]: Haydash • [E]/[Space]: Burg'ulash" : "Astronavt boshqaruviga qaytildi.",
                next ? "PERSEVERANCE ROVER DRIVE ON! [WASD]: Drive • [E]/[Space]: Laser Drill" : "Returned to Astronaut control.", 3.5f);
            _judgeOverlay?.RefreshLabels();
            RefreshHud();
        }

        private void SetRoverManualDriveState(bool enabled)
        {
            if (rover != null) rover.SetManualDrive(enabled);
            if (cameraController != null)
            {
                if (enabled && rover != null) cameraController.SetRoverTarget(rover.transform);
                cameraController.SetRoverDriveMode(enabled);
            }
            if (astronaut != null)
            {
                astronaut.SetControlsEnabled(!enabled && Phase == GamePhase.Playing && (_spectrometerUI == null || !_spectrometerUI.IsOpen));
            }
        }

        private void HandleRoverManualDrill(CrystalScanTarget crystal, FieldLandmarkInteractable landmark)
        {
            if (Phase != GamePhase.Playing) return;
            sfx?.PlayLaserZap();
            if (crystal != null)
            {
                HandleCrystalScan(crystal);
                return;
            }
            if (landmark != null)
            {
                HandleScanLandmark(landmark);
                return;
            }
            resources?.ApplyDirectDelta(0f, 0f, 0f, 1.5f);
            sfx?.PlayScanPing();
            hud?.ShowToast(
                "Perseverance chang qatlamini burg'uladi (+1.5% Ilmiy)",
                "Perseverance drilled Mars regolith core (+1.5% Science)", 2.8f);
            RefreshAllUI();
        }

        public void CaptureMissionPhoto()
        {
            if (Phase != GamePhase.Playing || _photoCapturer == null) return;
            sfx?.PlayShutterClick();
            string cmdName = fieldMissions != null ? fieldMissions.CadetName : "KADET";
            _photoCapturer.CaptureMarsPhoto(cmdName, CurrentSol, path =>
            {
                string file = string.IsNullOrEmpty(path) ? "Desktop" : System.IO.Path.GetFileName(path);
                hud?.ShowToast(
                    $"MARS FOTOSI SAQLANDI: {file}",
                    $"MARS PHOTO SAVED: {file}", 3.8f);
            });
        }

        public void ToggleBuildMode()
        {
            if (Phase != GamePhase.Playing || _builderSystem == null) return;
            _builderSystem.ToggleBuildMode();
            _judgeOverlay?.RefreshLabels();
        }

        public void PlantCeremonialFlag()
        {
            if (Phase != GamePhase.Playing || _lavaAndFlag == null) return;
            _lavaAndFlag.PlantCeremonialFlag();
        }

        public void TogglePipCamera()
        {
            if (Phase != GamePhase.Playing || _pipOverlay == null) return;
            sfx?.PlayClick();
            _pipOverlay.ToggleVisible();
        }

        public void ToggleTouchControls()
        {
            sfx?.PlayClick();
            _mobileTouchOverlay?.ToggleForceTouch();
        }

        public void ToggleAutoShowcase()
        {
            if (Phase != GamePhase.Playing || _autoShowcase == null) return;
            _autoShowcase.ToggleShowcase();
        }

        public void TriggerEmergencyCrisisModal()
        {
            if (Phase != GamePhase.Playing || _emergencyOverride == null || _emergencyOverride.IsOpen) return;
            sfx?.PlayAlert();
            if (astronaut != null && (rover == null || !rover.ManualDriveEnabled))
                astronaut.SetControlsEnabled(false);

            _emergencyOverride.OpenCrisis(stabilized =>
            {
                if (astronaut != null && Phase == GamePhase.Playing && (rover == null || !rover.ManualDriveEnabled))
                    astronaut.SetControlsEnabled(true);

                if (stabilized)
                {
                    sfx?.PlayQuestComplete();
                    resources?.ApplyDirectDelta(16f, 12f, 15f, 6f);
                    resources?.AddTimeCapsuleArtifact(
                        "Apollo-13 Inqiroz Konsoli orqali baza qutqarildi!",
                        "Stabilized critical outpost crisis via Apollo-13 Override!");
                    hud?.ShowToast(
                        "INQIROZ BARTARAF ETILDI! (+16% Quvvat • +15% Qalqon • +12% Hayot)",
                        "EMERGENCY STABILIZED! (+16% Power • +15% Shield • +12% Life)", 4.2f);
                }
                else
                {
                    sfx?.PlayClick();
                    hud?.ShowToast(
                        "Inqiroz muddati tugadi — tizimlar zaxira rejimda.",
                        "Override window closed — running on backup bus.", 3.5f);
                }
                RefreshAllUI();
            });
        }

        public void CycleRoverTask()
        {
            int next = ((int)resources.currentRoverTask + 1) % 4;
            AssignRoverTask((RoverTaskType)next);
        }

        public void ToggleCameraMode()
        {
            sfx?.PlayClick();
            cameraController?.ToggleViewMode();
            RefreshHud();
        }

        public void OpenDataModal()
        {
            sfx?.PlayClick();
            dataModalUI?.Show(nasaClient);
        }

        public void ToggleLanguage()
        {
            sfx?.PlayClick();
            LocalizationMgr.ToggleLanguage();
        }

        public void ToggleDroneFpvCamera()
        {
            sfx?.PlayRadioBlip();
            if (rover != null && rover.ManualDriveEnabled) SetRoverManualDriveState(false);
            cameraController?.ToggleDroneFpvMode();
            bool on = cameraController != null && cameraController.IsDroneFpvMode;
            hud?.ShowToast(
                on ? "INGENUITY MARS VERTOLYOTI KAMERASI YOQILDI! [V]" : "Astronavt kamerasiga qaytildi.",
                on ? "INGENUITY MARS HELICOPTER RECON CAM ON! [V]" : "Returned to Astronaut camera.", 3.2f);
            _judgeOverlay?.RefreshLabels();
            RefreshHud();
        }

        public void ToggleDeepSpaceRadar()
        {
            sfx?.PlayClick();
            _radarOverlay?.Toggle();
        }

        public void JudgeSpotPaleBlueDot()
        {
            if (resources == null) return;
            if (!resources.telescopeMode)
                resources.telescopeMode = true;
            atmosphere?.SetSolTime(0.84f);
            if (_skyObjects != null && _skyObjects.EarthBeaconTransform != null)
                cameraController?.FocusBriefly(_skyObjects.EarthBeaconTransform, 2.6f);

            if (!resources.paleBlueDotCaptured)
                CapturePaleBlueDotReward();
            else
            {
                sfx?.PlayHoustonChime();
                hud?.ShowToast(
                    "TELESKOP: Osmonda Fobos, Deymos va YER ('Pale Blue Dot') kuzatilmoqda!",
                    "TELESCOPE: Observing Phobos, Deimos & Earth ('Pale Blue Dot') in Mars sky!", 4.0f);
            }
            RefreshHud();
        }

        private void CapturePaleBlueDotReward()
        {
            if (resources == null || resources.paleBlueDotCaptured) return;
            resources.paleBlueDotCaptured = true;
            resources.ApplyDirectDelta(0f, 0f, 0f, 12f, 0f, 8f);
            resources.AddTimeCapsuleArtifact(
                "Tungi Jezero osmonidan Yer ('Pale Blue Dot') surati teleskop bilan olindi!",
                "Captured iconic 'Pale Blue Dot' photo of Earth from Jezero night sky!");
            sfx?.PlayHoustonChime();
            sfx?.PlayQuestComplete();
            _capcomOverlay?.PulseComms();
            hud?.ShowToast(
                "PALE BLUE DOT! Tungi Mars osmonidan YER aniqlandi va suratga olindi! (+12% Ilm, +8% Kayfiyat)",
                "PALE BLUE DOT CAPTURED! Earth spotted in Mars night sky via Telescope! (+12% Sci, +8% Morale)", 5.2f);
        }

        public void JudgeTriggerSolarFlare()
        {
            sfx?.PlaySolarStormAlert();
            sfx?.PlayHoustonChime();
            atmosphere?.TriggerSolarFlare(12f);
            TriggerShieldVisualFlare();
            TriggerCommsPulse();
            _radarOverlay?.TriggerSolarCmePulse();
            _capcomOverlay?.PulseComms();
            cameraController?.TriggerCameraShake(0.32f, 0.35f);
            ambienceAudio?.SetRadiationAlert(true);
            hud?.ShowToast(
                "HAKAM DEMO — X-CLASS QUYOSH BO'RONI! Qalqon va Qutqaruv Bunkerini sinang!",
                "JUDGE DEMO — X-CLASS SOLAR FLARE! Radiation particles active — test Shield / Bunker!", 4.8f);
        }

        public void JudgeToggleDustStorm()
        {
            _judgeDustStormActive = !_judgeDustStormActive;
            float dustVal = _judgeDustStormActive ? 0.94f : 0.25f;
            atmosphere?.SetDustOpacity(dustVal);
            ambienceAudio?.SetDustIntensity(dustVal);
            sfx?.PlayRadioBlip();
            hud?.ShowToast(
                _judgeDustStormActive
                    ? "HAKAM DEMO — GLOBAL MARS QUM BO'RONI YOQILDI! (Quyosh energiyasi pasaydi)"
                    : "Qum bo'roni tinchidi — Jezero osmoni ochildi.",
                _judgeDustStormActive
                    ? "JUDGE DEMO — GLOBAL MARS DUST STORM ACTIVE! (Solar input reduced)"
                    : "Dust storm cleared — Jezero sky restored.", 4.2f);
        }

        public void JudgeJumpToNightFreeze()
        {
            sfx?.PlayAlert();
            SolElapsed = SolDurationSeconds * 0.74f;
            _nightFreezeToastShown = false;
            atmosphere?.SetSolTime(0.80f);
            hud?.ShowToast(
                "HAKAM DEMO — -80°C TUNGI SOVUQ! Baza chiroqlari yondi, ISITISH tizimini yoqing!",
                "JUDGE DEMO — -80°C MARTIAN NIGHT FREEZE! Outpost lights active — check HEATERS!", 4.5f);
            RefreshHud();
        }

        public void JudgeTriggerMeteorStrike()
        {
            sfx?.PlayMeteorBoom();
            float tx = UnityEngine.Random.Range(14f, 26f);
            float tz = UnityEngine.Random.Range(-22f, -12f);
            Vector3 impact = new Vector3(tx, MarsTerrainBuilder.SampleHeight(tx, tz) + 0.4f, tz);
            nightVfx?.TriggerMeteorImpact(impact);
            _meteorDefense?.TriggerMeteorShower(3);
            cameraController?.TriggerCameraShake(0.45f, 0.40f);
            hud?.ShowToast(
                "HAKAM DEMO — METEORIT ZARBASI QAYD ETILDI!",
                "JUDGE DEMO — METEOR IMPACT DETECTED ON JEZERO SURFACE!", 4.0f);
        }

        private void ApplyWeatherForCurrentSol()
        {
            if (nasaClient == null || atmosphere == null) return;
            var w = nasaClient.GetWeatherForSol(CurrentSol);
            atmosphere.SetDustOpacity(w.dustOpacity);
            atmosphere.SetSolTime(0.16f);
            ambienceAudio?.SetDustIntensity(w.dustOpacity);
        }

        private void TriggerCommsPulse()
        {
            if (moduleVisuals == null) return;
            foreach (var v in moduleVisuals)
            {
                if (v != null && v.moduleType == ModuleType.CommsLab)
                    v.TriggerRadioPulse();
            }
        }

        private void TriggerShieldVisualFlare()
        {
            if (moduleVisuals == null) return;
            foreach (var v in moduleVisuals)
            {
                if (v != null && v.moduleType == ModuleType.ShieldTower)
                    v.TriggerShieldFlareBoost();
            }
        }

        private void Update3DWorldVisuals()
        {
            if (resources == null) return;
            float solTime = atmosphere != null ? atmosphere.SolNormalizedTime : 0.25f;

            if (nightVfx != null)
            {
                nightVfx.UpdateWorldState(
                    solTime,
                    resources.telescopeMode,
                    resources.IsBunkerActive,
                    resources.antennaMisaligned,
                    resources.meteorDamaged);
            }

            _skyObjects?.UpdateSkyPositions(solTime, resources.telescopeMode);
            _powerConduits?.UpdateConduits(resources.power, resources.solarDust, resources.IsBunkerActive);

            if (moduleVisuals == null) return;

            foreach (var v in moduleVisuals)
            {
                if (v == null) continue;
                v.UpdateModuleState(
                    resources.GetPowerLevel(v.moduleType),
                    resources.lifeSupport,
                    resources.shielding,
                    resources.cropsWilted,
                    resources.solarDust,
                    resources.regolithBlocks,
                    solTime);
            }
        }

        private void RefreshAllUI()
        {
            RefreshHud();
            inspectorUI?.Refresh();
            titleDebriefUI?.RefreshLanguage();
            dataModalUI?.RefreshIfOpen();
            _judgeOverlay?.RefreshLabels();
            _mobileTouchOverlay?.RefreshLabels();
        }

        private void RefreshHud()
        {
            if (hud == null || resources == null) return;
            var w = nasaClient != null ? nasaClient.GetWeatherForSol(CurrentSol) : null;
            bool overview = cameraController != null && cameraController.IsOverviewMode;
            ModuleType? nearby = astronaut != null && astronaut.NearbyModule != null
                ? astronaut.NearbyModule.moduleType
                : (ModuleType?)null;

            FieldLandmarkType? nearbyLm = astronaut != null && astronaut.NearbyLandmark != null
                ? astronaut.NearbyLandmark.landmarkType
                : (FieldLandmarkType?)null;

            string customPrompt = astronaut != null ? astronaut.GetActiveInteractPrompt() : null;

            hud.UpdateHud(CurrentSol, MaxSols, SolElapsed / SolDurationSeconds, resources, w, nasaClient, overview, nearby, nearbyLm, fieldMissions, customPrompt);
        }
    }
}
