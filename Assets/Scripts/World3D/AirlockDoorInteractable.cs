using UnityEngine;
using MarsOutpost.Data;
using MarsOutpost.UI;

namespace MarsOutpost.World3D
{
    /// <summary>
    /// Interactive 2-leaf sliding NASA airlock door. Clicking or pressing [E] slides both
    /// doors apart with hydraulic status LED feedback so the Astronaut can walk inside the pod.
    /// </summary>
    public class AirlockDoorInteractable : MonoBehaviour
    {
        public Transform leftDoorLeaf;
        public Transform rightDoorLeaf;
        public Collider doorBlockerCollider;
        public Renderer statusLedRenderer;
        public Transform approachOutside;
        public Transform approachInside;

        public float slideDistance = 1.55f;
        public bool IsOpen { get; private set; }

        private Vector3 _leftClosedLocal;
        private Vector3 _rightClosedLocal;
        private float _openAmount;
        private float _autoCloseTimer;
        private Transform _player;

        private static readonly Color LedLockedAmber = new Color(1.0f, 0.56f, 0.12f);
        private static readonly Color LedOpenGreen   = new Color(0.22f, 0.92f, 0.45f);

        private void Awake()
        {
            if (leftDoorLeaf != null) _leftClosedLocal = leftDoorLeaf.localPosition;
            if (rightDoorLeaf != null) _rightClosedLocal = rightDoorLeaf.localPosition;
            UpdateLed();
        }

        private void Start()
        {
            var ctrl = FindObjectOfType<AstronautController>();
            if (ctrl != null) _player = ctrl.transform;
        }

        public Vector3 GetBestApproachPoint(Vector3 fromPos)
        {
            if (approachOutside == null && approachInside == null) return transform.position;
            if (approachInside == null) return approachOutside.position;
            if (approachOutside == null) return approachInside.position;

            float dOut = Vector3.SqrMagnitude(fromPos - approachOutside.position);
            float dIn = Vector3.SqrMagnitude(fromPos - approachInside.position);
            return dOut <= dIn ? approachOutside.position : approachInside.position;
        }

        public bool ToggleDoor()
        {
            IsOpen = !IsOpen;
            if (IsOpen) _autoCloseTimer = 11f;
            UpdateLed();
            return IsOpen;
        }

        public void OpenDoor()
        {
            if (IsOpen)
            {
                _autoCloseTimer = 11f;
                return;
            }
            IsOpen = true;
            _autoCloseTimer = 11f;
            UpdateLed();
        }

        public string GetPromptLabel()
        {
            return IsOpen
                ? LocalizationMgr.Pick("[E] Eshikni Yopish", "[E] Close Airlock Door")
                : LocalizationMgr.Pick("[E] Eshikni Ochib Kirish", "[E] Open Airlock Door");
        }

        private void Update()
        {
            if (IsOpen && _player != null)
            {
                float dist = Vector2.Distance(
                    new Vector2(_player.position.x, _player.position.z),
                    new Vector2(transform.position.x, transform.position.z));
                if (dist > 7.5f)
                {
                    _autoCloseTimer -= Time.deltaTime;
                    if (_autoCloseTimer <= 0f)
                    {
                        IsOpen = false;
                        UpdateLed();
                    }
                }
                else
                {
                    _autoCloseTimer = 11f;
                }
            }

            float target = IsOpen ? 1f : 0f;
            _openAmount = Mathf.MoveTowards(_openAmount, target, Time.deltaTime * 2.8f);

            if (leftDoorLeaf != null)
                leftDoorLeaf.localPosition = _leftClosedLocal + new Vector3(-slideDistance * _openAmount, 0f, 0f);
            if (rightDoorLeaf != null)
                rightDoorLeaf.localPosition = _rightClosedLocal + new Vector3(slideDistance * _openAmount, 0f, 0f);

            if (doorBlockerCollider != null)
                doorBlockerCollider.enabled = _openAmount < 0.55f;
        }

        private void UpdateLed()
        {
            if (statusLedRenderer == null || statusLedRenderer.sharedMaterial == null) return;
            Color col = IsOpen ? LedOpenGreen : LedLockedAmber;
            var mat = statusLedRenderer.material;
            mat.color = col;
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", col * 2.2f);
            }
        }
    }
}
