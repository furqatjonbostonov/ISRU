using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using MarsOutpost.Data;
using MarsOutpost.UI;
using MarsOutpost.World3D;

namespace MarsOutpost.Core
{
    public class AutoShowcaseDirector : MonoBehaviour
    {
        public bool IsShowcaseRunning { get; private set; }

        private HybridCameraController _cam;
        private AstronautController _astronaut;
        private IngenuityDroneController _drone;
        private MarsRoverController _rover;
        private MeteorDefenseSystem _meteorDefense;
        private OutpostBuilderSystem _builder;
        private LavaTubeAndFlagSystem _flagSystem;
        private BaseNightAndVfxController _vfx;
        private SfxPlayer _sfx;
        private Func<bool> _canStart;
        private Action _refreshUi;

        private GameObject _bannerGo;
        private Text _actBadgeText;
        private Text _subtitleText;
        private Coroutine _tourCoro;

        public void Initialize(
            Transform canvasTransform,
            HybridCameraController cam,
            AstronautController astro,
            IngenuityDroneController drone,
            MarsRoverController rover,
            MeteorDefenseSystem meteorDefense,
            OutpostBuilderSystem builder,
            LavaTubeAndFlagSystem flagSystem,
            BaseNightAndVfxController vfx,
            SfxPlayer sfx,
            Func<bool> canStart,
            Action refreshUi)
        {
            _cam = cam;
            _astronaut = astro;
            _drone = drone;
            _rover = rover;
            _meteorDefense = meteorDefense;
            _builder = builder;
            _flagSystem = flagSystem;
            _vfx = vfx;
            _sfx = sfx;
            _canStart = canStart;
            _refreshUi = refreshUi;

            BuildSubtitleUI(canvasTransform);
        }

        private void BuildSubtitleUI(Transform canvasTransform)
        {
            if (_bannerGo != null || canvasTransform == null) return;
            var card = Resources.Load<Sprite>("UI/UI_RoundedCard");
            var pill = Resources.Load<Sprite>("UI/UI_RoundedPill");
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            _bannerGo = new GameObject("AutoShowcaseBanner", typeof(RectTransform), typeof(Image));
            _bannerGo.transform.SetParent(canvasTransform, false);
            var rt = _bannerGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.18f, 0.180f);
            rt.anchorMax = new Vector2(0.82f, 0.258f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var bg = _bannerGo.GetComponent<Image>();
            if (card != null) { bg.sprite = card; bg.type = Image.Type.Sliced; }
            bg.color = new Color(0.03f, 0.06f, 0.13f, 0.94f);
            bg.raycastTarget = false;

            var badgeGo = new GameObject("Badge", typeof(RectTransform), typeof(Image));
            badgeGo.transform.SetParent(rt, false);
            var bRt = badgeGo.GetComponent<RectTransform>();
            bRt.anchorMin = new Vector2(0.02f, 0.62f);
            bRt.anchorMax = new Vector2(0.32f, 0.94f);
            bRt.offsetMin = Vector2.zero;
            bRt.offsetMax = Vector2.zero;
            var bImg = badgeGo.GetComponent<Image>();
            if (pill != null) { bImg.sprite = pill; bImg.type = Image.Type.Sliced; }
            bImg.color = new Color(0.86f, 0.34f, 0.12f, 0.96f);
            bImg.raycastTarget = false;

            _actBadgeText = CreateText(bRt, font, "ActBadge", Vector2.zero, Vector2.one, 10, TextAnchor.MiddleCenter, Color.white);
            _subtitleText = CreateText(rt, font, "Subtitles", new Vector2(0.03f, 0.05f), new Vector2(0.97f, 0.60f), 12, TextAnchor.MiddleCenter, new Color(0.92f, 0.96f, 1f));

            var stopHint = CreateText(rt, font, "StopHint", new Vector2(0.68f, 0.62f), new Vector2(0.98f, 0.94f), 9, TextAnchor.MiddleRight, new Color(0.68f, 0.85f, 0.98f));
            stopHint.text = "[F7] / [Esc]: To'xtatish";

            _bannerGo.SetActive(false);
        }

        public void ToggleShowcase()
        {
            if (IsShowcaseRunning) StopShowcase();
            else StartShowcase();
        }

        public void StartShowcase()
        {
            if (IsShowcaseRunning) return;
            if (_canStart != null && !_canStart()) return;
            IsShowcaseRunning = true;
            if (_astronaut != null) _astronaut.SetControlsEnabled(false);
            if (_bannerGo != null)
            {
                _bannerGo.SetActive(true);
                _bannerGo.transform.SetAsLastSibling();
            }
            _sfx?.PlayHoustonChime();
            _tourCoro = StartCoroutine(ShowcaseRoutine());
        }

        public void StopShowcase()
        {
            if (!IsShowcaseRunning) return;
            IsShowcaseRunning = false;
            if (_tourCoro != null) StopCoroutine(_tourCoro);
            _tourCoro = null;
            _cam?.ClearCinematicPose();
            if (_bannerGo != null) _bannerGo.SetActive(false);
            if (_astronaut != null && (_canStart == null || _canStart()))
                _astronaut.SetControlsEnabled(true);
            _refreshUi?.Invoke();
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.F7))
            {
                if (IsShowcaseRunning) StopShowcase();
                else if (_canStart == null || _canStart()) StartShowcase();
            }
            else if (IsShowcaseRunning && Input.GetKeyDown(KeyCode.Escape))
            {
                StopShowcase();
            }
            else if (IsShowcaseRunning && _canStart != null && !_canStart())
            {
                StopShowcase();
            }
        }

        private IEnumerator ShowcaseRoutine()
        {
            // ACT 1 (0..8s): Ingenuity Mars Helicopter Aerial Recon
            SetSubtitle(
                "AVTO-SHOU • 1/5: INGENUITY VERTOLYOTI",
                "Ingenuity Mars vertolyoti 2,537 RPM parraklari bilan Jezero Kraterini havodan skanerlamoqda.",
                "Ingenuity Mars Helicopter performing aerial Jezero Crater recon at 2,537 RPM.");
            float t = 0f;
            while (t < 8.0f)
            {
                t += Time.deltaTime;
                Vector3 focus = _drone != null ? _drone.transform.position : new Vector3(0f, 12f, 12f);
                float a = t * 0.42f;
                Vector3 camPos = focus + new Vector3(Mathf.Cos(a) * 8.5f, 3.2f, Mathf.Sin(a) * 8.5f);
                _cam?.SetCinematicPose(camPos, focus, 3.5f);
                yield return null;
            }

            // ACT 2 (8..16s): Perseverance Rover + SuperCam Crystal Laser
            SetSubtitle(
                "AVTO-SHOU • 2/5: PERSEVERANCE & SUPERCAM",
                "Perseverance Rover SuperCam lazeri yordamida Mars kristallarida H2O suv-muz izlarini aniqlamoqda.",
                "Perseverance Rover firing SuperCam spectroscopy laser onto Martian mineral crystals.");
            _sfx?.PlayLaserZap();
            var targetCrystal = FindObjectOfType<CrystalScanTarget>();
            if (_rover != null && targetCrystal != null && _vfx != null)
            {
                _vfx.FireCrystalLaser(
                    _rover.transform.position + Vector3.up * 1.4f,
                    targetCrystal.transform.position + Vector3.up * 0.4f,
                    "SUPERCAM H2O ANALIZ");
            }
            t = 0f;
            while (t < 8.0f)
            {
                t += Time.deltaTime;
                Vector3 focus = _rover != null ? _rover.transform.position + Vector3.up * 0.8f : new Vector3(-8f, 1f, 6f);
                float a = 0.8f + t * 0.35f;
                Vector3 camPos = focus + new Vector3(Mathf.Cos(a) * 7.5f, 3.0f, Mathf.Sin(a) * 7.5f);
                _cam?.SetCinematicPose(camPos, focus, 3.6f);
                yield return null;
            }

            // ACT 3 (16..24s): Meteor Shower & Shield Tower Point-Defense Laser Turret
            SetSubtitle(
                "AVTO-SHOU • 3/5: METEORIT MUDOFAASI",
                "Qalqon Minorasi Lazer Turreti osmondan kelayotgan meteoritlarni nishonga olib urib tushirmoqda!",
                "Shield Tower Point-Defense Laser Turret tracking and intercepting incoming meteors!");
            _meteorDefense?.TriggerMeteorShower(3);
            _sfx?.PlayMeteorBoom();
            var shieldGo = GameObject.Find("Module_ShieldTower");
            Vector3 turretFocus = shieldGo != null ? shieldGo.transform.position + Vector3.up * 5.5f : new Vector3(22f, 6f, 20f);
            t = 0f;
            while (t < 8.0f)
            {
                t += Time.deltaTime;
                float a = 2.1f + t * 0.25f;
                Vector3 camPos = turretFocus + new Vector3(Mathf.Cos(a) * 18f, 8.5f, Mathf.Sin(a) * 18f);
                _cam?.SetCinematicPose(camPos, turretFocus + Vector3.up * 4f, 3.2f);
                yield return null;
            }

            // ACT 4 (24..32s): 3D MOXIE O2 Module Drop + Power Conduit Auto-Link
            SetSubtitle(
                "AVTO-SHOU • 4/5: 3D MOXIE QURILISHI",
                "Yangi 3D MOXIE kislorod reaktori Mars yuzasiga tushib, jonli elektr kabeliga ulanmoqda!",
                "Deploying new 3D MOXIE O2 Reactor and linking live animated power conduit to the Plaza Hub!");
            Vector3 buildSpot = _builder != null
                ? _builder.PlaceShowcaseMoxie(new Vector3(9f, 0f, 23f))
                : new Vector3(9f, 0f, 23f);
            t = 0f;
            while (t < 8.0f)
            {
                t += Time.deltaTime;
                float a = -0.5f + t * 0.30f;
                Vector3 camPos = buildSpot + new Vector3(Mathf.Cos(a) * 11f, 5.2f, Mathf.Sin(a) * 11f);
                _cam?.SetCinematicPose(camPos, buildSpot + Vector3.up * 1.4f, 3.4f);
                yield return null;
            }

            // ACT 5 (32..40s): Ceremonial Waving Uzbekistan + NASA Mars Flag
            SetSubtitle(
                "AVTO-SHOU • 5/5: TARIXIY MARS BAYROG'I",
                "Jezero Kraterida O'zbekiston + NASA bayrog'i o'rnatildi! Endi [F8] yoki [P] orqali baholashingiz mumkin.",
                "Uzbekistan + NASA Flag planted in Jezero Crater! Mission ready for hands-on judge evaluation.");
            _flagSystem?.PlantCeremonialFlag();
            t = 0f;
            while (t < 8.0f)
            {
                t += Time.deltaTime;
                Vector3 flagFocus = (_flagSystem != null && _flagSystem.LatestFlagTransform != null)
                    ? _flagSystem.LatestFlagTransform.position + Vector3.up * 2.3f
                    : (_astronaut != null ? _astronaut.transform.position + Vector3.up * 1.6f : new Vector3(0f, 2f, 12f));
                float a = 1.2f + t * 0.28f;
                Vector3 camPos = flagFocus + new Vector3(Mathf.Cos(a) * 5.2f, 1.4f, Mathf.Sin(a) * 5.2f);
                _cam?.SetCinematicPose(camPos, flagFocus, 3.8f);
                yield return null;
            }

            StopShowcase();
        }

        private void SetSubtitle(string badge, string uz, string en)
        {
            if (_actBadgeText != null) _actBadgeText.text = badge;
            if (_subtitleText != null) _subtitleText.text = LocalizationMgr.Pick(uz, en);
        }

        private static Text CreateText(
            RectTransform parent, Font font, string name,
            Vector2 aMin, Vector2 aMax, int size, TextAnchor align, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            Vector2 mid = (aMin + aMax) * 0.5f;
            Vector2 half = (aMax - aMin) * 0.5f;
            rt.anchorMin = mid - half * 2f;
            rt.anchorMax = mid + half * 2f;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.localScale = new Vector3(0.5f, 0.5f, 1f);

            var t = go.GetComponent<Text>();
            t.font = font;
            t.fontSize = Mathf.RoundToInt(size * 2.90f);
            t.fontStyle = FontStyle.Bold;
            t.alignment = align;
            t.color = color;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.raycastTarget = false;
            return t;
        }
    }
}
