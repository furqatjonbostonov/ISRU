using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using MarsOutpost.Core;
using MarsOutpost.Data;

namespace MarsOutpost.UI
{
    /// <summary>
    /// Minimal studio virtual joystick + Jump/Use buttons shown automatically on mobile/touch browsers
    /// so Mars Outpost is smooth on both desktop WebGL and future mobile devices.
    /// </summary>
    public class MobileTouchOverlay : MonoBehaviour
    {
        private GameObject _root;
        private Func<bool> _shouldShow;
        private bool _forceShow;
        private bool _built;

        private Text _jumpText;
        private Text _useText;

        public bool IsTouchVisible => (_forceShow || Application.isMobilePlatform || Input.touchSupported) && (_shouldShow == null || _shouldShow());

        public void Initialize(Transform canvasTransform, Func<bool> shouldShow)
        {
            _shouldShow = shouldShow;
            if (_built || canvasTransform == null) return;
            _built = true;

            var pill = Resources.Load<Sprite>("UI/UI_RoundedPill");
            var card = Resources.Load<Sprite>("UI/UI_RoundedCard");
            Font uiFont = Resources.Load<Font>("PlusJakartaSans-Bold") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            _root = new GameObject("MobileTouchOverlay", typeof(RectTransform));
            _root.transform.SetParent(canvasTransform, false);
            var rootRt = _root.GetComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;

            // Bottom-left Virtual Joystick Pad
            var padGo = new GameObject("TouchJoystickPad", typeof(RectTransform), typeof(Image), typeof(TouchJoystickHandler));
            padGo.transform.SetParent(_root.transform, false);
            var padRt = padGo.GetComponent<RectTransform>();
            padRt.anchorMin = new Vector2(0.03f, 0.14f);
            padRt.anchorMax = new Vector2(0.03f, 0.14f);
            padRt.pivot = new Vector2(0f, 0f);
            padRt.sizeDelta = new Vector2(146f, 146f);
            var padImg = padGo.GetComponent<Image>();
            if (pill != null) { padImg.sprite = pill; padImg.type = Image.Type.Sliced; }
            padImg.color = new Color(0.08f, 0.14f, 0.24f, 0.56f);

            var knobGo = new GameObject("Knob", typeof(RectTransform), typeof(Image));
            knobGo.transform.SetParent(padGo.transform, false);
            var knobRt = knobGo.GetComponent<RectTransform>();
            knobRt.anchorMin = new Vector2(0.5f, 0.5f);
            knobRt.anchorMax = new Vector2(0.5f, 0.5f);
            knobRt.sizeDelta = new Vector2(62f, 62f);
            var knobImg = knobGo.GetComponent<Image>();
            if (pill != null) { knobImg.sprite = pill; knobImg.type = Image.Type.Sliced; }
            knobImg.color = new Color(0.28f, 0.84f, 1f, 0.85f);
            knobImg.raycastTarget = false;

            var joy = padGo.GetComponent<TouchJoystickHandler>();
            joy.Setup(padRt, knobRt, 48f);

            // Bottom-right Studio Action Buttons (USE + JUMP)
            _useText = BuildTouchActionBtn("TouchUseBtn", _root.transform, card, uiFont,
                new Vector2(0.84f, 0.19f), new Vector2(0.96f, 0.295f),
                new Color(0.92f, 0.45f, 0.14f, 0.88f), "USE", () => TouchControlBridge.RequestAction());

            _jumpText = BuildTouchActionBtn("TouchJumpBtn", _root.transform, card, uiFont,
                new Vector2(0.73f, 0.19f), new Vector2(0.83f, 0.275f),
                new Color(0.16f, 0.46f, 0.72f, 0.84f), "JUMP", () => TouchControlBridge.RequestJump());

            _root.SetActive(false);
        }

        public void ToggleForceTouch()
        {
            _forceShow = !_forceShow;
            UpdateVisibility();
        }

        public void RefreshLabels()
        {
            if (_jumpText != null) _jumpText.text = LocalizationMgr.Pick("SAKRASH", "JUMP");
            if (_useText != null) _useText.text = LocalizationMgr.Pick("BOSISH", "USE");
        }

        private void Update()
        {
            UpdateVisibility();
        }

        private void UpdateVisibility()
        {
            if (!_built || _root == null) return;
            bool show = IsTouchVisible;
            if (_root.activeSelf != show)
            {
                _root.SetActive(show);
                if (!show) TouchControlBridge.Reset();
                else RefreshLabels();
            }
        }

        private static Text BuildTouchActionBtn(
            string name,
            Transform parent,
            Sprite sprite,
            Font font,
            Vector2 aMin,
            Vector2 aMax,
            Color bgCol,
            string label,
            Action onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var img = go.GetComponent<Image>();
            if (sprite != null) { img.sprite = sprite; img.type = Image.Type.Sliced; }
            img.color = bgCol;

            var btn = go.GetComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());

            var tGo = new GameObject("Lbl", typeof(RectTransform), typeof(Text));
            tGo.transform.SetParent(go.transform, false);
            var tRt = tGo.GetComponent<RectTransform>();
            tRt.anchorMin = Vector2.zero;
            tRt.anchorMax = Vector2.one;
            tRt.offsetMin = Vector2.zero;
            tRt.offsetMax = Vector2.zero;
            var txt = tGo.GetComponent<Text>();
            txt.font = font;
            txt.fontSize = 18;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = Color.white;
            txt.text = label;
            txt.raycastTarget = false;
            return txt;
        }
    }

    public class TouchJoystickHandler : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private RectTransform _pad;
        private RectTransform _knob;
        private float _maxRadius = 48f;

        public void Setup(RectTransform pad, RectTransform knob, float maxRadius)
        {
            _pad = pad;
            _knob = knob;
            _maxRadius = maxRadius;
        }

        public void OnPointerDown(PointerEventData eventData) => OnDrag(eventData);

        public void OnDrag(PointerEventData eventData)
        {
            if (_pad == null || _knob == null) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_pad, eventData.position, eventData.pressEventCamera, out Vector2 local))
                return;

            Vector2 center = _pad.rect.center;
            Vector2 delta = local - center;
            if (delta.magnitude > _maxRadius)
                delta = delta.normalized * _maxRadius;

            _knob.anchoredPosition = delta;
            TouchControlBridge.MoveAxis = delta / _maxRadius;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (_knob != null) _knob.anchoredPosition = Vector2.zero;
            TouchControlBridge.MoveAxis = Vector2.zero;
        }
    }
}
