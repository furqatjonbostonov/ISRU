using System;
using UnityEngine;
using UnityEngine.UI;
using MarsOutpost.Data;

namespace MarsOutpost.UI
{
    public class PipTelemetryCameraOverlay : MonoBehaviour
    {
        private GameObject _root;
        private RawImage _feedImage;
        private Text _channelText;
        private Text _recText;
        private RenderTexture _rt;
        private Camera _pipCam;

        private Transform _rover;
        private Transform _drone;
        private Func<bool> _shouldShowHud;

        private int _channelIndex;
        private bool _visible = false; // Off by default for 60fps WebGL; toggle via [C] or Tools menu
        private float _renderTimer;
        private float _orbitAngle;

        public void Initialize(
            Transform canvasTransform,
            Transform rover,
            Transform drone,
            Func<bool> shouldShowHud)
        {
            _rover = rover;
            _drone = drone;
            _shouldShowHud = shouldShowHud;

            BuildCamera();
            BuildMonitorUI(canvasTransform);
        }

        private void BuildCamera()
        {
            _rt = new RenderTexture(320, 180, 16, RenderTextureFormat.ARGB32);
            _rt.name = "MarsPipTelemetryRT";
            _rt.Create();

            var camGo = new GameObject("PipLiveFeedCamera");
            camGo.transform.SetParent(transform, false);
            _pipCam = camGo.AddComponent<Camera>();
            _pipCam.enabled = false; // Manual throttled rendering (~22fps) for ultra-low overhead
            _pipCam.targetTexture = _rt;
            _pipCam.fieldOfView = 54f;
            _pipCam.nearClipPlane = 0.25f;
            _pipCam.farClipPlane = 180f;
            _pipCam.depth = -10f;
        }

        private void BuildMonitorUI(Transform canvasTransform)
        {
            var cardSprite = Resources.Load<Sprite>("UI/UI_RoundedCard");
            var pillSprite = Resources.Load<Sprite>("UI/UI_RoundedPill");
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            _root = new GameObject("PipTelemetryMonitor", typeof(RectTransform), typeof(Image), typeof(Button));
            _root.transform.SetParent(canvasTransform, false);
            var rt = _root.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.015f, 0.258f);
            rt.anchorMax = new Vector2(0.215f, 0.455f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var frameImg = _root.GetComponent<Image>();
            if (cardSprite != null) { frameImg.sprite = cardSprite; frameImg.type = Image.Type.Sliced; }
            frameImg.color = new Color(0.04f, 0.08f, 0.15f, 0.92f);

            var btn = _root.GetComponent<Button>();
            btn.onClick.AddListener(CycleChannel);

            // Live video feed viewport
            var rawGo = new GameObject("FeedRaw", typeof(RectTransform), typeof(RawImage));
            rawGo.transform.SetParent(_root.transform, false);
            var rawRt = rawGo.GetComponent<RectTransform>();
            rawRt.anchorMin = new Vector2(0.03f, 0.16f);
            rawRt.anchorMax = new Vector2(0.97f, 0.85f);
            rawRt.offsetMin = Vector2.zero;
            rawRt.offsetMax = Vector2.zero;
            _feedImage = rawGo.GetComponent<RawImage>();
            _feedImage.texture = _rt;
            _feedImage.raycastTarget = false;

            // Header bar
            var hdrGo = new GameObject("Header", typeof(RectTransform), typeof(Image));
            hdrGo.transform.SetParent(_root.transform, false);
            var hdrRt = hdrGo.GetComponent<RectTransform>();
            hdrRt.anchorMin = new Vector2(0.03f, 0.855f);
            hdrRt.anchorMax = new Vector2(0.97f, 0.975f);
            hdrRt.offsetMin = Vector2.zero;
            hdrRt.offsetMax = Vector2.zero;
            var hdrImg = hdrGo.GetComponent<Image>();
            if (pillSprite != null) { hdrImg.sprite = pillSprite; hdrImg.type = Image.Type.Sliced; }
            hdrImg.color = new Color(0.08f, 0.16f, 0.28f, 0.95f);
            hdrImg.raycastTarget = false;

            _recText = CreateText(_root.transform, font, "Rec",
                new Vector2(0.05f, 0.855f), new Vector2(0.32f, 0.975f),
                9, TextAnchor.MiddleLeft, new Color(0.98f, 0.30f, 0.25f));

            _channelText = CreateText(_root.transform, font, "Channel",
                new Vector2(0.28f, 0.855f), new Vector2(0.95f, 0.975f),
                9, TextAnchor.MiddleRight, new Color(0.76f, 0.92f, 1f));

            var hintText = CreateText(_root.transform, font, "Hint",
                new Vector2(0.04f, 0.02f), new Vector2(0.96f, 0.15f),
                9, TextAnchor.MiddleCenter, new Color(0.75f, 0.82f, 0.92f));
            hintText.text = LocalizationMgr.Pick(
                "Bosish: Kanal almashtirish • [C]: Yopish/Ochish",
                "Click: Switch Feed • [C]: Toggle PiP");
        }

        public void ToggleVisible()
        {
            _visible = !_visible;
        }

        public void CycleChannel()
        {
            _channelIndex = (_channelIndex + 1) % 3;
            RenderNow();
        }

        private void Update()
        {
            bool hudOn = _shouldShowHud == null || _shouldShowHud();
            if (hudOn && Input.GetKeyDown(KeyCode.C))
                ToggleVisible();

            bool show = hudOn && _visible;
            if (_root != null && _root.activeSelf != show)
                _root.SetActive(show);

            if (!show || _pipCam == null) return;

            UpdateChannelTransform();

            bool recBlink = Mathf.Sin(Time.unscaledTime * 4.5f) > 0f;
            if (_recText != null)
                _recText.text = recBlink ? "● LIVE" : "○ LIVE";

            if (_channelText != null)
            {
                _channelText.text = _channelIndex switch
                {
                    0 => "PERSEVERANCE CAM",
                    1 => "INGENUITY RECON",
                    _ => "ORBITAL SAT-1"
                };
            }

            _renderTimer += Time.unscaledDeltaTime;
            if (_renderTimer >= 0.045f)
            {
                _renderTimer = 0f;
                RenderNow();
            }
        }

        private void UpdateChannelTransform()
        {
            if (_channelIndex == 0 && _rover != null)
            {
                _pipCam.transform.position = _rover.position + Vector3.up * 1.65f + _rover.forward * 0.9f;
                _pipCam.transform.rotation = Quaternion.LookRotation(_rover.forward + Vector3.down * 0.12f, Vector3.up);
            }
            else if (_channelIndex == 1 && _drone != null)
            {
                _pipCam.transform.position = _drone.position + Vector3.down * 0.35f;
                Vector3 fwd = _drone.forward + Vector3.down * 0.45f;
                _pipCam.transform.rotation = Quaternion.LookRotation(fwd.normalized, Vector3.up);
            }
            else
            {
                _orbitAngle += Time.deltaTime * 0.24f;
                Vector3 center = new Vector3(0f, 3f, 8f);
                _pipCam.transform.position = center + new Vector3(Mathf.Cos(_orbitAngle) * 34f, 20f, Mathf.Sin(_orbitAngle) * 34f);
                _pipCam.transform.LookAt(center);
            }
        }

        private void RenderNow()
        {
            if (_pipCam == null || _rt == null) return;
            UpdateChannelTransform();
            _pipCam.Render();
        }

        private void OnDestroy()
        {
            if (_rt != null)
            {
                _rt.Release();
                Destroy(_rt);
            }
        }

        private static Text CreateText(
            Transform parent, Font font, string name,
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
