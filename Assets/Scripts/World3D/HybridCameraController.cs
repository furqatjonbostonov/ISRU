using UnityEngine;

namespace MarsOutpost.World3D
{
    /// <summary>
    /// Seamless hybrid camera:
    /// - Title Orbit & 4-Astronaut Showcase mode before mission start
    /// - 3rd-Person Astronaut Follow mode outdoors
    /// - Automatic First-Person Eye-View inside Mars pods & pressurized tunnels
    /// - Tactical Base Overview mode (Tab / HUD button)
    /// Right-click drag rotates, scroll wheel zooms.
    /// </summary>
    public class HybridCameraController : MonoBehaviour
    {
        public static bool IsOverviewStatic { get; private set; }
        public static bool IsFirstPersonStatic { get; private set; }

        public Transform astronautTarget;
        public Transform outpostCenter;
        public Transform heroShowcaseTarget;

        [Header("Orbit, Follow & First-Person Tuning")]
        public float yaw = 32f;
        public float followPitch = 25f;
        public float followDistance = 15.5f;
        public float firstPersonPitch = 4f;
        public float firstPersonEyeHeight = 2.75f;
        public float overviewPitch = 40f;
        public float overviewDistance = 62f;

        public bool IsOverviewMode { get; private set; }
        public bool IsDroneFpvMode { get; private set; }
        public bool IsRoverDriveMode { get; private set; }
        public bool IsTitleMode { get; set; } = true;
        public bool IsHeroPreviewMode { get; set; } = true;
        public bool IsCinematicOverride { get; private set; }
        public bool IsFirstPersonActive => !IsCinematicOverride && !IsTitleMode && !IsOverviewMode && !IsDroneFpvMode && !IsRoverDriveMode && astronautTarget != null && WalkablePodInterior.IsPlayerInsideAnyPod;

        private Transform _roverTarget;
        public void SetRoverTarget(Transform t) => _roverTarget = t;

        public void ToggleRoverDriveMode()
        {
            SetRoverDriveMode(!IsRoverDriveMode);
        }

        public void SetRoverDriveMode(bool enabled)
        {
            IsRoverDriveMode = enabled;
            if (enabled)
            {
                IsOverviewMode = false;
                IsOverviewStatic = false;
                IsDroneFpvMode = false;
            }
        }

        private float _currentPitch = 34f;
        private float _currentDistance = 26f;
        private Vector3 _smoothedPivot;
        private Vector3 _cinematicPos;
        private Vector3 _cinematicLookAt;
        private float _cinematicSmooth = 4.5f;
        private Transform _overrideFocus;
        private float _overrideTimer;
        private bool _wasFirstPerson;
        private Camera _cam;
        private AstronautController _astroCtrl;
        private float _shakeTimer;
        private float _shakeMag;
        private Transform _droneTarget;
        private bool _wasOverviewBeforeDrone;

        public void TriggerCameraShake(float intensity = 0.35f, float duration = 0.35f)
        {
            _shakeMag = Mathf.Max(_shakeMag, intensity);
            _shakeTimer = Mathf.Max(_shakeTimer, duration);
        }

        public void SetDroneTarget(Transform drone)
        {
            _droneTarget = drone;
        }

        public void ToggleDroneFpvMode()
        {
            SetDroneFpvMode(!IsDroneFpvMode);
        }

        public void SetDroneFpvMode(bool enable)
        {
            if (enable && _droneTarget == null) return;
            if (enable == IsDroneFpvMode) return;
            IsDroneFpvMode = enable;
            if (enable)
            {
                _wasOverviewBeforeDrone = IsOverviewMode;
                IsOverviewMode = false;
            }
            else
            {
                IsOverviewMode = _wasOverviewBeforeDrone;
            }
        }

        public void SetCinematicPose(Vector3 worldPos, Vector3 lookAtWorld, float smoothSpeed = 4.5f)
        {
            IsCinematicOverride = true;
            _cinematicPos = worldPos;
            _cinematicLookAt = lookAtWorld;
            _cinematicSmooth = Mathf.Max(0.5f, smoothSpeed);
        }

        public void ClearCinematicPose()
        {
            IsCinematicOverride = false;
        }

        private void Start()
        {
            _cam = GetComponent<Camera>();
            if (astronautTarget != null)
                _astroCtrl = astronautTarget.GetComponent<AstronautController>();
            // Start high in the Martian atmosphere overlooking Jezero Crater for smooth descent
            Vector3 startBase = outpostCenter != null ? outpostCenter.position : Vector3.zero;
            _smoothedPivot = startBase + Vector3.up * 26f;
            _currentPitch = 40f;
            _currentDistance = 88f;
        }

        private void OnDisable()
        {
            IsOverviewStatic = false;
            IsFirstPersonStatic = false;
            if (_astroCtrl != null)
                _astroCtrl.SetFirstPersonVisualHidden(false);
        }

        public void ToggleViewMode()
        {
            if (IsDroneFpvMode)
            {
                IsDroneFpvMode = false;
                IsOverviewMode = false;
                return;
            }
            IsOverviewMode = !IsOverviewMode;
        }

        public void SetOverviewMode(bool overview)
        {
            IsDroneFpvMode = false;
            IsOverviewMode = overview;
        }

        public void RotateFirstPersonYaw(float deltaDegrees)
        {
            yaw += deltaDegrees;
        }

        public void FocusBriefly(Transform target, float duration = 3.0f)
        {
            _overrideFocus = target;
            _overrideTimer = duration;
        }

        private void LateUpdate()
        {
            if (_astroCtrl == null && astronautTarget != null)
                _astroCtrl = astronautTarget.GetComponent<AstronautController>();

            IsOverviewStatic = IsOverviewMode;

            if (IsCinematicOverride)
            {
                IsFirstPersonStatic = false;
                _wasFirstPerson = false;
                if (_astroCtrl != null) _astroCtrl.SetFirstPersonVisualHidden(false);
                if (_cam != null) _cam.nearClipPlane = 0.25f;

                float minGroundY = MarsTerrainBuilder.SampleHeight(_cinematicPos.x, _cinematicPos.z) + 1.0f;
                Vector3 safePos = _cinematicPos;
                if (safePos.y < minGroundY) safePos.y = minGroundY;

                transform.position = Vector3.Lerp(transform.position, safePos, Time.deltaTime * _cinematicSmooth);
                Vector3 lookDir = (_cinematicLookAt - transform.position);
                if (lookDir.sqrMagnitude > 0.01f)
                {
                    Quaternion targetRot = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * _cinematicSmooth);
                }
                return;
            }

            if (IsTitleMode)
            {
                IsFirstPersonStatic = false;
                _wasFirstPerson = false;
                if (_astroCtrl != null) _astroCtrl.SetFirstPersonVisualHidden(false);
                if (_cam != null) _cam.nearClipPlane = 0.30f;

                float swoopLerp = Time.time < 9.8f ? 0.95f : 5f;
                if (IsHeroPreviewMode && heroShowcaseTarget != null)
                {
                    float stageLookYaw = heroShowcaseTarget.eulerAngles.y + 180f;
                    float swayYaw = stageLookYaw + Mathf.Sin(Time.time * 0.42f) * 7.5f;
                    yaw = Mathf.LerpAngle(yaw, swayYaw, Time.deltaTime * (Time.time < 9.8f ? 1.4f : 4f));

                    Vector3 camRight = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
                    Vector3 showcasePivot = heroShowcaseTarget.position + Vector3.up * 2.05f - camRight * 4.35f;
                    _smoothedPivot = Vector3.Lerp(_smoothedPivot, showcasePivot, Time.deltaTime * swoopLerp);
                    _currentPitch = Mathf.Lerp(_currentPitch, 11.5f, Time.deltaTime * swoopLerp);
                    _currentDistance = Mathf.Lerp(_currentDistance, 12.2f, Time.deltaTime * swoopLerp);
                }
                else if (IsHeroPreviewMode && astronautTarget != null)
                {
                    yaw += Time.deltaTime * 11f;
                    Vector3 astroPivot = astronautTarget.position + Vector3.up * 2.1f;
                    _smoothedPivot = Vector3.Lerp(_smoothedPivot, astroPivot, Time.deltaTime * swoopLerp);
                    _currentPitch = Mathf.Lerp(_currentPitch, 14f, Time.deltaTime * swoopLerp);
                    _currentDistance = Mathf.Lerp(_currentDistance, 9.5f, Time.deltaTime * swoopLerp);
                }
                else
                {
                    yaw += Time.deltaTime * 8f;
                    Vector3 center = outpostCenter != null ? outpostCenter.position + Vector3.up * 2.8f : Vector3.zero;
                    _smoothedPivot = Vector3.Lerp(_smoothedPivot, center, Time.deltaTime * 4f);
                    _currentPitch = Mathf.Lerp(_currentPitch, 25f, Time.deltaTime * 4f);
                    _currentDistance = Mathf.Lerp(_currentDistance, 52f, Time.deltaTime * 4f);
                }
                ApplyTransform(false);
                return;
            }

            if (Input.GetKeyDown(KeyCode.Tab))
                ToggleViewMode();

            bool fpNow = IsFirstPersonActive && (_overrideTimer <= 0f || _overrideFocus == null);
            IsFirstPersonStatic = fpNow;

            if (fpNow && !_wasFirstPerson && astronautTarget != null)
            {
                // Entering First-Person Eye-View: face cleanly into the room direction
                yaw = astronautTarget.eulerAngles.y;
                firstPersonPitch = 4f;
            }
            _wasFirstPerson = fpNow;

            // Right/Middle mouse drag rotates cleanly in any mode
            if (Input.GetMouseButton(1) || Input.GetMouseButton(2))
            {
                yaw += Input.GetAxis("Mouse X") * 4.2f;
                if (IsOverviewMode)
                    overviewPitch = Mathf.Clamp(overviewPitch - Input.GetAxis("Mouse Y") * 3.0f, 20f, 70f);
                else if (fpNow)
                    firstPersonPitch = Mathf.Clamp(firstPersonPitch - Input.GetAxis("Mouse Y") * 3.0f, -62f, 68f);
                else
                    followPitch = Mathf.Clamp(followPitch - Input.GetAxis("Mouse Y") * 3.0f, 12f, 58f);
            }

            float scroll = Input.GetAxis("Mouse ScrollWheel");
            if (Mathf.Abs(scroll) > 0.001f && !fpNow)
            {
                if (IsOverviewMode)
                    overviewDistance = Mathf.Clamp(overviewDistance - scroll * 24f, 28f, 98f);
                else
                    followDistance = Mathf.Clamp(followDistance - scroll * 11f, 8.5f, 34f);
            }

            Vector3 desiredPivot;
            float targetPitch;
            float targetDist;

            if (_overrideTimer > 0f && _overrideFocus != null)
            {
                _overrideTimer -= Time.deltaTime;
                if (_overrideFocus.position.y > 40f)
                {
                    // Sky target (Earth Pale Blue Dot / Phobos): stand on Mars surface and gaze upward at the sky body!
                    Vector3 basePivot = (astronautTarget != null ? astronautTarget.position : Vector3.zero) + Vector3.up * 2.2f;
                    Vector3 toSky = (_overrideFocus.position - basePivot).normalized;
                    desiredPivot = basePivot + toSky * 18f;
                    yaw = Mathf.LerpAngle(yaw, Mathf.Atan2(toSky.x, toSky.z) * Mathf.Rad2Deg, Time.deltaTime * 4f);
                    targetPitch = -18f;
                    targetDist = 24f;
                }
                else
                {
                    desiredPivot = _overrideFocus.position + Vector3.up * 2.4f;
                    targetPitch = 28f;
                    targetDist = 17f;
                }
            }
            else if (IsDroneFpvMode && _droneTarget != null)
            {
                desiredPivot = _droneTarget.position;
                targetPitch = 30f;
                targetDist = 9.5f;
            }
            else if (IsRoverDriveMode && _roverTarget != null)
            {
                desiredPivot = _roverTarget.position + Vector3.up * 1.25f;
                targetPitch = 20f;
                targetDist = 12.0f;
                float desiredYaw = _roverTarget.eulerAngles.y;
                if (!Input.GetMouseButton(0) && !Input.GetMouseButton(1))
                {
                    yaw = Mathf.LerpAngle(yaw, desiredYaw, Time.deltaTime * 2.8f);
                }
            }
            else if (IsOverviewMode || astronautTarget == null)
            {
                desiredPivot = outpostCenter != null ? outpostCenter.position + Vector3.up * 2.2f : Vector3.zero;
                targetPitch = overviewPitch;
                targetDist = overviewDistance;
            }
            else if (fpNow)
            {
                desiredPivot = astronautTarget.position + Vector3.up * firstPersonEyeHeight;
                targetPitch = firstPersonPitch;
                targetDist = 0f;
            }
            else
            {
                desiredPivot = astronautTarget.position + Vector3.up * 2.4f;
                targetPitch = followPitch;
                targetDist = followDistance;
            }

            float pivotLerp = fpNow ? 15f : 7.5f;
            float zoomLerp = fpNow ? 11f : 7.5f;
            _smoothedPivot = Vector3.Lerp(_smoothedPivot, desiredPivot, Time.deltaTime * pivotLerp);
            _currentPitch = Mathf.Lerp(_currentPitch, targetPitch, Time.deltaTime * 8.5f);
            _currentDistance = Mathf.Lerp(_currentDistance, targetDist, Time.deltaTime * zoomLerp);

            if (fpNow && _currentDistance < 0.06f)
                _currentDistance = 0f;

            // Hide own astronaut mesh & helmet only when camera has zoomed right into eye position
            if (_astroCtrl != null)
            {
                bool hideSelf = fpNow && _currentDistance < 2.2f;
                _astroCtrl.SetFirstPersonVisualHidden(hideSelf);
            }

            if (_cam != null)
                _cam.nearClipPlane = (fpNow && _currentDistance < 1.5f) ? 0.16f : 0.30f;

            ApplyTransform(fpNow && _currentDistance <= 0.15f);
        }

        private void ApplyTransform(bool pureEyeView)
        {
            Vector3 shakeOffset = Vector3.zero;
            if (_shakeTimer > 0f)
            {
                _shakeTimer -= Time.deltaTime;
                shakeOffset = UnityEngine.Random.insideUnitSphere * _shakeMag * Mathf.Clamp01(_shakeTimer * 3f);
            }
            else
            {
                _shakeMag = 0f;
            }

            Quaternion rot = Quaternion.Euler(_currentPitch, yaw, 0f);
            if (pureEyeView)
            {
                transform.position = _smoothedPivot + shakeOffset;
                transform.rotation = rot;
                return;
            }

            Vector3 desiredPos = _smoothedPivot - rot * Vector3.forward * _currentDistance + shakeOffset;

            // Never clip below Martian terrain
            float minGroundY = MarsTerrainBuilder.SampleHeight(desiredPos.x, desiredPos.z) + 1.2f;
            if (desiredPos.y < minGroundY) desiredPos.y = minGroundY;

            transform.position = desiredPos;
            transform.LookAt(_smoothedPivot + shakeOffset * 0.4f);
        }
    }
}
