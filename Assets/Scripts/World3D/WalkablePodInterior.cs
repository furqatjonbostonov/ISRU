using System.Collections.Generic;
using UnityEngine;

namespace MarsOutpost.World3D
{
    /// <summary>
    /// Tracks whether the Astronaut is currently inside any octagonal pod dome or
    /// pressurized connecting tunnel so the camera switches smoothly to First-Person Eye-View
    /// indoors and restores 3rd-Person outside.
    /// </summary>
    public class WalkablePodInterior : MonoBehaviour
    {
        public GameObject roofGroup;
        public Light interiorLight;
        public float innerRevealRadius = 7.4f;

        [Header("Tunnel Box Zone (Optional)")]
        public bool isTunnelZone;
        public Vector2 tunnelHalfExtents = new Vector2(2.3f, 8f);

        private static readonly HashSet<WalkablePodInterior> ActiveInside = new HashSet<WalkablePodInterior>();
        public static bool IsPlayerInsideAnyPod => ActiveInside.Count > 0;

        private Transform _player;
        private bool _playerInside;
        private bool _lastRoofHidden;
        private float _baseLightIntensity;

        private void Start()
        {
            var ctrl = FindObjectOfType<AstronautController>();
            if (ctrl != null) _player = ctrl.transform;
            if (interiorLight != null) _baseLightIntensity = interiorLight.intensity;
        }

        private void OnDisable()
        {
            ActiveInside.Remove(this);
        }

        private void Update()
        {
            if (_player == null) return;

            bool insideNow;
            if (isTunnelZone)
            {
                Vector3 local = transform.InverseTransformPoint(_player.position);
                insideNow = Mathf.Abs(local.x) <= tunnelHalfExtents.x &&
                            Mathf.Abs(local.z) <= tunnelHalfExtents.y &&
                            Mathf.Abs(local.y) <= 5.5f;
            }
            else
            {
                float d = Vector2.Distance(
                    new Vector2(_player.position.x, _player.position.z),
                    new Vector2(transform.position.x, transform.position.z));
                insideNow = d <= innerRevealRadius && Mathf.Abs(_player.position.y - transform.position.y) <= 5.5f;
            }

            // Keep the dome roof visible during First-Person Eye-View (immersion overhead!),
            // and hide it only if the player toggles Tactical Overview while inside.
            bool hideRoof = insideNow && HybridCameraController.IsOverviewStatic;
            if (roofGroup != null && hideRoof != _lastRoofHidden)
            {
                _lastRoofHidden = hideRoof;
                roofGroup.SetActive(!hideRoof);
            }

            if (insideNow == _playerInside) return;

            _playerInside = insideNow;
            if (insideNow)
                ActiveInside.Add(this);
            else
                ActiveInside.Remove(this);

            if (interiorLight != null)
                interiorLight.intensity = insideNow ? Mathf.Max(2.8f, _baseLightIntensity * 1.55f) : _baseLightIntensity;
        }
    }
}
