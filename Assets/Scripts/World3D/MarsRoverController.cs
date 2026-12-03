using UnityEngine;
using MarsOutpost.Core;

namespace MarsOutpost.World3D
{
    /// <summary>
    /// Autonomous Mars Rover that visibly drives across Jezero terrain to execute
    /// player-assigned tasks: Clean Solar Panels, Mine Water-Ice, or Haul Regolith.
    /// </summary>
    public class MarsRoverController : MonoBehaviour
    {
        [Header("Waypoints")]
        public Vector3 basePatrolCenter = new Vector3(-10f, 0f, -12f);
        public Vector3 solarTarget = new Vector3(32f, 0f, 16f);
        public Vector3 iceCraterTarget = new Vector3(-48f, 0f, 34f);
        public Vector3 regolithCraterTarget = new Vector3(48f, 0f, -30f);
        public Vector3 shieldDropTarget = new Vector3(-24f, 0f, 12f);

        [Header("Motion & FX")]
        public float driveSpeed = 6.8f;
        public float turnSpeed = 5f;
        public LineRenderer workBeam;
        public ParticleSystem wheelDust;

        [Header("Collision")]
        public float collisionRadius = 1.55f;
        public float probeHeight = 1.35f;

        public bool ManualDriveEnabled { get; private set; }
        public System.Action<CrystalScanTarget, FieldLandmarkInteractable> OnManualDrillTriggered;
        private Light _roverHeadlight;
        private float _drillFxTimer;
        private readonly Collider[] _overlapBuffer = new Collider[48];
        private WalkablePodInterior[] _podInteriors;

        private void Start()
        {
            _podInteriors = FindObjectsOfType<WalkablePodInterior>();
        }

        public void SetManualDrive(bool enabled)
        {
            ManualDriveEnabled = enabled;
            if (workBeam != null) workBeam.enabled = false;
            EnsureHeadlight();
            if (_roverHeadlight != null) _roverHeadlight.enabled = enabled;
        }

        private void EnsureHeadlight()
        {
            if (_roverHeadlight != null) return;
            var go = new GameObject("RoverHeadlight");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 1.35f, 1.25f);
            go.transform.localRotation = Quaternion.Euler(14f, 0f, 0f);
            _roverHeadlight = go.AddComponent<Light>();
            _roverHeadlight.type = LightType.Spot;
            _roverHeadlight.color = new Color(0.85f, 0.94f, 1f);
            _roverHeadlight.intensity = 4.2f;
            _roverHeadlight.range = 28f;
            _roverHeadlight.spotAngle = 62f;
            _roverHeadlight.enabled = false;
        }

        public RoverTaskType CurrentTask { get; private set; } = RoverTaskType.IdlePatrol;

        private float _patrolAngle;
        private bool _returningFromDig;
        private float _workTimer;
        private Vector3 _beamTarget;

        public void SetTask(RoverTaskType task)
        {
            CurrentTask = task;
            _returningFromDig = false;
            _workTimer = 0f;
            if (workBeam != null) workBeam.enabled = false;
        }

        private void UpdateManualDrive()
        {
            float dt = Time.deltaTime;
            Vector2 touchMove = TouchControlBridge.MoveAxis;
            float throttle = Mathf.Clamp(Input.GetAxisRaw("Vertical") + touchMove.y, -1f, 1f);
            float steer = Mathf.Clamp(Input.GetAxisRaw("Horizontal") + touchMove.x, -1f, 1f);

            if (Mathf.Abs(steer) > 0.05f)
            {
                transform.Rotate(0f, steer * 115f * dt, 0f, Space.World);
            }

            bool isMoving = Mathf.Abs(throttle) > 0.05f;
            if (isMoving)
            {
                float speed = throttle >= 0f ? 11.5f : 6.5f;
                Vector3 fwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
                if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
                Vector3 desiredMove = fwd * (throttle * speed * dt);
                transform.position = MoveRoverWithCollision(transform.position, desiredMove, 0f);
            }
            else
            {
                transform.position = MoveRoverWithCollision(transform.position, Vector3.zero, 0f);
            }

            AlignToTerrainNormal(transform.position.x, transform.position.z);

            if (wheelDust != null)
            {
                var em = wheelDust.emission;
                em.enabled = isMoving || Mathf.Abs(steer) > 0.1f;
            }

            if (_drillFxTimer > 0f)
            {
                _drillFxTimer -= dt;
                if (_drillFxTimer <= 0f && workBeam != null)
                    workBeam.enabled = false;
            }

            if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Space) || TouchControlBridge.ConsumeAction() || TouchControlBridge.ConsumeJump())
            {
                TriggerManualDrill();
            }
        }

        private void TriggerManualDrill()
        {
            CrystalScanTarget bestCrystal = null;
            float bestCrysDist = 11f;
            var crystals = FindObjectsOfType<CrystalScanTarget>();
            for (int i = 0; i < crystals.Length; i++)
            {
                if (crystals[i] == null || !crystals[i].IsReady) continue;
                float d = Vector3.Distance(transform.position, crystals[i].transform.position);
                if (d < bestCrysDist)
                {
                    bestCrysDist = d;
                    bestCrystal = crystals[i];
                }
            }

            FieldLandmarkInteractable bestLandmark = null;
            float bestLmDist = 11f;
            if (bestCrystal == null)
            {
                var landmarks = FindObjectsOfType<FieldLandmarkInteractable>();
                for (int i = 0; i < landmarks.Length; i++)
                {
                    if (landmarks[i] == null) continue;
                    float d = Vector3.Distance(transform.position, landmarks[i].transform.position);
                    if (d < bestLmDist)
                    {
                        bestLmDist = d;
                        bestLandmark = landmarks[i];
                    }
                }
            }

            Vector3 beamEnd = bestCrystal != null
                ? bestCrystal.transform.position + Vector3.up * 0.4f
                : (bestLandmark != null
                    ? bestLandmark.transform.position + Vector3.up * 0.6f
                    : transform.position + transform.forward * 2.4f + Vector3.down * 0.15f);

            if (workBeam != null)
            {
                workBeam.enabled = true;
                workBeam.SetPosition(0, transform.position + Vector3.up * 1.15f + transform.forward * 0.6f);
                workBeam.SetPosition(1, beamEnd);
                _drillFxTimer = 0.55f;
            }

            OnManualDrillTriggered?.Invoke(bestCrystal, bestLandmark);
        }

        private void Update()
        {
            if (ManualDriveEnabled)
            {
                UpdateManualDrive();
                return;
            }

            Vector3 target = GetCurrentTarget();
            Vector3 flatDelta = target - transform.position;
            flatDelta.y = 0f;
            float dist = flatDelta.magnitude;

            if (dist > 1.8f)
            {
                if (workBeam != null) workBeam.enabled = false;

                Vector3 dir = flatDelta.normalized;
                Vector3 rayOrigin = transform.position + Vector3.up * probeHeight;
                if (Physics.SphereCast(rayOrigin, collisionRadius * 0.9f, dir, out RaycastHit obsHit, 4.4f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (!IsIgnoredCollider(obsHit.collider))
                    {
                        Vector3 n = new Vector3(obsHit.normal.x, 0f, obsHit.normal.z);
                        if (n.sqrMagnitude > 0.001f)
                        {
                            n.Normalize();
                            Vector3 tA = new Vector3(-n.z, 0f, n.x);
                            Vector3 tB = -tA;
                            Vector3 tangent = Vector3.Dot(tA, dir) >= Vector3.Dot(tB, dir) ? tA : tB;
                            dir = (tangent + n * 0.45f).normalized;
                        }
                    }
                }

                Quaternion look = Quaternion.LookRotation(dir, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, look, Time.deltaTime * turnSpeed);

                Vector3 nextPos = MoveRoverWithCollision(transform.position, dir * (driveSpeed * Time.deltaTime), 0.08f);
                transform.position = nextPos;

                AlignToTerrainNormal(nextPos.x, nextPos.z);

                if (wheelDust != null && !wheelDust.isPlaying) wheelDust.Play();
            }
            else
            {
                if (wheelDust != null && wheelDust.isPlaying)
                    wheelDust.Stop(false, ParticleSystemStopBehavior.StopEmitting);

                HandleWorkAtDestination();
            }
        }

        private Vector3 GetCurrentTarget()
        {
            switch (CurrentTask)
            {
                case RoverTaskType.CleanSolar:
                    return solarTarget;

                case RoverTaskType.MineWaterIce:
                    return _returningFromDig ? basePatrolCenter : iceCraterTarget;

                case RoverTaskType.HaulRegolith:
                    return _returningFromDig ? shieldDropTarget : regolithCraterTarget;

                default:
                    _patrolAngle += Time.deltaTime * 0.25f;
                    return basePatrolCenter + new Vector3(Mathf.Cos(_patrolAngle) * 10f, 0f, Mathf.Sin(_patrolAngle) * 8f);
            }
        }

        private void HandleWorkAtDestination()
        {
            if (CurrentTask == RoverTaskType.IdlePatrol) return;

            _workTimer += Time.deltaTime;
            _beamTarget = CurrentTask == RoverTaskType.CleanSolar
                ? solarTarget + Vector3.up * 1.6f
                : (_returningFromDig ? shieldDropTarget + Vector3.up * 0.8f : transform.position + transform.forward * 2.2f);

            if (workBeam != null)
            {
                workBeam.enabled = true;
                workBeam.SetPosition(0, transform.position + Vector3.up * 0.9f);
                workBeam.SetPosition(1, _beamTarget);
            }

            if (_workTimer >= 2.4f)
            {
                _workTimer = 0f;
                if (CurrentTask == RoverTaskType.MineWaterIce || CurrentTask == RoverTaskType.HaulRegolith)
                    _returningFromDig = !_returningFromDig;
            }
        }

        private Vector3 MoveRoverWithCollision(Vector3 startPos, Vector3 desiredMove, float groundOffset)
        {
            Vector3 nextPos = startPos;
            Vector3 remaining = new Vector3(desiredMove.x, 0f, desiredMove.z);

            // Swept sphere-cast slide passes against walls, rocks, modules, and doors
            for (int step = 0; step < 2 && remaining.sqrMagnitude > 0.000001f; step++)
            {
                float dist = remaining.magnitude;
                Vector3 dir = remaining / dist;
                Vector3 origin = new Vector3(nextPos.x, MarsTerrainBuilder.SampleHeight(nextPos.x, nextPos.z) + probeHeight, nextPos.z);

                RaycastHit[] hits = Physics.SphereCastAll(origin, collisionRadius, dir, dist + 0.05f, ~0, QueryTriggerInteraction.Ignore);
                float bestDist = float.MaxValue;
                RaycastHit bestHit = default;
                bool found = false;

                for (int i = 0; i < hits.Length; i++)
                {
                    RaycastHit h = hits[i];
                    if (IsIgnoredCollider(h.collider)) continue;
                    // Skip flat ramps/slopes pointing mostly upward
                    if (h.normal.y > 0.72f) continue;

                    Vector3 flatN = new Vector3(h.normal.x, 0f, h.normal.z);
                    if (flatN.sqrMagnitude < 0.001f) continue;

                    if (h.distance < bestDist)
                    {
                        bestDist = h.distance;
                        bestHit = h;
                        found = true;
                    }
                }

                if (!found)
                {
                    nextPos += remaining;
                    remaining = Vector3.zero;
                }
                else
                {
                    float safeTravel = Mathf.Max(0f, bestHit.distance - 0.04f);
                    nextPos += dir * safeTravel;

                    Vector3 flatNormal = new Vector3(bestHit.normal.x, 0f, bestHit.normal.z).normalized;
                    float leftover = Mathf.Max(0f, dist - safeTravel);
                    remaining = Vector3.ProjectOnPlane(dir * leftover, flatNormal);
                    remaining.y = 0f;
                }
            }

            // Iterative depenetration so corners and rotating turns never push inside colliders
            for (int iter = 0; iter < 2; iter++)
            {
                Vector3 probe = new Vector3(nextPos.x, MarsTerrainBuilder.SampleHeight(nextPos.x, nextPos.z) + probeHeight, nextPos.z);
                int count = Physics.OverlapSphereNonAlloc(probe, collisionRadius, _overlapBuffer, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++)
                {
                    Collider col = _overlapBuffer[i];
                    if (IsIgnoredCollider(col)) continue;
                    if (col is MeshCollider mc && !mc.convex) continue;

                    Vector3 closest = col.ClosestPoint(probe);
                    if (Mathf.Abs(closest.y - probe.y) > collisionRadius * 0.9f) continue;

                    Vector3 diff = probe - closest;
                    diff.y = 0f;
                    float sqrLen = diff.sqrMagnitude;

                    if (sqrLen < 0.0001f)
                    {
                        // Center ended up inside a solid collider; push back toward startPos or bounds center
                        Vector3 away = new Vector3(startPos.x - nextPos.x, 0f, startPos.z - nextPos.z);
                        if (away.sqrMagnitude < 0.0001f)
                        {
                            Vector3 c = col.bounds.center;
                            away = new Vector3(nextPos.x - c.x, 0f, nextPos.z - c.z);
                        }
                        if (away.sqrMagnitude > 0.0001f)
                        {
                            nextPos += away.normalized * 0.25f;
                            probe = new Vector3(nextPos.x, MarsTerrainBuilder.SampleHeight(nextPos.x, nextPos.z) + probeHeight, nextPos.z);
                        }
                    }
                    else if (sqrLen < collisionRadius * collisionRadius)
                    {
                        float len = Mathf.Sqrt(sqrLen);
                        nextPos += (diff / len) * (collisionRadius - len + 0.01f);
                        probe = new Vector3(nextPos.x, MarsTerrainBuilder.SampleHeight(nextPos.x, nextPos.z) + probeHeight, nextPos.z);
                    }
                }

                PushOutOfBaseInteriors(ref nextPos);
            }

            Vector2 flat = new Vector2(nextPos.x, nextPos.z);
            if (flat.magnitude > 92f)
            {
                flat = flat.normalized * 92f;
                nextPos.x = flat.x;
                nextPos.z = flat.y;
            }

            nextPos.y = MarsTerrainBuilder.SampleHeight(nextPos.x, nextPos.z) + groundOffset;
            return nextPos;
        }

        private void PushOutOfBaseInteriors(ref Vector3 pos)
        {
            if (_podInteriors == null || _podInteriors.Length == 0)
                _podInteriors = FindObjectsOfType<WalkablePodInterior>();
            if (_podInteriors == null) return;

            for (int i = 0; i < _podInteriors.Length; i++)
            {
                var pod = _podInteriors[i];
                if (pod == null || !pod.isActiveAndEnabled) continue;

                if (pod.isTunnelZone)
                {
                    Vector3 local = pod.transform.InverseTransformPoint(pos);
                    if (Mathf.Abs(local.y) > 4.5f) continue;

                    float halfX = pod.tunnelHalfExtents.x + collisionRadius * 0.85f;
                    float halfZ = pod.tunnelHalfExtents.y + collisionRadius * 0.5f;
                    if (Mathf.Abs(local.x) < halfX && Mathf.Abs(local.z) < halfZ)
                    {
                        float penX = halfX - Mathf.Abs(local.x);
                        float penZ = halfZ - Mathf.Abs(local.z);
                        if (penX <= penZ)
                            local.x = (local.x >= 0f ? 1f : -1f) * halfX;
                        else
                            local.z = (local.z >= 0f ? 1f : -1f) * halfZ;

                        Vector3 world = pod.transform.TransformPoint(local);
                        pos.x = world.x;
                        pos.z = world.z;
                    }
                }
                else
                {
                    if (Mathf.Abs(pos.y - pod.transform.position.y) > 4.5f) continue;

                    Vector2 p = new Vector2(pos.x, pos.z);
                    Vector2 c = new Vector2(pod.transform.position.x, pod.transform.position.z);
                    Vector2 delta = p - c;
                    float minR = pod.innerRevealRadius + collisionRadius * 0.8f;
                    float d = delta.magnitude;
                    if (d < minR)
                    {
                        Vector2 dir = d > 0.001f ? delta / d : Vector2.right;
                        Vector2 outPos = c + dir * minR;
                        pos.x = outPos.x;
                        pos.z = outPos.y;
                    }
                }
            }
        }

        private bool IsIgnoredCollider(Collider col)
        {
            if (col == null || !col.enabled || col.isTrigger) return true;
            if (col.transform.IsChildOf(transform)) return true;
            if (col is TerrainCollider) return true;

            string n = col.name;
            if (n.IndexOf("Terrain", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Floor", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Deck", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Ground", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Stairs", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.StartsWith("platform", System.StringComparison.OrdinalIgnoreCase))
                return true;

            return false;
        }

        private void AlignToTerrainNormal(float x, float z)
        {
            float eps = 0.6f;
            float hL = MarsTerrainBuilder.SampleHeight(x - eps, z);
            float hR = MarsTerrainBuilder.SampleHeight(x + eps, z);
            float hD = MarsTerrainBuilder.SampleHeight(x, z - eps);
            float hU = MarsTerrainBuilder.SampleHeight(x, z + eps);

            Vector3 normal = new Vector3(hL - hR, 2f * eps, hD - hU).normalized;
            Quaternion tilt = Quaternion.FromToRotation(transform.up, normal) * transform.rotation;
            transform.rotation = Quaternion.Slerp(transform.rotation, tilt, Time.deltaTime * 6f);
        }
    }
}
