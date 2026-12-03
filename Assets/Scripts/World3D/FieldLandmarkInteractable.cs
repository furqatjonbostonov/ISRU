using UnityEngine;
using MarsOutpost.Core;

namespace MarsOutpost.World3D
{
    /// <summary>
    /// Interactive 3D Mars surface landmark outside the core modules (drills, meteorites,
    /// lakebed fossils, weather masts, quarries, supply crates) that kids can explore,
    /// scan with [E] or click, trigger visual animations, and earn science/resource rewards.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class FieldLandmarkInteractable : MonoBehaviour
    {
        public FieldLandmarkType landmarkType;
        public Transform interactionSpot;
        public Transform animatedSpinner;
        public Renderer beaconRenderer;
        public Renderer ringRenderer;

        [Header("Exploration Rewards")]
        public float rewardPower;
        public float rewardLife;
        public float rewardShield;
        public float rewardScience = 8f;
        public bool grantRegolithBlock;

        public bool IsScannedThisSol { get; private set; }
        private bool _highlighted;
        private float _scanPulseTimer;

        public Vector3 GetApproachPoint()
        {
            return interactionSpot != null ? interactionSpot.position : transform.position;
        }

        public void ResetForNewMission()
        {
            IsScannedThisSol = false;
            _scanPulseTimer = 0f;
            UpdateBeaconVisual();
        }

        public void ResetForNewSol()
        {
            // Landmarks re-energize on fresh Sols so kids can keep investigating weather/drills
            IsScannedThisSol = false;
            UpdateBeaconVisual();
        }

        public bool TryScan(out bool firstTimeNow)
        {
            firstTimeNow = !IsScannedThisSol;
            IsScannedThisSol = true;
            _scanPulseTimer = 2.4f;
            UpdateBeaconVisual();
            return firstTimeNow;
        }

        public void SetHighlighted(bool on)
        {
            _highlighted = on;
            if (ringRenderer != null && ringRenderer.material != null)
            {
                Color c = ringRenderer.material.color;
                c.a = on ? 0.65f : (IsScannedThisSol ? 0.10f : 0.28f);
                ringRenderer.material.color = c;
            }
        }

        private void Update()
        {
            if (animatedSpinner != null)
            {
                float speed = _scanPulseTimer > 0f ? 260f : 42f;
                animatedSpinner.Rotate(0f, speed * Time.deltaTime, 0f, Space.Self);
            }

            if (_scanPulseTimer > 0f)
                _scanPulseTimer = Mathf.Max(0f, _scanPulseTimer - Time.deltaTime);

            if (beaconRenderer != null && beaconRenderer.material != null)
            {
                float pulse = 0.65f + 0.35f * Mathf.Sin(Time.time * (_highlighted || _scanPulseTimer > 0f ? 6f : 2.4f));
                Color baseCol = IsScannedThisSol ? MarsPalette.LifeGreen : MarsPalette.AccentOrange;
                if (_scanPulseTimer > 0f) baseCol = MarsPalette.ShieldCyan;
                beaconRenderer.material.SetColor("_EmissionColor", baseCol * (pulse * (_scanPulseTimer > 0f ? 2.4f : 1.35f)));
            }
        }

        private void UpdateBeaconVisual()
        {
            if (ringRenderer != null && ringRenderer.material != null)
            {
                Color c = ringRenderer.material.color;
                c.a = _highlighted ? 0.65f : (IsScannedThisSol ? 0.10f : 0.28f);
                ringRenderer.material.color = c;
            }
        }
    }
}
