using System;
using System.Collections.Generic;
using UnityEngine;
using MarsOutpost.World3D;

namespace MarsOutpost.UI
{
    /// <summary>
    /// Renders vertical 3D sky waypoint beacons above active crystals and the Time Capsule
    /// without placing a blocking compass bar over the top HUD.
    /// </summary>
    public class CompassAndWaypointsOverlay : MonoBehaviour
    {
        private class BeaconPillar
        {
            public Transform target;
            public CrystalScanTarget crystal;
            public LineRenderer line;
            public Color baseColor;
        }

        private readonly List<BeaconPillar> _beacons = new List<BeaconPillar>();

        private Func<bool> _shouldShowHud;
        private Transform _capsuleTransform;
        private CrystalScanTarget[] _crystals = Array.Empty<CrystalScanTarget>();

        public void Initialize(
            Transform canvasTransform,
            Transform astronaut,
            Transform rover,
            Func<bool> isRoverMode,
            Func<bool> shouldShowHud)
        {
            _shouldShowHud = shouldShowHud;

            // Remove any leftover AerospaceCompassBar object if already present on the canvas.
            if (canvasTransform != null)
            {
                var oldBar = canvasTransform.Find("AerospaceCompassBar");
                if (oldBar != null) Destroy(oldBar.gameObject);
            }

            CacheSceneTargets();
            BuildSkyBeacons();
        }

        private void CacheSceneTargets()
        {
            var cap = GameObject.Find("TimeCapsuleMonument");
            if (cap != null) _capsuleTransform = cap.transform;

            _crystals = FindObjectsOfType<CrystalScanTarget>();
        }

        private void BuildSkyBeacons()
        {
            var shader = Shader.Find("Sprites/Default");
            if (shader == null) return;

            for (int i = 0; i < _crystals.Length; i++)
            {
                if (_crystals[i] == null) continue;
                Color c = _crystals[i].yieldsWaterIce
                    ? new Color(0.22f, 0.85f, 1f, 0.42f)
                    : new Color(0.76f, 0.42f, 0.98f, 0.42f);
                CreateBeaconPillar(_crystals[i].transform, _crystals[i], c, 24f, shader);
            }

            if (_capsuleTransform != null)
            {
                CreateBeaconPillar(_capsuleTransform, null, new Color(0.98f, 0.78f, 0.22f, 0.36f), 20f, shader);
            }
        }

        private void CreateBeaconPillar(Transform target, CrystalScanTarget crystal, Color col, float height, Shader shader)
        {
            var go = new GameObject("SkyWaypointBeacon");
            go.transform.SetParent(target, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.positionCount = 2;
            lr.SetPosition(0, new Vector3(0f, 0.9f, 0f));
            lr.SetPosition(1, new Vector3(0f, height, 0f));
            lr.startWidth = 0.22f;
            lr.endWidth = 0.04f;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            var mat = new Material(shader);
            mat.color = col;
            lr.material = mat;
            lr.startColor = col;
            lr.endColor = new Color(col.r, col.g, col.b, 0.0f);

            _beacons.Add(new BeaconPillar
            {
                target = target,
                crystal = crystal,
                line = lr,
                baseColor = col
            });
        }

        private void Update()
        {
            bool visible = _shouldShowHud == null || _shouldShowHud();
            UpdateSkyBeacons(visible);
        }

        private void UpdateSkyBeacons(bool hudVisible)
        {
            float pulse = 0.65f + 0.35f * Mathf.Sin(Time.time * 2.8f);
            for (int i = 0; i < _beacons.Count; i++)
            {
                var b = _beacons[i];
                if (b.line == null) continue;
                bool active = hudVisible && (b.crystal == null || b.crystal.IsReady);
                if (b.line.enabled != active) b.line.enabled = active;
                if (active)
                {
                    Color sc = b.baseColor;
                    sc.a = b.baseColor.a * pulse;
                    b.line.startColor = sc;
                }
            }
        }
    }
}
