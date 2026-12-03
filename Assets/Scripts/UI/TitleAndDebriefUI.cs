using System;
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.Video;
using MarsOutpost.Core;
using MarsOutpost.Data;
using MarsOutpost.Gameplay;
using MarsOutpost.World3D;

namespace MarsOutpost.UI
{
    /// <summary>
    /// Handles NASA Real-to-Game Jezero Photo Transition, Cadet Registration + Commander ID Stamp,
    /// Cinema Subtitles, and the Junior Mars Commander Certificate with PNG Export, New Mission & NASA Data Info.
    /// </summary>
    public class TitleAndDebriefUI : MonoBehaviour
    {
        [Header("Onboarding / Registration Overlay")]
        public GameObject titlePanel;
        public Text titleHeading;
        public Text titleSub;
        public Text nameLabelText;
        public InputField cadetNameInput;
        public Text namePlaceholderText;
        public Text heroSectionLabel;
        public Button[] heroButtons;
        public Text[] heroLabels;
        public Image[] heroCardBgs;
        public Text specSectionLabel;
        public Button[] specButtons;
        public Text[] specLabels;
        public Image[] specCardBgs;
        public Text selectedBioText;
        public Text launchBtnText;
        public Text titleLangBtnText;

        [Header("Live Launch Countdown / Commander ID")]
        public GameObject countdownPanel;
        public Text countdownBigText;
        public Text countdownSubText;

        [Header("Debrief / Certificate Overlay")]
        public GameObject debriefPanel;
        public Text debriefHeading;
        public Text debriefRank;
        public Text debriefReason;
        public Text debriefLogText;
        public Text replayBtnText;

        public int SelectedHeroIndex { get; private set; }
        public CadetSpecialization SelectedSpec { get; private set; } = CadetSpecialization.BotanyLife;

        public event Action<int> OnHeroSelectionChanged;
        public event Action<CadetSpecialization> OnSpecSelectionChanged;
        public event Action<string, int, CadetSpecialization> OnStartMissionRequested;
        public event Action OnNewMissionRequested;
        public event Action OnOpenRealDataInfoRequested;

        private bool _lastSurvived;
        private int _lastSol;
        private string _lastReasonUz = "";
        private string _lastReasonEn = "";
        private OutpostResourceSystem _lastRes;
        private FieldMissionSystem _lastMissions;

        // Dynamically created cinema & certificate layers (preserves serialized scene links)
        private bool _realPhotoPlayed;
        private bool _skipRealPhoto;
        private GameObject _realPhotoRoot;
        private Camera _maskedMainCam;
        private int _savedCamMask;
        private CameraClearFlags _savedCamFlags;
        private Color _savedCamBg;
        private CrispCameraPostFX _savedCamPostFx;
        private bool _savedCamPostFxEnabled;
        private GameObject _cinemaBannerGo;
        private Text _cinemaBannerText;
        private GameObject _idStampBadgeGo;
        private Text _idStampTitleText;
        private Text _idStampDetailsText;
        private Text _idStampSealText;

        private bool _debriefExtrasBuilt;
        private Text _certKickerText;
        private Image _certSuitAccentImg;
        private Text _certCommanderHeroText;
        private Text _certCommanderNameText;
        private Text _certCommanderRankText;
        private Text _certVerifiedBadgeText;
        private Text _certVerifiedSubText;
        private readonly Text[] _certStatLabels = new Text[4];
        private readonly Text[] _certStatValues = new Text[4];
        private GameObject _certApprovedStampGo;
        private Text _certApprovedStampText;
        private Coroutine _certStampCoro;
        private Text _certSaveToastText;
        private Button _savePngBtn;
        private Text _savePngBtnText;
        private Button _newMissionBtn;
        private Text _newMissionBtnText;
        private Button _realDataBtn;
        private Text _realDataBtnText;
        private Button _exportWebBtn;
        private Text _exportWebBtnText;

        private static readonly Color CardIdle = new Color(0.10f, 0.16f, 0.27f, 0.96f);
        private static readonly Color CardSelected = new Color(0.16f, 0.44f, 0.72f, 0.99f);
        private static readonly Color SpecSelected = new Color(0.84f, 0.41f, 0.12f, 0.99f);

        private void Awake()
        {
            EnsureEventSystemPresent();
            WireOnboardingButtons();
        }

        private void OnDisable()
        {
            RestoreMaskedCamera();
        }

        private void RestoreMaskedCamera()
        {
            if (_maskedMainCam == null) return;
            _maskedMainCam.cullingMask = _savedCamMask;
            _maskedMainCam.clearFlags = _savedCamFlags;
            _maskedMainCam.backgroundColor = _savedCamBg;
            if (_savedCamPostFx != null) _savedCamPostFx.enabled = _savedCamPostFxEnabled;
            _maskedMainCam = null;
        }

        private static void EnsureEventSystemPresent()
        {
            if (EventSystem.current != null) return;
            var existing = FindObjectOfType<EventSystem>();
            if (existing != null)
            {
                existing.enabled = true;
                return;
            }
            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<StandaloneInputModule>();
        }

        private void WireOnboardingButtons()
        {
            if (heroButtons != null)
            {
                for (int i = 0; i < heroButtons.Length; i++)
                {
                    if (heroButtons[i] == null) continue;
                    // Skip runtime add if Unity persistent listeners are already serialized in scene
                    if (heroButtons[i].onClick.GetPersistentEventCount() > 0) continue;
                    int idx = i;
                    heroButtons[i].onClick.RemoveAllListeners();
                    heroButtons[i].onClick.AddListener(() => SelectHero(idx));
                }
            }

            if (specButtons != null)
            {
                for (int i = 0; i < specButtons.Length; i++)
                {
                    if (specButtons[i] == null) continue;
                    if (specButtons[i].onClick.GetPersistentEventCount() > 0) continue;
                    int idx = i;
                    specButtons[i].onClick.RemoveAllListeners();
                    specButtons[i].onClick.AddListener(() => SelectSpec((CadetSpecialization)idx));
                }
            }
        }

        public void ShowTitle()
        {
            EnsureEventSystemPresent();
            if (titlePanel != null) titlePanel.SetActive(true);
            if (countdownPanel != null) countdownPanel.SetActive(false);
            if (debriefPanel != null) debriefPanel.SetActive(false);
            RefreshLanguage();
            if (gameObject.activeInHierarchy)
                StartCoroutine(FocusNameInputNextFrame());
        }

        private IEnumerator FocusNameInputNextFrame()
        {
            yield return null;
            if (cadetNameInput != null && titlePanel != null && titlePanel.activeInHierarchy)
            {
                cadetNameInput.interactable = true;
                cadetNameInput.Select();
                cadetNameInput.ActivateInputField();
            }
        }

        public void ShowCountdown(string bigText, string subText)
        {
            if (titlePanel != null) titlePanel.SetActive(false);
            if (debriefPanel != null) debriefPanel.SetActive(false);
            if (countdownPanel != null) countdownPanel.SetActive(true);
            if (countdownBigText != null) countdownBigText.text = bigText;
            if (countdownSubText != null) countdownSubText.text = subText;
        }

        public void ShowDebrief(bool survived, int sol, string reasonUz, string reasonEn, OutpostResourceSystem res, FieldMissionSystem missions = null)
        {
            _lastSurvived = survived;
            _lastSol = sol;
            _lastReasonUz = reasonUz;
            _lastReasonEn = reasonEn;
            _lastRes = res;
            _lastMissions = missions;

            if (titlePanel != null) titlePanel.SetActive(false);
            if (countdownPanel != null) countdownPanel.SetActive(false);
            if (debriefPanel != null) debriefPanel.SetActive(true);
            RecordLeaderboardRun();
            RefreshDebrief();
            if (_certStampCoro != null) StopCoroutine(_certStampCoro);
            if (_certApprovedStampGo != null && gameObject.activeInHierarchy)
                _certStampCoro = StartCoroutine(AnimateApprovedStampRoutine());
        }

        private void RecordLeaderboardRun()
        {
            int stars = 1;
            if (_lastSurvived) stars++;
            int sciPct = 0;
            float shield = 0f, fuel = 0f;
            if (_lastRes != null)
            {
                sciPct = Mathf.RoundToInt(_lastRes.scienceGoal);
                shield = _lastRes.shielding;
                fuel = _lastRes.rocketFuel;
                if (_lastRes.scienceGoal >= 40f) stars++;
                if (_lastRes.shielding >= 50f) stars++;
                if (_lastRes.rocketFuel >= 60f || _lastSol >= 5) stars++;
            }
            int quests = _lastMissions != null ? _lastMissions.CompletedTotalCount : 0;
            int score = Mathf.RoundToInt(_lastSol * 75f + (_lastSurvived ? 250f : 0f) + sciPct * 4f + shield * 1.5f + fuel * 1.5f + quests * 60f);
            string cadet = _lastMissions != null ? _lastMissions.CadetName : GetCurrentCadetName();
            CommanderLeaderboardStore.RecordRun(cadet, score, _lastSol, sciPct, stars);
        }

        public void HideAll()
        {
            if (titlePanel != null) titlePanel.SetActive(false);
            if (countdownPanel != null) countdownPanel.SetActive(false);
            if (debriefPanel != null) debriefPanel.SetActive(false);
            if (_idStampBadgeGo != null) _idStampBadgeGo.SetActive(false);
        }

        public void PlayRealPhotoTransitionOnce()
        {
            if (_realPhotoPlayed || !gameObject.activeInHierarchy) return;
            _realPhotoPlayed = true;
            StartCoroutine(RealPhotoTransitionRoutine());
        }

        private IEnumerator RealPhotoTransitionRoutine()
        {
            string videoPath = Path.Combine(Application.streamingAssetsPath, "MarsEntryVideo.mp4");
            bool hasVideo = File.Exists(videoPath);
            var fallbackTex = Resources.Load<Texture2D>("JezeroRealPhoto");
            if (!hasVideo && fallbackTex == null) yield break;

            var overlayGo = new GameObject("RealPhotoTransitionOverlay");
            overlayGo.transform.SetParent(transform, false);
            overlayGo.transform.SetAsLastSibling();
            var rt = overlayGo.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var cg = overlayGo.AddComponent<CanvasGroup>();
            cg.alpha = 1f;
            _realPhotoRoot = overlayGo;

            // Black cinema base behind video / fallback image
            var bgImg = overlayGo.AddComponent<Image>();
            bgImg.color = Color.black;

            var photoGo = new GameObject("JezeroRawPhoto");
            photoGo.transform.SetParent(overlayGo.transform, false);
            var pRt = photoGo.AddComponent<RectTransform>();
            pRt.anchorMin = Vector2.zero;
            pRt.anchorMax = Vector2.one;
            pRt.offsetMin = Vector2.zero;
            pRt.offsetMax = Vector2.zero;
            var raw = photoGo.AddComponent<RawImage>();
            raw.texture = fallbackTex != null ? (Texture)fallbackTex : Texture2D.blackTexture;
            raw.uvRect = new Rect(0f, 0f, 1f, 1f);

            // Bottom NASA/JPL Real Video / Photo caption strip
            var capGo = new GameObject("RealPhotoCaption");
            capGo.transform.SetParent(overlayGo.transform, false);
            var cRt = capGo.AddComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0.06f, 0.04f);
            cRt.anchorMax = new Vector2(0.80f, 0.13f);
            cRt.offsetMin = Vector2.zero;
            cRt.offsetMax = Vector2.zero;
            var capBg = capGo.AddComponent<Image>();
            capBg.color = new Color(0.04f, 0.06f, 0.10f, 0.86f);
            var capTxt = MakeUiText("CapText", capGo.transform,
                hasVideo
                    ? LocalizationMgr.Pick(
                        "NASA/JPL Haqiqiy Video • Mars Atmosferasiga Kirish va Jezero Krateri",
                        "NASA/JPL Real Mission Video • Entering Mars Atmosphere & Jezero Crater")
                    : LocalizationMgr.Pick(
                        "NASA/JPL-Caltech Haqiqiy Mars Surati • Atmosferadan Jezero Bazasiga Kirish",
                        "NASA/JPL-Caltech Real Mars Photo • Entering Martian Atmosphere (Jezero Base)"),
                17, FontStyle.Bold, TextAnchor.MiddleLeft, new Color(0.98f, 0.85f, 0.42f));
            var capTxtRt = capTxt.GetComponent<RectTransform>();
            capTxtRt.offsetMin = new Vector2(18f, 0f);
            capTxtRt.offsetMax = new Vector2(-14f, 0f);

            // Skip button
            var skipBtn = MakeUiButton("SkipRealPhotoBtn", overlayGo.transform,
                LocalizationMgr.Pick("O'tkazish >>", "Skip >>"),
                new Vector2(0.83f, 0.04f), new Vector2(0.95f, 0.13f),
                new Color(0.18f, 0.34f, 0.54f, 0.94f), 15);
            skipBtn.onClick.AddListener(() => _skipRealPhoto = true);

            _skipRealPhoto = false;
            RenderTexture vidRt = null;
            VideoPlayer vp = null;
            AudioSource vidAudio = null;
            bool playingVideo = false;

            // Keep Camera.main enabled so Unity never shows "Display 1 - No cameras rendering",
            // while masking 3D culling during opaque video playback for silky-smooth frames!
            Camera mainCam = Camera.main;

            if (hasVideo)
            {
                vidRt = new RenderTexture(1280, 720, 0, RenderTextureFormat.ARGB32);
                vidRt.filterMode = FilterMode.Bilinear;
                vidRt.Create();

                var vpGo = new GameObject("MarsIntroVideoPlayer");
                vpGo.transform.SetParent(overlayGo.transform, false);
                vidAudio = vpGo.AddComponent<AudioSource>();
                vidAudio.playOnAwake = false;
                vidAudio.spatialBlend = 0f;
                vidAudio.volume = 0.72f;

                vp = vpGo.AddComponent<VideoPlayer>();
                vp.playOnAwake = false;
                vp.skipOnDrop = true;
                vp.waitForFirstFrame = true;
                vp.source = VideoSource.Url;
                vp.url = new Uri(videoPath).AbsoluteUri;
                vp.renderMode = VideoRenderMode.RenderTexture;
                vp.targetTexture = vidRt;
                vp.isLooping = false;
                vp.audioOutputMode = VideoAudioOutputMode.AudioSource;
                vp.SetTargetAudioSource(0, vidAudio);
                vp.Prepare();

                float prepWait = 0f;
                while (!vp.isPrepared && prepWait < 3.0f)
                {
                    if (_skipRealPhoto || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Escape))
                        break;
                    prepWait += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                    yield return null;
                }

                if (!_skipRealPhoto && vp.isPrepared)
                {
                    if (mainCam != null && _maskedMainCam == null)
                    {
                        _maskedMainCam = mainCam;
                        _savedCamMask = mainCam.cullingMask;
                        _savedCamFlags = mainCam.clearFlags;
                        _savedCamBg = mainCam.backgroundColor;
                        _savedCamPostFx = mainCam.GetComponent<CrispCameraPostFX>();
                        _savedCamPostFxEnabled = _savedCamPostFx != null && _savedCamPostFx.enabled;

                        mainCam.cullingMask = 0;
                        mainCam.clearFlags = CameraClearFlags.SolidColor;
                        mainCam.backgroundColor = Color.black;
                        if (_savedCamPostFx != null) _savedCamPostFx.enabled = false;
                    }

                    vp.Play();
                    vidAudio.Play();

                    // Keep fallback NASA photo visible until frame 1 is actually rendered into vidRt (zero black flash!)
                    float firstFrameWait = 0f;
                    while (vp.frame < 1 && firstFrameWait < 1.0f && !_skipRealPhoto)
                    {
                        firstFrameWait += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                        yield return null;
                    }

                    if (!_skipRealPhoto)
                    {
                        playingVideo = true;
                        raw.texture = vidRt;
                        raw.uvRect = new Rect(0f, 0f, 1f, 1f);
                    }
                }
            }

            if (playingVideo)
            {
                float totalDur = vp.length > 1.0 ? (float)vp.length : 8.0f;
                float fadeDur = Mathf.Min(1.8f, totalDur * 0.25f);
                float holdDur = totalDur - fadeDur;
                float t = 0f;
                while (t < totalDur)
                {
                    if (_skipRealPhoto || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Escape))
                        break;
                    t += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                    if (t > holdDur)
                    {
                        RestoreMaskedCamera();
                        float f = Mathf.Clamp01((t - holdDur) / fadeDur);
                        float ease = Mathf.SmoothStep(0f, 1f, f);
                        cg.alpha = 1f - ease;
                        if (vidAudio != null) vidAudio.volume = 0.72f * (1f - ease);
                    }
                    yield return null;
                }
            }
            else if (!_skipRealPhoto && fallbackTex != null)
            {
                RestoreMaskedCamera();
                float holdDur = 1.6f;
                float fadeDur = 2.6f;
                float totalDur = holdDur + fadeDur;
                float t = 0f;

                while (t < totalDur)
                {
                    if (_skipRealPhoto || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Escape))
                        break;
                    t += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                    float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / totalDur));
                    float zoomPad = Mathf.Lerp(0f, 0.045f, u);
                    raw.uvRect = new Rect(zoomPad, zoomPad, 1f - zoomPad * 2f, 1f - zoomPad * 2f);
                    if (t > holdDur)
                    {
                        float f = Mathf.Clamp01((t - holdDur) / fadeDur);
                        cg.alpha = 1f - Mathf.SmoothStep(0f, 1f, f);
                    }
                    yield return null;
                }
            }

            RestoreMaskedCamera();
            if (vp != null) vp.Stop();
            if (vidAudio != null) vidAudio.Stop();
            if (vidRt != null)
            {
                vidRt.Release();
                Destroy(vidRt);
            }
            if (overlayGo != null) Destroy(overlayGo);
            _realPhotoRoot = null;
        }

        public IEnumerator ShowCommanderIdCardStampRoutine(string cadetName, int heroIdx, CadetSpecialization spec)
        {
            if (titlePanel != null) titlePanel.SetActive(false);
            if (countdownPanel != null) countdownPanel.SetActive(false);
            if (_realPhotoRoot != null) _realPhotoRoot.SetActive(false);

            EnsureCommanderIdStampBuilt();
            _idStampBadgeGo.SetActive(true);
            _idStampBadgeGo.transform.SetAsLastSibling();

            string[] heroNames = { "Komandir Atlas", "Dr. Nova", "Kapitan Orion", "Leyt. Vega" };
            string heroTitle = heroNames[Mathf.Clamp(heroIdx, 0, 3)];
            string specStr = spec switch
            {
                CadetSpecialization.BotanyLife => LocalizationMgr.Pick("Botanika & O2 (+10% Hayot)", "Botany & O2 (+10% Life)"),
                CadetSpecialization.SolarRobotics => LocalizationMgr.Pick("Quyosh & Rover (+10% Quvvat)", "Solar & Rover (+10% Power)"),
                CadetSpecialization.ShieldEngineer => LocalizationMgr.Pick("Qalqon Muhandisi (+10% Qalqon)", "Shield Engineer (+10% Shield)"),
                _ => LocalizationMgr.Pick("Kosmik Fan (+10% Ilm)", "Deep Science (+10% Science)")
            };

            if (_idStampTitleText != null)
                _idStampTitleText.text = LocalizationMgr.Pick("NASA COMMANDER ID • CHOP ETILMOQDA", "NASA COMMANDER ID • ISSUING CLEARANCE");
            if (_idStampDetailsText != null)
                _idStampDetailsText.text = LocalizationMgr.Pick(
                    $"ISM / CALLSIGN: {cadetName.ToUpper()}\nQAHRAMON: {heroTitle}\nYO'NALISH: {specStr}\nHUDUD: Jezero Krateri (Sol-7 Baza)",
                    $"CALLSIGN: {cadetName.ToUpper()}\nSPECIALIST: {heroTitle}\nDIVISION: {specStr}\nSECTOR: Jezero Crater (Outpost Sol-7)");

            if (_idStampSealText != null)
            {
                _idStampSealText.text = LocalizationMgr.Pick("TASDIQLANDI • CLEARANCE OK", "MISSION CONFIRMED • CLEARANCE OK");
                _idStampSealText.transform.localScale = Vector3.one * 2.1f;
            }

            float stampDur = 1.65f;
            float elapsed = 0f;
            while (elapsed < stampDur)
            {
                if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Escape))
                    break;
                elapsed += Time.deltaTime;
                if (_idStampSealText != null)
                {
                    float s = Mathf.Lerp(2.1f, 1.0f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / 0.42f)));
                    _idStampSealText.transform.localScale = Vector3.one * s;
                }
                yield return null;
            }

            _idStampBadgeGo.SetActive(false);
        }

        public void ShowCinemaSubtitle(string uzText, string enText)
        {
            if (string.IsNullOrEmpty(uzText) && string.IsNullOrEmpty(enText))
            {
                if (_cinemaBannerGo != null) _cinemaBannerGo.SetActive(false);
                return;
            }

            EnsureCinemaBannerBuilt();
            _cinemaBannerGo.SetActive(true);
            _cinemaBannerGo.transform.SetAsLastSibling();
            if (_cinemaBannerText != null)
                _cinemaBannerText.text = LocalizationMgr.Pick(uzText, enText);
        }

        private void EnsureCommanderIdStampBuilt()
        {
            if (_idStampBadgeGo != null) return;

            var card = new GameObject("CommanderIdCardOverlay");
            card.transform.SetParent(transform, false);
            var rt = card.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.24f, 0.28f);
            rt.anchorMax = new Vector2(0.76f, 0.72f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var bg = card.AddComponent<Image>();
            bg.color = new Color(0.05f, 0.09f, 0.16f, 0.97f);
            var ol = card.AddComponent<Outline>();
            ol.effectColor = new Color(0.25f, 0.80f, 1f, 0.85f);
            ol.effectDistance = new Vector2(2f, -2f);

            _idStampTitleText = MakeUiText("IdTitle", card.transform, "NASA COMMANDER ID", 24, FontStyle.Bold, TextAnchor.MiddleCenter, MarsPalette.PowerGold);
            SetAnchors(_idStampTitleText.rectTransform, 0.05f, 0.78f, 0.95f, 0.94f);

            _idStampDetailsText = MakeUiText("IdDetails", card.transform, "", 18, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white);
            SetAnchors(_idStampDetailsText.rectTransform, 0.08f, 0.30f, 0.92f, 0.76f);

            var sealBg = new GameObject("SealPill");
            sealBg.transform.SetParent(card.transform, false);
            var sRt = sealBg.AddComponent<RectTransform>();
            SetAnchors(sRt, 0.14f, 0.08f, 0.86f, 0.25f);
            sealBg.AddComponent<Image>().color = new Color(0.10f, 0.48f, 0.30f, 0.96f);
            _idStampSealText = MakeUiText("SealText", sealBg.transform, "CONFIRMED", 19, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.72f, 1f, 0.80f));

            _idStampBadgeGo = card;
        }

        private void EnsureCinemaBannerBuilt()
        {
            if (_cinemaBannerGo != null) return;
            var bar = new GameObject("CinemaSubtitleBar");
            bar.transform.SetParent(transform, false);
            var rt = bar.AddComponent<RectTransform>();
            SetAnchors(rt, 0.10f, 0.04f, 0.90f, 0.135f);
            bar.AddComponent<Image>().color = new Color(0.03f, 0.05f, 0.10f, 0.88f);
            var ol = bar.AddComponent<Outline>();
            ol.effectColor = new Color(0.20f, 0.92f, 0.68f, 0.75f);
            ol.effectDistance = new Vector2(1.5f, -1.5f);
            _cinemaBannerText = MakeUiText("CinemaTxt", bar.transform, "", 18, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.78f, 0.98f, 1f));
            _cinemaBannerGo = bar;
        }

        public void SelectHero(int index)
        {
            SelectedHeroIndex = Mathf.Clamp(index, 0, 3);
            OnHeroSelectionChanged?.Invoke(SelectedHeroIndex);
            RefreshSelectionVisuals();
        }

        public void SelectSpecIndex(int index)
        {
            SelectSpec((CadetSpecialization)Mathf.Clamp(index, 0, 3));
        }

        public void SelectSpec(CadetSpecialization spec)
        {
            SelectedSpec = spec;
            OnSpecSelectionChanged?.Invoke(spec);
            RefreshSelectionVisuals();
        }

        public void TriggerLaunchClicked()
        {
            string typed = cadetNameInput != null ? cadetNameInput.text : "";
            OnStartMissionRequested?.Invoke(typed, SelectedHeroIndex, SelectedSpec);
        }

        public string GetCurrentCadetName()
        {
            string raw = cadetNameInput != null ? cadetNameInput.text.Trim() : "";
            return string.IsNullOrEmpty(raw) ? LocalizationMgr.Pick("Komandir", "Commander") : raw;
        }

        public void RefreshLanguage()
        {
            if (titleHeading != null)
                titleHeading.text = "MARS OUTPOST";

            if (titleSub != null)
                titleSub.text = LocalizationMgr.Pick(
                    "Qahramoningni tanla va Marsda 7 kun omon qol!",
                    "Pick your hero & survive 7 days on Mars!");

            if (nameLabelText != null)
                nameLabelText.text = LocalizationMgr.Pick("ISMINGIZ", "PLAYER NAME");

            if (namePlaceholderText != null)
                namePlaceholderText.text = LocalizationMgr.Pick("Ismingiz (ixtiyoriy)...", "Your name (optional)...");

            if (specSectionLabel != null)
                specSectionLabel.text = LocalizationMgr.Pick("KUCH BONUSI", "CLASS BONUS");

            if (heroSectionLabel != null)
                heroSectionLabel.text = LocalizationMgr.Pick("ASTRONAVT (3D)", "CHOOSE HERO (3D)");

            string[] heroUz = { "Atlas • Himoya", "Dr. Nova • Fan", "Orion • Elektr", "Vega • Uchuvchi" };
            string[] heroEn = { "Atlas • Shield", "Dr. Nova • Bio", "Orion • Power", "Vega • Pilot" };
            if (heroLabels != null)
            {
                for (int i = 0; i < heroLabels.Length && i < 4; i++)
                {
                    if (heroLabels[i] != null) heroLabels[i].text = LocalizationMgr.Pick(heroUz[i], heroEn[i]);
                }
            }

            string[] specUz = { "+10% Hayot", "+10% Quvvat", "+10% Qalqon", "+10% Ilm" };
            string[] specEn = { "+10% Life", "+10% Power", "+10% Shield", "+10% Science" };
            if (specLabels != null)
            {
                for (int i = 0; i < specLabels.Length && i < 4; i++)
                {
                    if (specLabels[i] != null) specLabels[i].text = LocalizationMgr.Pick(specUz[i], specEn[i]);
                }
            }

            if (launchBtnText != null)
                launchBtnText.text = LocalizationMgr.Pick("BOSHLASH  >>", "PLAY MISSION  >>");

            if (titleLangBtnText != null)
                titleLangBtnText.text = LocalizationMgr.Current == Language.UZ ? "UZ / EN" : "EN / UZ";

            RefreshSelectionVisuals();

            if (debriefPanel != null && debriefPanel.activeSelf)
                RefreshDebrief();
        }

        private void RefreshSelectionVisuals()
        {
            if (heroCardBgs != null)
            {
                for (int i = 0; i < heroCardBgs.Length; i++)
                {
                    if (heroCardBgs[i] != null)
                        heroCardBgs[i].color = i == SelectedHeroIndex ? CardSelected : CardIdle;
                }
            }

            if (specCardBgs != null)
            {
                for (int i = 0; i < specCardBgs.Length; i++)
                {
                    if (specCardBgs[i] != null)
                        specCardBgs[i].color = i == (int)SelectedSpec ? SpecSelected : CardIdle;
                }
            }

            if (selectedBioText != null)
            {
                string[] bioUz =
                {
                    "Atlas — baza himoyasi va boshqaruv ustasi.",
                    "Dr. Nova — issiqxona, muz va hayotiy tizimlar mutaxassisi.",
                    "Orion — quyosh panellari va rover muhandisi.",
                    "Vega — aloqa antennasi va tezkor krater razvedkachisi."
                };
                string[] bioEn =
                {
                    "Atlas — Base defense & mission commander.",
                    "Dr. Nova — Bio-dome & water-ice scientist.",
                    "Orion — Solar power & Mars rover engineer.",
                    "Vega — Deep-space comms & fast crater scout."
                };
                selectedBioText.text = LocalizationMgr.Pick(bioUz[SelectedHeroIndex], bioEn[SelectedHeroIndex]);
            }
        }

        private void RefreshDebrief()
        {
            EnsureDebriefExtrasBuilt();

            string cadet = _lastMissions != null ? _lastMissions.CadetName : GetCurrentCadetName();
            bool fuelReady = _lastRes != null && _lastRes.rocketFuel >= 100f;

            if (_certKickerText != null)
            {
                _certKickerText.text = LocalizationMgr.Pick(
                    "NASA PERSEVERANCE OUTPOST  •  JEZERO KRATERI RASMIY DIPLOMI",
                    "NASA PERSEVERANCE OUTPOST  •  JEZERO CRATER OFFICIAL CERTIFICATE");
            }

            if (debriefHeading != null)
            {
                debriefHeading.text = _lastSurvived
                    ? LocalizationMgr.Pick(
                        $"JUNIOR MARS COMMANDER SERTIFIKATI — {cadet.ToUpper()}",
                        $"JUNIOR MARS COMMANDER CERTIFICATE — {cadet.ToUpper()}")
                    : LocalizationMgr.Pick(
                        $"NASA MISSION REPORT (SOL {_lastSol} EVAKUATSIYA) — {cadet.ToUpper()}",
                        $"NASA MISSION REPORT (SOL {_lastSol} EVACUATION) — {cadet.ToUpper()}");
                debriefHeading.color = new Color(1f, 0.90f, 0.56f, 1f);
            }

            if (debriefReason != null)
                debriefReason.text = LocalizationMgr.Pick(_lastReasonUz, _lastReasonEn);

            if (debriefRank != null)
                debriefRank.gameObject.SetActive(false);

            // Commander ID Plaque (Left Column)
            string[] heroNamesUz = { "Komandir Atlas", "Doktor Nova", "Kapitan Orion", "Leytenant Vega" };
            string[] heroNamesEn = { "Commander Atlas", "Dr. Nova", "Capt. Orion", "Lt. Vega" };
            string[] specNamesUz = { "Botanika & O2", "Quyosh & Rover", "Qalqon Muhandisi", "Kosmik Fan" };
            string[] specNamesEn = { "Botany & O2", "Solar & Rover", "Shield Engineer", "Deep Science" };
            Color[] suitColors =
            {
                new Color(0.95f, 0.50f, 0.14f, 1f),
                new Color(0.22f, 0.85f, 0.62f, 1f),
                new Color(0.24f, 0.78f, 0.98f, 1f),
                new Color(0.84f, 0.54f, 0.98f, 1f)
            };
            int hIdx = Mathf.Clamp(SelectedHeroIndex, 0, 3);
            int sIdx = Mathf.Clamp((int)SelectedSpec, 0, 3);

            if (_certSuitAccentImg != null)
                _certSuitAccentImg.color = suitColors[hIdx];
            if (_certCommanderNameText != null)
                _certCommanderNameText.text = cadet.ToUpper();
            if (_certCommanderHeroText != null)
                _certCommanderHeroText.text = $"{LocalizationMgr.Pick(heroNamesUz[hIdx], heroNamesEn[hIdx])}\n{LocalizationMgr.Pick(specNamesUz[sIdx], specNamesEn[sIdx])}";
            if (_certCommanderRankText != null)
            {
                int stars = 1;
                if (_lastSurvived) stars++;
                if (_lastRes != null)
                {
                    if (_lastRes.scienceGoal >= 40f) stars++;
                    if (_lastRes.shielding >= 50f) stars++;
                    if (_lastRes.rocketFuel >= 60f || _lastSol >= 5) stars++;
                }
                string starBar = new string('★', Mathf.Clamp(stars, 1, 5)) + new string('☆', 5 - Mathf.Clamp(stars, 1, 5));
                _certCommanderRankText.text = (_lastSurvived ? "JUNIOR MARS COMMANDER\n" : "FIELD VETERAN\n") + starBar;
            }

            if (_certApprovedStampText != null)
            {
                _certApprovedStampText.text = _lastSurvived
                    ? $"NASA APPROVED\nSOL {_lastSol} • VERIFIED"
                    : $"MISSION LOGGED\nSOL {_lastSol} • EVAC";
            }

            // 4 Telemetry Cards (Right Column Strip)
            if (_lastRes != null)
            {
                string radState = _lastRes.shielding >= 40f ? "Safe" : "Guarded";
                int qDone = _lastMissions != null ? _lastMissions.CompletedTotalCount : 0;

                SetStatCard(0, LocalizationMgr.Pick("SOL NATIJASI", "SOLS SURVIVED"), $"{_lastSol}/{MarsGameManager.MaxSols} Sol");
                SetStatCard(1, LocalizationMgr.Pick("RADIATSIYA", "RADIATION"), $"{radState} ({_lastRes.shielding:0}%)");
                SetStatCard(2, LocalizationMgr.Pick("ILMIY NATIJA", "SCIENCE & QUESTS"), $"{_lastRes.scienceGoal:0}%  •  {qDone} Q");
                SetStatCard(3, LocalizationMgr.Pick("YOQILG'I / HAYOT", "FUEL / LIFE"), $"{_lastRes.rocketFuel:0}%  •  {_lastRes.lifeSupport:0}%");
            }

            if (_certVerifiedBadgeText != null)
                _certVerifiedBadgeText.text = "NASA VERIFIED BADGE";
            if (_certVerifiedSubText != null)
                _certVerifiedSubText.text = "Validated with NASA DONKI & OSDR";

            if (_savePngBtnText != null)
                _savePngBtnText.text = LocalizationMgr.Pick("Save Badge (PNG)", "Save Badge (PNG)");
            if (_newMissionBtnText != null)
                _newMissionBtnText.text = LocalizationMgr.Pick("New Mission (Yangi)", "New Mission");
            if (_realDataBtnText != null)
                _realDataBtnText.text = LocalizationMgr.Pick("NASA Real Data Info", "NASA Real Data Info");
            if (_exportWebBtnText != null)
                _exportWebBtnText.text = LocalizationMgr.Pick("Veb-Hisobot (.HTML)", "Web Report (.HTML)");

            if (debriefLogText != null && _lastRes != null)
            {
                var sb = new StringBuilder();
                sb.AppendLine(LocalizationMgr.Pick(
                    "<color=#FFD275><b>HAQIQIY NASA MISSIYA TA'SIRI HISOBOTI</b></color>",
                    "<color=#FFD275><b>REAL NASA MISSION IMPACT ASSESSMENT</b></color>"));

                string fuelLineUz = fuelReady
                    ? $"• Sabatier Raketa Yoqilg'isi ({_lastRes.rocketFuel:0}%): Yerga qaytish oynasi uchun 100% tayyor!"
                    : $"• Sabatier Yoqilg'isi ({_lastRes.rocketFuel:0}%/100%): Yerga qaytish uchun +10 Sol ISRU sintezi kutiladi.";
                string fuelLineEn = fuelReady
                    ? $"• Sabatier Rocket Fuel ({_lastRes.rocketFuel:0}%): Full LOX/CH4 tank ready for orbital ascent!"
                    : $"• Sabatier Fuel ({_lastRes.rocketFuel:0}%/100%): +10 extra Sols needed for ISRU methane refueling.";
                sb.AppendLine(LocalizationMgr.Pick(fuelLineUz, fuelLineEn));

                sb.AppendLine(LocalizationMgr.Pick(
                    $"• Yutuqlar: {_lastRes.crystalsScannedCount} ta SuperCam lazer, {_lastRes.pizzaPrintedCount} ta Kosmik Pitsa, {_lastRes.trashRecycledCount} ta Trash-to-Gas, {_lastRes.bunkerUsedCount} ta Bunker, {_lastRes.evaRepairsCount} ta EVA ta'mir, {_lastRes.telescopeObsSeconds:0}s Teleskop.",
                    $"• Achievements: {_lastRes.crystalsScannedCount} SuperCam scans, {_lastRes.pizzaPrintedCount} 3D Pizzas, {_lastRes.trashRecycledCount} Trash-to-Gas, {_lastRes.bunkerUsedCount} Bunkers, {_lastRes.evaRepairsCount} EVA repairs, {_lastRes.telescopeObsSeconds:0}s Telescope."));

                string capLine = _lastRes.timeCapsuleSealed
                    ? LocalizationMgr.Pick(
                        $"• Xotira Kapsulasi (MUHRLANDI!): {_lastRes.TimeCapsuleUz.Count} ta kashfiyot Jezero yuzasida saqlandi.",
                        $"• Time Capsule (SEALED!): {_lastRes.TimeCapsuleEn.Count} discoveries preserved on Jezero surface.")
                    : LocalizationMgr.Pick(
                        "• Xotira Kapsulasi: Hali muhrlanmagan (Plaza markazidagi Oltin Kapsulani bosing).",
                        "• Time Capsule: Not sealed yet (visit the Golden Capsule in the Plaza).");
                sb.AppendLine(capLine);

                if (_lastRes.paleBlueDotCaptured)
                {
                    sb.AppendLine(LocalizationMgr.Pick(
                        "<color=#6CF0FF>• YER EXPLORER: Tungi Mars osmonidan 'Pale Blue Dot' (Yer) rasmi olindi! (+12% Ilm)</color>",
                        "<color=#6CF0FF>• PALE BLUE DOT: Captured Earth from the Jezero night sky via Telescope! (+12% Sci)</color>"));
                }

                if (_lastRes.BlackBoxTimeline != null && _lastRes.BlackBoxTimeline.Count > 0)
                {
                    var bb = new StringBuilder();
                    bb.Append(LocalizationMgr.Pick("• Black Box Telemetriya: ", "• Black Box Log: "));
                    int bbCount = Mathf.Min(4, _lastRes.BlackBoxTimeline.Count);
                    int bbStart = Mathf.Max(0, _lastRes.BlackBoxTimeline.Count - bbCount);
                    for (int bi = bbStart; bi < _lastRes.BlackBoxTimeline.Count; bi++)
                    {
                        var pt = _lastRes.BlackBoxTimeline[bi];
                        bb.Append($"[S{pt.sol}: P{pt.power:0}% S{pt.shield:0}%]");
                        if (bi < _lastRes.BlackBoxTimeline.Count - 1) bb.Append(" -> ");
                    }
                    sb.AppendLine(bb.ToString());
                }

                sb.AppendLine();
                sb.AppendLine(LocalizationMgr.Pick(
                    "<color=#8FD3FF><b>QARORLAR VA OQIBATLAR TARIXI</b></color>",
                    "<color=#8FD3FF><b>TRADE-OFF DECISION TIMELINE</b></color>"));
                if (_lastRes.DecisionHistory.Count == 0)
                {
                    sb.AppendLine(LocalizationMgr.Pick("• Qaydlar yo'q.", "• No logs recorded."));
                }
                else
                {
                    int start = Mathf.Max(0, _lastRes.DecisionHistory.Count - 3);
                    for (int i = start; i < _lastRes.DecisionHistory.Count; i++)
                    {
                        var entry = _lastRes.DecisionHistory[i];
                        string line = LocalizationMgr.Pick(entry.summaryUz, entry.summaryEn);
                        sb.AppendLine(entry.isWarning ? $"<color=#FF8E8E>• {line}</color>" : $"• {line}");
                    }
                }
                sb.AppendLine();
                sb.AppendLine(CommanderLeaderboardStore.FormatLeaderboardSummary(LocalizationMgr.Current == Language.UZ));
                debriefLogText.text = sb.ToString();
            }

            if (replayBtnText != null)
                replayBtnText.text = LocalizationMgr.Pick("QAYTA O'YNASH", "PLAY AGAIN");
        }

        private void SetStatCard(int idx, string label, string value)
        {
            if (idx < 0 || idx >= 4) return;
            if (_certStatLabels[idx] != null) _certStatLabels[idx].text = label;
            if (_certStatValues[idx] != null) _certStatValues[idx].text = value;
        }

        private void EnsureDebriefExtrasBuilt()
        {
            if (_debriefExtrasBuilt || debriefPanel == null) return;
            _debriefExtrasBuilt = true;

            var cardSprite = Resources.Load<Sprite>("UI/UI_RoundedCard");
            var pillSprite = Resources.Load<Sprite>("UI/UI_RoundedPill");
            var certBgTex = Resources.Load<Texture2D>("Certificate/MarsCertBackground");
            var crestTex = Resources.Load<Texture2D>("Certificate/MarsCommanderCrest");

            // Expand DebriefPanel to clean 16:9 widescreen proportions & hide legacy ReplayBtn
            var debRt = debriefPanel.GetComponent<RectTransform>();
            if (debRt != null)
                SetAnchors(debRt, 0.08f, 0.06f, 0.92f, 0.94f);

            var panelImg = debriefPanel.GetComponent<Image>();
            if (panelImg != null)
                panelImg.color = new Color(0.03f, 0.05f, 0.11f, 0.96f);

            var legacyReplay = debriefPanel.transform.Find("ReplayBtn");
            if (legacyReplay != null) legacyReplay.gameObject.SetActive(false);

            // Illustrated Certificate Frame Background (1376x768 artwork)
            if (certBgTex != null)
            {
                certBgTex.filterMode = FilterMode.Bilinear;
                var bgGo = new GameObject("CertBgArt");
                bgGo.transform.SetParent(debriefPanel.transform, false);
                bgGo.transform.SetAsFirstSibling();
                var bgRt = bgGo.AddComponent<RectTransform>();
                SetAnchors(bgRt, 0f, 0f, 1f, 1f);
                var rawBg = bgGo.AddComponent<RawImage>();
                rawBg.texture = certBgTex;
                rawBg.color = Color.white;
                rawBg.raycastTarget = false;
            }

            // Left Column Top: Illustrated Golden Mars Commander Crest Medallion (1:1 aspect ratio)
            if (crestTex != null)
            {
                crestTex.filterMode = FilterMode.Bilinear;
                var crestSlot = new GameObject("CertCrestSlot");
                crestSlot.transform.SetParent(debriefPanel.transform, false);
                var cSlotRt = crestSlot.AddComponent<RectTransform>();
                SetAnchors(cSlotRt, 0.055f, 0.56f, 0.270f, 0.92f);

                var crestGo = new GameObject("CertCrestImg");
                crestGo.transform.SetParent(crestSlot.transform, false);
                var crRt = crestGo.AddComponent<RectTransform>();
                SetAnchors(crRt, 0f, 0f, 1f, 1f);
                var fitter = crestGo.AddComponent<AspectRatioFitter>();
                fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                fitter.aspectRatio = 1f;
                var rawCrest = crestGo.AddComponent<RawImage>();
                rawCrest.texture = crestTex;
                rawCrest.color = Color.white;
                rawCrest.raycastTarget = false;
            }

            // Left Column Middle: Commander Identity & Rank Card
            var idCard = MakeRoundedBox("CertCommanderCard", debriefPanel.transform,
                0.06f, 0.34f, 0.265f, 0.54f, new Color(0.07f, 0.12f, 0.22f, 0.92f), cardSprite, 1.75f);
            var suitStripe = MakeRoundedBox("SuitAccent", idCard.transform,
                0.05f, 0.87f, 0.95f, 0.93f, MarsPalette.AccentOrange, pillSprite, 2.0f);
            _certSuitAccentImg = suitStripe.GetComponent<Image>();

            _certCommanderNameText = MakeUiText("CmdName", idCard.transform, "CADET",
                16, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white, 0.06f, 0.62f, 0.94f, 0.84f);
            _certCommanderHeroText = MakeUiText("CmdHero", idCard.transform, "Komandir Atlas",
                11, FontStyle.Normal, TextAnchor.MiddleCenter, MarsPalette.TextLight, 0.06f, 0.30f, 0.94f, 0.61f);
            _certCommanderRankText = MakeUiText("CmdRank", idCard.transform, "JUNIOR MARS COMMANDER",
                10, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(1f, 0.84f, 0.40f), 0.05f, 0.06f, 0.95f, 0.28f);

            // Left Column Bottom: NASA Verified Validation Seal
            var badgeBg = MakeRoundedBox("RealDataBadge", debriefPanel.transform,
                0.06f, 0.205f, 0.265f, 0.32f, new Color(0.08f, 0.36f, 0.24f, 0.94f), cardSprite, 1.75f);
            _certVerifiedBadgeText = MakeUiText("BadgeTitle", badgeBg.transform, "NASA VERIFIED BADGE",
                11, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.75f, 1f, 0.84f), 0.06f, 0.52f, 0.94f, 0.90f);
            _certVerifiedSubText = MakeUiText("BadgeSub", badgeBg.transform, "Validated with NASA DONKI & OSDR",
                10, FontStyle.Normal, TextAnchor.MiddleCenter, Color.white, 0.06f, 0.10f, 0.94f, 0.52f);

            // Right Column Header Alignment (supersample-aware!)
            _certKickerText = MakeUiText("CertKicker", debriefPanel.transform,
                "NASA PERSEVERANCE OUTPOST  •  JEZERO CRATER OFFICIAL CERTIFICATE",
                10, FontStyle.Bold, TextAnchor.MiddleLeft, new Color(0.95f, 0.78f, 0.38f), 0.29f, 0.885f, 0.935f, 0.928f);

            if (debriefHeading != null)
            {
                debriefHeading.alignment = TextAnchor.MiddleLeft;
                SetSupersampledAnchors(debriefHeading.rectTransform, 0.29f, 0.81f, 0.935f, 0.885f);
            }
            if (debriefReason != null)
            {
                debriefReason.alignment = TextAnchor.MiddleLeft;
                SetSupersampledAnchors(debriefReason.rectTransform, 0.29f, 0.745f, 0.935f, 0.81f);
            }

            // Right Column: 4 Telemetry Stat Cards
            Color[] statAccents =
            {
                new Color(0.96f, 0.68f, 0.24f),
                new Color(0.32f, 0.86f, 0.98f),
                new Color(0.78f, 0.56f, 0.98f),
                new Color(0.36f, 0.92f, 0.64f)
            };
            for (int i = 0; i < 4; i++)
            {
                float x0 = 0.29f + i * 0.163f;
                float x1 = x0 + 0.153f;
                var card = MakeRoundedBox($"StatCard_{i}", debriefPanel.transform,
                    x0, 0.615f, x1, 0.728f, new Color(0.07f, 0.11f, 0.20f, 0.90f), cardSprite, 1.75f);
                _certStatLabels[i] = MakeUiText("Lbl", card.transform, "STAT",
                    9, FontStyle.Bold, TextAnchor.MiddleCenter, MarsPalette.TextMuted, 0.06f, 0.54f, 0.94f, 0.90f);
                _certStatValues[i] = MakeUiText("Val", card.transform, "--",
                    13, FontStyle.Bold, TextAnchor.MiddleCenter, statAccents[i], 0.06f, 0.10f, 0.94f, 0.56f);
            }

            // Right Column: Framed Mission Impact & Decision Report Panel
            var reportBox = MakeRoundedBox("CertReportCard", debriefPanel.transform,
                0.29f, 0.205f, 0.935f, 0.595f, new Color(0.05f, 0.09f, 0.17f, 0.88f), cardSprite, 1.75f);
            reportBox.transform.SetSiblingIndex(Mathf.Max(1, debriefPanel.transform.childCount - 2));
            if (debriefLogText != null)
            {
                debriefLogText.transform.SetAsLastSibling();
                debriefLogText.alignment = TextAnchor.UpperLeft;
                debriefLogText.verticalOverflow = VerticalWrapMode.Truncate;
                debriefLogText.horizontalOverflow = HorizontalWrapMode.Wrap;
                debriefLogText.color = new Color(0.92f, 0.95f, 1f, 1f);
                SetSupersampledAnchors(debriefLogText.rectTransform, 0.308f, 0.218f, 0.918f, 0.580f);
            }

            // Save Confirmation Toast Banner
            _certSaveToastText = MakeUiText("PngToast", debriefPanel.transform, "",
                11, FontStyle.Italic, TextAnchor.MiddleCenter, MarsPalette.PowerGold, 0.06f, 0.148f, 0.94f, 0.192f);

            // 3 Rounded Action Buttons cleanly below the Certificate Cards
            _savePngBtn = MakeUiButton("SaveBadgePngBtn", debriefPanel.transform, "Save Badge (PNG)",
                new Vector2(0.060f, 0.062f), new Vector2(0.268f, 0.142f), new Color(0.14f, 0.48f, 0.72f, 0.98f), 13, cardSprite);
            _savePngBtnText = _savePngBtn.GetComponentInChildren<Text>();
            _savePngBtn.onClick.AddListener(() => StartCoroutine(CaptureCertificatePngRoutine()));

            _exportWebBtn = MakeUiButton("ExportWebReportBtn", debriefPanel.transform, "Veb-Hisobot (.HTML)",
                new Vector2(0.282f, 0.062f), new Vector2(0.490f, 0.142f), new Color(0.10f, 0.56f, 0.44f, 0.98f), 13, cardSprite);
            _exportWebBtnText = _exportWebBtn.GetComponentInChildren<Text>();
            _exportWebBtn.onClick.AddListener(HandleExportWebReport);

            _newMissionBtn = MakeUiButton("NewMissionBtn", debriefPanel.transform, "New Mission (Yangi)",
                new Vector2(0.504f, 0.062f), new Vector2(0.712f, 0.142f), MarsPalette.AccentOrange, 13, cardSprite);
            _newMissionBtnText = _newMissionBtn.GetComponentInChildren<Text>();
            _newMissionBtn.onClick.AddListener(() => OnNewMissionRequested?.Invoke());

            _realDataBtn = MakeUiButton("RealDataInfoBtn", debriefPanel.transform, "NASA Real Data Info",
                new Vector2(0.726f, 0.062f), new Vector2(0.940f, 0.142f), new Color(0.16f, 0.30f, 0.52f, 0.98f), 13, cardSprite);
            _realDataBtnText = _realDataBtn.GetComponentInChildren<Text>();
            _realDataBtn.onClick.AddListener(() => OnOpenRealDataInfoRequested?.Invoke());

            // Official "NASA APPROVED" animated ink seal stamp (bottom-right of report box)
            _certApprovedStampGo = MakeRoundedBox("CertApprovedStamp", debriefPanel.transform,
                0.735f, 0.218f, 0.922f, 0.315f, new Color(0.68f, 0.14f, 0.16f, 0.92f), cardSprite, 1.75f);
            _certApprovedStampGo.transform.localRotation = Quaternion.Euler(0f, 0f, -9.5f);
            _certApprovedStampText = MakeUiText("StampTxt", _certApprovedStampGo.transform, "NASA APPROVED\nSOL VERIFIED",
                11, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(1f, 0.92f, 0.68f), 0.05f, 0.06f, 0.95f, 0.94f);
            _certApprovedStampGo.SetActive(false);
        }

        private IEnumerator AnimateApprovedStampRoutine()
        {
            if (_certApprovedStampGo == null) yield break;
            _certApprovedStampGo.SetActive(false);
            yield return new WaitForSeconds(0.45f);
            if (!debriefPanel.activeSelf) yield break;

            _certApprovedStampGo.SetActive(true);
            Transform t = _certApprovedStampGo.transform;
            float elapsed = 0f;
            const float dur = 0.28f;
            bool thumped = false;
            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(elapsed / dur);
                float eased = 1f - Mathf.Pow(1f - u, 3f);
                float s = Mathf.Lerp(3.1f, 0.92f, eased);
                t.localScale = new Vector3(s, s, 1f);
                if (!thumped && u >= 0.72f)
                {
                    thumped = true;
                    FindObjectOfType<SfxPlayer>()?.PlayStampThump();
                    FindObjectOfType<HybridCameraController>()?.TriggerCameraShake(0.28f, 0.22f);
                }
                yield return null;
            }

            // Crisp elastic settle bounce
            float b = 0f;
            while (b < 0.16f)
            {
                b += Time.deltaTime;
                float u = Mathf.Clamp01(b / 0.16f);
                float s = Mathf.Lerp(0.92f, 1.0f, Mathf.Sin(u * Mathf.PI * 0.5f));
                t.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            t.localScale = Vector3.one;
        }

        private void HandleExportWebReport()
        {
            string cmd = _lastMissions != null ? _lastMissions.CadetName : GetCurrentCadetName();
            string htmlPath = MissionTelemetryExporter.ExportAndOpenReport(
                cmd,
                SelectedHeroIndex,
                SelectedSpec,
                _lastSurvived,
                _lastSol,
                _lastReasonUz,
                _lastReasonEn,
                _lastRes,
                _lastMissions);
            FindObjectOfType<SfxPlayer>()?.PlayQuestComplete();
            if (_certSaveToastText != null)
            {
                _certSaveToastText.gameObject.SetActive(true);
                _certSaveToastText.text = LocalizationMgr.Pick(
                    $"HTML + CSV Hisobot ochildi: {Path.GetFileName(htmlPath)}",
                    $"HTML + CSV Report opened: {Path.GetFileName(htmlPath)}");
            }
        }

        private IEnumerator CaptureCertificatePngRoutine()
        {
            if (_savePngBtn != null) _savePngBtn.gameObject.SetActive(false);
            if (_exportWebBtn != null) _exportWebBtn.gameObject.SetActive(false);
            if (_newMissionBtn != null) _newMissionBtn.gameObject.SetActive(false);
            if (_realDataBtn != null) _realDataBtn.gameObject.SetActive(false);
            if (_certSaveToastText != null) _certSaveToastText.gameObject.SetActive(false);

            yield return new WaitForEndOfFrame();

            string safeName = GetCurrentCadetName();
            foreach (char c in Path.GetInvalidFileNameChars())
                safeName = safeName.Replace(c, '_');

            string fileName = $"Mars_Commander_{safeName}_{DateTime.Now:yyyyMMdd_HHmmss}.png";
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string dir = (!string.IsNullOrEmpty(desktop) && Directory.Exists(desktop)) ? desktop : Application.persistentDataPath;
            string fullPath = Path.Combine(dir, fileName);

            Texture2D tex = null;
            string toastMsg = "";
            try
            {
                tex = ScreenCapture.CaptureScreenshotAsTexture();
                if (tex != null)
                {
                    File.WriteAllBytes(fullPath, tex.EncodeToPNG());
                    toastMsg = LocalizationMgr.Pick(
                        $"Sertifikat PNG saqlandi: {fullPath}",
                        $"Badge saved to PNG: {fullPath}");
                    Debug.Log($"[MarsOutpost] Saved Commander Badge PNG to: {fullPath}");
                }
            }
            catch (Exception ex)
            {
                toastMsg = $"PNG save error: {ex.Message}";
            }
            finally
            {
                if (tex != null) Destroy(tex);
                if (_savePngBtn != null) _savePngBtn.gameObject.SetActive(true);
                if (_exportWebBtn != null) _exportWebBtn.gameObject.SetActive(true);
                if (_newMissionBtn != null) _newMissionBtn.gameObject.SetActive(true);
                if (_realDataBtn != null) _realDataBtn.gameObject.SetActive(true);
                if (_certSaveToastText != null)
                {
                    _certSaveToastText.gameObject.SetActive(true);
                    _certSaveToastText.text = toastMsg;
                }
            }
        }

        private Font ResolveUiFont()
        {
            if (debriefHeading != null && debriefHeading.font != null) return debriefHeading.font;
            if (titleHeading != null && titleHeading.font != null) return titleHeading.font;
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        private static GameObject MakeRoundedBox(string name, Transform parent, float minX, float minY, float maxX, float maxY, Color col, Sprite sprite, float ppu = 1.75f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            SetAnchors(rt, minX, minY, maxX, maxY);
            var img = go.AddComponent<Image>();
            img.color = col;
            img.raycastTarget = false;
            if (sprite != null)
            {
                img.sprite = sprite;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = ppu;
            }
            return go;
        }

        private Text MakeUiText(string name, Transform parent, string content, int size, FontStyle style, TextAnchor align, Color col,
            float minX = 0f, float minY = 0f, float maxX = 1f, float maxY = 1f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.localScale = new Vector3(0.5f, 0.5f, 1f);
            SetSupersampledAnchors(rt, minX, minY, maxX, maxY);

            var t = go.AddComponent<Text>();
            t.font = ResolveUiFont();
            t.text = content;
            t.fontSize = Mathf.RoundToInt(size * 2.90f);
            t.fontStyle = style;
            t.lineSpacing = 1.20f;
            t.resizeTextForBestFit = false;
            t.alignment = align;
            t.color = col;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.supportRichText = true;
            return t;
        }

        private Button MakeUiButton(string name, Transform parent, string label, Vector2 aMin, Vector2 aMax, Color bgCol, int fontSize, Sprite sprite = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var img = go.AddComponent<Image>();
            img.color = bgCol;
            if (sprite != null)
            {
                img.sprite = sprite;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 1.75f;
            }
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            MakeUiText("Text", go.transform, label, fontSize, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white, 0.06f, 0.08f, 0.94f, 0.92f);
            return btn;
        }

        private static void SetSupersampledAnchors(RectTransform rt, float minX, float minY, float maxX, float maxY)
        {
            if (rt == null) return;
            if (rt.localScale.x < 0.75f)
            {
                Vector2 aMin = new Vector2(minX, minY);
                Vector2 aMax = new Vector2(maxX, maxY);
                Vector2 aMid = (aMin + aMax) * 0.5f;
                Vector2 aHalf = (aMax - aMin) * 0.5f;
                rt.anchorMin = aMid - aHalf * 2f;
                rt.anchorMax = aMid + aHalf * 2f;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
            }
            else
            {
                SetAnchors(rt, minX, minY, maxX, maxY);
            }
        }

        private static void SetAnchors(RectTransform rt, float minX, float minY, float maxX, float maxY)
        {
            rt.anchorMin = new Vector2(minX, minY);
            rt.anchorMax = new Vector2(maxX, maxY);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
