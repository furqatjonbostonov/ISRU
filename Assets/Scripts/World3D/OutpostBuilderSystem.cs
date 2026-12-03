using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using MarsOutpost.Data;
using MarsOutpost.Gameplay;
using MarsOutpost.UI;

namespace MarsOutpost.World3D
{
    public enum BlueprintKind
    {
        SolarWing = 0,
        MoxieReactor = 1,
        RegolithDome = 2
    }

    public class OutpostBuilderSystem : MonoBehaviour
    {
        private class BuiltSite
        {
            public GameObject go;
            public BlueprintKind kind;
            public float dropProgress;
            public Vector3 targetPos;
        }

        public bool IsBuildMode { get; private set; }
        public int BuiltCount => _builtSites.Count;

        private BlueprintKind _selectedKind = BlueprintKind.SolarWing;
        private Transform _astronaut;
        private OutpostResourceSystem _resources;
        private OutpostPowerConduits _conduits;
        private SfxPlayer _sfx;
        private Action<string, string> _toast;
        private Action _refreshUi;
        private Func<bool> _canPlay;

        private GameObject _barGo;
        private readonly Image[] _btnImages = new Image[3];
        private readonly Text[] _btnTexts = new Text[3];
        private GameObject _holoRoot;
        private Material _holoMat;
        private Vector3 _previewPos;
        private float _buildCooldown;
        private readonly List<BuiltSite> _builtSites = new List<BuiltSite>();

        public void Initialize(
            Transform canvasTransform,
            Transform astronaut,
            OutpostResourceSystem res,
            OutpostPowerConduits conduits,
            SfxPlayer sfx,
            Action<string, string> toast,
            Action refreshUi,
            Func<bool> canPlay)
        {
            _astronaut = astronaut;
            _resources = res;
            _conduits = conduits;
            _sfx = sfx;
            _toast = toast;
            _refreshUi = refreshUi;
            _canPlay = canPlay;

            BuildToolbarUI(canvasTransform);
            BuildHologramPreview();
        }

        private void BuildToolbarUI(Transform canvasTransform)
        {
            var pill = Resources.Load<Sprite>("UI/UI_RoundedPill");
            var card = Resources.Load<Sprite>("UI/UI_RoundedCard");
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            _barGo = new GameObject("OutpostBuildToolbar", typeof(RectTransform), typeof(Image));
            _barGo.transform.SetParent(canvasTransform, false);
            var rt = _barGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.24f, 0.180f);
            rt.anchorMax = new Vector2(0.76f, 0.245f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var bg = _barGo.GetComponent<Image>();
            if (card != null) { bg.sprite = card; bg.type = Image.Type.Sliced; }
            bg.color = new Color(0.05f, 0.10f, 0.18f, 0.94f);

            float[] x0 = { 0.02f, 0.27f, 0.52f };
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                var bGo = new GameObject("BP_" + i, typeof(RectTransform), typeof(Image), typeof(Button));
                bGo.transform.SetParent(_barGo.transform, false);
                var bRt = bGo.GetComponent<RectTransform>();
                bRt.anchorMin = new Vector2(x0[i], 0.12f);
                bRt.anchorMax = new Vector2(x0[i] + 0.23f, 0.88f);
                bRt.offsetMin = Vector2.zero;
                bRt.offsetMax = Vector2.zero;
                var img = bGo.GetComponent<Image>();
                if (pill != null) { img.sprite = pill; img.type = Image.Type.Sliced; }
                _btnImages[i] = img;
                var btn = bGo.GetComponent<Button>();
                btn.onClick.AddListener(() => SelectKind((BlueprintKind)idx));

                var tGo = new GameObject("Txt", typeof(RectTransform), typeof(Text));
                tGo.transform.SetParent(bRt, false);
                var tRt = tGo.GetComponent<RectTransform>();
                tRt.anchorMin = new Vector2(-0.5f, -0.5f);
                tRt.anchorMax = new Vector2(1.5f, 1.5f);
                tRt.offsetMin = Vector2.zero;
                tRt.offsetMax = Vector2.zero;
                tRt.localScale = new Vector3(0.5f, 0.5f, 1f);
                var t = tGo.GetComponent<Text>();
                t.font = font;
                t.fontSize = Mathf.RoundToInt(10f * 2.90f);
                t.fontStyle = FontStyle.Bold;
                t.alignment = TextAnchor.MiddleCenter;
                t.color = Color.white;
                t.verticalOverflow = VerticalWrapMode.Truncate;
                t.raycastTarget = false;
                _btnTexts[i] = t;
            }

            // Place button
            var placeGo = new GameObject("PlaceNowBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            placeGo.transform.SetParent(_barGo.transform, false);
            var pRt = placeGo.GetComponent<RectTransform>();
            pRt.anchorMin = new Vector2(0.77f, 0.12f);
            pRt.anchorMax = new Vector2(0.98f, 0.88f);
            pRt.offsetMin = Vector2.zero;
            pRt.offsetMax = Vector2.zero;
            var pImg = placeGo.GetComponent<Image>();
            if (pill != null) { pImg.sprite = pill; pImg.type = Image.Type.Sliced; }
            pImg.color = new Color(0.14f, 0.68f, 0.42f, 0.96f);
            placeGo.GetComponent<Button>().onClick.AddListener(TryPlaceSelectedModule);

            var ptGo = new GameObject("Txt", typeof(RectTransform), typeof(Text));
            ptGo.transform.SetParent(pRt, false);
            var ptRt = ptGo.GetComponent<RectTransform>();
            ptRt.anchorMin = new Vector2(-0.5f, -0.5f);
            ptRt.anchorMax = new Vector2(1.5f, 1.5f);
            ptRt.offsetMin = Vector2.zero;
            ptRt.offsetMax = Vector2.zero;
            ptRt.localScale = new Vector3(0.5f, 0.5f, 1f);
            var pt = ptGo.GetComponent<Text>();
            pt.font = font;
            pt.text = LocalizationMgr.Pick("QURISH [Enter]", "BUILD [Enter]");
            pt.fontSize = Mathf.RoundToInt(10f * 2.90f);
            pt.fontStyle = FontStyle.Bold;
            pt.alignment = TextAnchor.MiddleCenter;
            pt.color = Color.white;
            pt.verticalOverflow = VerticalWrapMode.Truncate;
            pt.raycastTarget = false;

            _barGo.SetActive(false);
        }

        private void BuildHologramPreview()
        {
            _holoRoot = new GameObject("BlueprintHologramPreview");
            _holoRoot.transform.SetParent(transform, false);

            _holoMat = new Material(Shader.Find("Standard"));
            _holoMat.SetFloat("_Mode", 2f);
            _holoMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            _holoMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            _holoMat.SetInt("_ZWrite", 0);
            _holoMat.EnableKeyword("_ALPHABLEND_ON");
            _holoMat.EnableKeyword("_EMISSION");
            _holoMat.renderQueue = 3000;
            _holoMat.color = new Color(0.18f, 0.88f, 1f, 0.36f);
            _holoMat.SetColor("_EmissionColor", new Color(0.15f, 0.80f, 1f) * 1.1f);

            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.transform.SetParent(_holoRoot.transform, false);
            body.transform.localPosition = new Vector3(0f, 1.25f, 0f);
            body.transform.localScale = new Vector3(3.4f, 2.3f, 3.4f);
            Destroy(body.GetComponent<Collider>());
            body.GetComponent<Renderer>().sharedMaterial = _holoMat;

            var pad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pad.transform.SetParent(_holoRoot.transform, false);
            pad.transform.localPosition = new Vector3(0f, 0.08f, 0f);
            pad.transform.localScale = new Vector3(4.2f, 0.08f, 4.2f);
            Destroy(pad.GetComponent<Collider>());
            pad.GetComponent<Renderer>().sharedMaterial = _holoMat;

            _holoRoot.SetActive(false);
        }

        public void ToggleBuildMode()
        {
            SetBuildMode(!IsBuildMode);
        }

        public void SetBuildMode(bool enabled)
        {
            IsBuildMode = enabled;
            if (_barGo != null) _barGo.SetActive(enabled);
            if (_holoRoot != null) _holoRoot.SetActive(enabled);
            RefreshButtons();
            if (enabled)
            {
                _toast?.Invoke(
                    "3D BAZA QURISH REJIMI YOQILDI! Modul tanlang va [Click]/[Enter] bosing.",
                    "3D OUTPOST BUILD MODE ON! Pick a blueprint and press [Click]/[Enter].");
            }
        }

        public void SelectKind(BlueprintKind kind)
        {
            _selectedKind = kind;
            _sfx?.PlayClick();
            RefreshButtons();
        }

        private void RefreshButtons()
        {
            string[] uz = { "1. Quyosh (+Quvvat)", "2. MOXIE (+O2)", "3. Gumbaz (+Qalqon)" };
            string[] en = { "1. Solar (+Power)", "2. MOXIE (+O2)", "3. Dome (+Shield)" };

            for (int i = 0; i < 3; i++)
            {
                if (_btnTexts[i] != null)
                    _btnTexts[i].text = LocalizationMgr.Pick(uz[i], en[i]);
                if (_btnImages[i] != null)
                    _btnImages[i].color = (int)_selectedKind == i
                        ? new Color(0.16f, 0.56f, 0.88f, 0.96f)
                        : new Color(0.12f, 0.18f, 0.28f, 0.92f);
            }
        }

        private void Update()
        {
            bool playing = _canPlay == null || _canPlay();
            if (!playing && IsBuildMode)
                SetBuildMode(false);

            if (playing && Input.GetKeyDown(KeyCode.B))
                ToggleBuildMode();

            if (_buildCooldown > 0f) _buildCooldown -= Time.deltaTime;

            // Animate freshly dropped modules
            for (int i = 0; i < _builtSites.Count; i++)
            {
                var s = _builtSites[i];
                if (s.go == null || s.dropProgress >= 1f) continue;
                s.dropProgress = Mathf.Min(1f, s.dropProgress + Time.deltaTime * 2.4f);
                float lift = (1f - s.dropProgress) * (1f - s.dropProgress) * 9f;
                s.go.transform.position = s.targetPos + Vector3.up * lift;
            }

            if (!IsBuildMode || !playing) return;

            if (Input.GetKeyDown(KeyCode.Alpha1)) SelectKind(BlueprintKind.SolarWing);
            if (Input.GetKeyDown(KeyCode.Alpha2)) SelectKind(BlueprintKind.MoxieReactor);
            if (Input.GetKeyDown(KeyCode.Alpha3)) SelectKind(BlueprintKind.RegolithDome);

            UpdatePreviewPosition();

            bool clickedWorld = Input.GetMouseButtonDown(0) &&
                (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject());
            if (clickedWorld || Input.GetKeyDown(KeyCode.Return))
            {
                TryPlaceSelectedModule();
            }
        }

        private void UpdatePreviewPosition()
        {
            Vector3 candidate = _astronaut != null
                ? _astronaut.position + _astronaut.forward * 6.2f
                : new Vector3(0f, 0f, 18f);

            var cam = Camera.main;
            if (cam != null)
            {
                Ray ray = cam.ScreenPointToRay(Input.mousePosition);
                Plane marsPlane = new Plane(Vector3.up, new Vector3(0f, MarsTerrainBuilder.SampleHeight(candidate.x, candidate.z), 0f));
                if (marsPlane.Raycast(ray, out float enter) && enter > 1f && enter < 90f)
                {
                    Vector3 hit = ray.GetPoint(enter);
                    if (new Vector2(hit.x, hit.z).magnitude < 78f)
                        candidate = hit;
                }
            }

            candidate.y = MarsTerrainBuilder.SampleHeight(candidate.x, candidate.z);
            _previewPos = candidate;
            if (_holoRoot != null)
            {
                _holoRoot.transform.position = candidate;
                _holoRoot.transform.Rotate(0f, Time.deltaTime * 24f, 0f, Space.Self);
            }
        }

        public void TryPlaceSelectedModule()
        {
            PlaceModuleInternal(_selectedKind, _previewPos, false);
        }

        public Vector3 PlaceShowcaseMoxie(Vector3 worldPos)
        {
            worldPos.y = MarsTerrainBuilder.SampleHeight(worldPos.x, worldPos.z);
            PlaceModuleInternal(BlueprintKind.MoxieReactor, worldPos, true);
            return worldPos;
        }

        private void PlaceModuleInternal(BlueprintKind kind, Vector3 targetPos, bool bypassCooldown)
        {
            if (!bypassCooldown && _buildCooldown > 0f) return;
            if (_builtSites.Count >= 9)
            {
                _toast?.Invoke(
                    "Maksimal 9 ta qo'shimcha modul qurildi!",
                    "Maximum 9 custom outpost modules constructed!");
                return;
            }

            if (!bypassCooldown) _buildCooldown = 0.85f;
            GameObject built = CreateModuleMesh(kind);
            built.transform.position = targetPos + Vector3.up * 9f;
            _builtSites.Add(new BuiltSite
            {
                go = built,
                kind = kind,
                dropProgress = 0f,
                targetPos = targetPos
            });

            // Connect animated 3D power conduit right to the Plaza Hub
            built.transform.position = targetPos;
            _conduits?.ConnectCustomModule(built.transform);
            built.transform.position = targetPos + Vector3.up * 9f;

            _sfx?.PlayQuestComplete();

            switch (kind)
            {
                case BlueprintKind.SolarWing:
                    _resources?.ApplyDirectDelta(12f, 0f, 0f, 4f);
                    _resources?.AddTimeCapsuleArtifact("Yangi 3D Quyosh Qanoti qurildi (+12% Quvvat)", "Constructed 3D Solar Wing Array (+12% Power)");
                    _toast?.Invoke("3D QUYOSH QANOTI QURILDI! (+12% Quvvat • +4% Ilmiy)", "3D SOLAR WING BUILT! (+12% Power • +4% Science)");
                    break;
                case BlueprintKind.MoxieReactor:
                    _resources?.ApplyDirectDelta(-4f, 14f, 0f, 5f);
                    _resources?.AddTimeCapsuleArtifact("MOXIE Kislorod Reaktori qurildi (+14% Hayot)", "Constructed MOXIE O2 Reactor (+14% Life Support)");
                    _toast?.Invoke("MOXIE O2 REAKTORI QURILDI! (+14% Hayot • +5% Ilmiy)", "MOXIE O2 REACTOR BUILT! (+14% Life • +5% Science)");
                    break;
                case BlueprintKind.RegolithDome:
                    _resources?.ApplyDirectDelta(-3f, 0f, 15f, 4f);
                    _resources?.AddTimeCapsuleArtifact("Regolit Qalqon Gumbazi qurildi (+15% Qalqon)", "Constructed Regolith Shield Dome (+15% Shield)");
                    _toast?.Invoke("REGOLIT QALQON GUMBAZI QURILDI! (+15% Qalqon • +4% Ilmiy)", "REGOLITH SHIELD DOME BUILT! (+15% Shield • +4% Science)");
                    break;
            }

            _refreshUi?.Invoke();
        }

        private static GameObject CreateModuleMesh(BlueprintKind kind)
        {
            var root = new GameObject("CustomBuilt_" + kind + "_" + Time.frameCount);
            var metal = new Material(Shader.Find("Standard")) { color = new Color(0.72f, 0.76f, 0.84f) };
            var accent = new Material(Shader.Find("Standard"));
            accent.EnableKeyword("_EMISSION");

            var basePad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            basePad.transform.SetParent(root.transform, false);
            basePad.transform.localPosition = new Vector3(0f, 0.14f, 0f);
            basePad.transform.localScale = new Vector3(3.6f, 0.14f, 3.6f);
            basePad.GetComponent<Renderer>().sharedMaterial = metal;

            if (kind == BlueprintKind.SolarWing)
            {
                accent.color = new Color(0.10f, 0.24f, 0.56f);
                accent.SetColor("_EmissionColor", new Color(0.12f, 0.55f, 0.95f) * 0.45f);

                var mast = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                mast.transform.SetParent(root.transform, false);
                mast.transform.localPosition = new Vector3(0f, 1.4f, 0f);
                mast.transform.localScale = new Vector3(0.45f, 1.3f, 0.45f);
                mast.GetComponent<Renderer>().sharedMaterial = metal;

                var wing = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wing.transform.SetParent(root.transform, false);
                wing.transform.localPosition = new Vector3(0f, 2.55f, 0f);
                wing.transform.localRotation = Quaternion.Euler(24f, 0f, 0f);
                wing.transform.localScale = new Vector3(4.6f, 0.12f, 2.4f);
                wing.GetComponent<Renderer>().sharedMaterial = accent;
            }
            else if (kind == BlueprintKind.MoxieReactor)
            {
                accent.color = new Color(0.18f, 0.86f, 0.95f);
                accent.SetColor("_EmissionColor", new Color(0.18f, 0.88f, 1f) * 1.3f);

                var tank = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                tank.transform.SetParent(root.transform, false);
                tank.transform.localPosition = new Vector3(0f, 1.4f, 0f);
                tank.transform.localScale = new Vector3(1.6f, 1.25f, 1.6f);
                tank.GetComponent<Renderer>().sharedMaterial = metal;

                var core = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                core.transform.SetParent(root.transform, false);
                core.transform.localPosition = new Vector3(0f, 1.75f, 0f);
                core.transform.localScale = new Vector3(1.72f, 0.35f, 1.72f);
                core.GetComponent<Renderer>().sharedMaterial = accent;
            }
            else
            {
                accent.color = new Color(0.76f, 0.44f, 0.28f);
                accent.SetColor("_EmissionColor", new Color(0.28f, 0.72f, 0.98f) * 0.45f);

                var dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                dome.transform.SetParent(root.transform, false);
                dome.transform.localPosition = new Vector3(0f, 0.55f, 0f);
                dome.transform.localScale = new Vector3(3.4f, 2.4f, 3.4f);
                dome.GetComponent<Renderer>().sharedMaterial = accent;
            }

            return root;
        }
    }
}
