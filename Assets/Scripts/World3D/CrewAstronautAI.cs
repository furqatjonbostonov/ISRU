using System.Collections.Generic;
using UnityEngine;

namespace MarsOutpost.World3D
{
    /// <summary>
    /// Autonomous Mars crewmate controller: uses physical CharacterController movement,
    /// avoids walls/props/closed doors, keeps personal space from player & other crewmates,
    /// hugs terrain height, and plays Walk/Run/Idle/Wave animations.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class CrewAstronautAI : MonoBehaviour
    {
        public Vector3[] waypoints;
        public float walkSpeed = 2.65f;
        public float jogSpeed = 4.4f;
        public float turnSpeed = 8.5f;
        public float pauseMin = 2.0f;
        public float pauseMax = 4.2f;
        public Animator animator;
        public Transform playerTarget;

        private static readonly List<CrewAstronautAI> ActiveCrew = new List<CrewAstronautAI>();

        private CharacterController _cc;
        private int _wpIndex;
        private float _pauseTimer;
        private float _animSpeed;
        private float _waveCooldown;
        private bool _jogThisLeg;
        private bool _wavedAtPlayer;
        private float _verticalVel;
        private float _stuckTimer;
        private Vector3 _lastProgressPos;

        private static readonly int HashSpeed = Animator.StringToHash("Speed");
        private static readonly int HashGrounded = Animator.StringToHash("IsGrounded");
        private static readonly int HashWave = Animator.StringToHash("Wave");

        private void OnEnable()
        {
            if (!ActiveCrew.Contains(this)) ActiveCrew.Add(this);
        }

        private void OnDisable()
        {
            ActiveCrew.Remove(this);
        }

        private void Awake()
        {
            _cc = GetComponent<CharacterController>();
            if (_cc == null) _cc = gameObject.AddComponent<CharacterController>();
            _cc.center = new Vector3(0f, 1.60f, 0f);
            _cc.radius = 0.62f;
            _cc.height = 3.20f;
            _cc.stepOffset = 0.45f;
            _cc.slopeLimit = 45f;
            _cc.skinWidth = 0.06f;

            if (animator == null) animator = GetComponentInChildren<Animator>();
            _pauseTimer = Random.Range(0.4f, 2.2f);
            _lastProgressPos = transform.position;
        }

        private void Update()
        {
            ApplyGravityTick();

            if (waypoints == null || waypoints.Length == 0)
            {
                EnforcePersonalSpace();
                SetAnimatorSpeed(0f);
                return;
            }

            if (_waveCooldown > 0f) _waveCooldown -= Time.deltaTime;

            // Friendly wave if player walks close
            if (playerTarget != null)
            {
                float playerDist = Vector3.Distance(Flatten(transform.position), Flatten(playerTarget.position));
                if (playerDist < 5.0f && !_wavedAtPlayer && _waveCooldown <= 0f)
                {
                    _wavedAtPlayer = true;
                    _waveCooldown = 8f;
                    _pauseTimer = Mathf.Max(_pauseTimer, 1.6f);
                    if (animator != null) animator.SetTrigger(HashWave);
                }
                else if (playerDist > 7.2f)
                {
                    _wavedAtPlayer = false;
                }
            }

            if (_pauseTimer > 0f)
            {
                _pauseTimer -= Time.deltaTime;
                EnforcePersonalSpace();
                SetAnimatorSpeed(0f);

                if (playerTarget != null && Vector3.Distance(Flatten(transform.position), Flatten(playerTarget.position)) < 5.5f)
                    FaceToward(playerTarget.position);

                return;
            }

            Vector3 target = waypoints[_wpIndex];
            Vector3 toTarget = Flatten(target) - Flatten(transform.position);
            float dist = toTarget.magnitude;

            if (dist <= 1.05f)
            {
                AdvanceWaypoint();
                return;
            }

            Vector3 dir = toTarget.normalized;
            dir = SteerAroundObstaclesAndPeople(dir);

            float spd = _jogThisLeg ? jogSpeed : walkSpeed;
            Vector3 moveVec = dir * spd + new Vector3(0f, _verticalVel, 0f);
            _cc.Move(moveVec * Time.deltaTime);

            EnforcePersonalSpace();
            ClampToTerrainFloor();

            // Anti-stuck check: if blocked by a closed airlock or tight wall, move on to next patrol node cleanly
            if (Vector3.Distance(Flatten(transform.position), Flatten(_lastProgressPos)) > 0.40f)
            {
                _lastProgressPos = transform.position;
                _stuckTimer = 0f;
            }
            else
            {
                _stuckTimer += Time.deltaTime;
                if (_stuckTimer > 1.15f)
                {
                    _stuckTimer = 0f;
                    AdvanceWaypoint();
                    return;
                }
            }

            FaceToward(transform.position + dir * 2f);
            SetAnimatorSpeed(_jogThisLeg ? 0.92f : 0.42f);
        }

        private void AdvanceWaypoint()
        {
            _wpIndex = (_wpIndex + 1) % waypoints.Length;
            _pauseTimer = Random.Range(pauseMin, pauseMax);
            _jogThisLeg = Random.value < 0.30f;
            _lastProgressPos = transform.position;
            _stuckTimer = 0f;

            if (Random.value < 0.35f && _waveCooldown <= 0f && animator != null)
            {
                animator.SetTrigger(HashWave);
                _waveCooldown = 6f;
            }
            SetAnimatorSpeed(0f);
        }

        private void ApplyGravityTick()
        {
            if (_cc.isGrounded && _verticalVel < 0f)
                _verticalVel = -1.6f;
            else
                _verticalVel -= 9.5f * Time.deltaTime;
        }

        private void ClampToTerrainFloor()
        {
            float floorY = MarsTerrainBuilder.SampleHeight(transform.position.x, transform.position.z);
            if (transform.position.y < floorY - 0.15f)
            {
                _cc.enabled = false;
                transform.position = new Vector3(transform.position.x, floorY + 0.05f, transform.position.z);
                _cc.enabled = true;
            }
        }

        private Vector3 SteerAroundObstaclesAndPeople(Vector3 desiredDir)
        {
            Vector3 steer = desiredDir;

            // 1. Keep clean personal space from the player astronaut
            if (playerTarget != null)
            {
                Vector3 away = Flatten(transform.position) - Flatten(playerTarget.position);
                float pDist = away.magnitude;
                if (pDist > 0.001f && pDist < 2.65f)
                {
                    float weight = Mathf.InverseLerp(2.65f, 1.15f, pDist) * 2.2f;
                    steer += away.normalized * weight;
                }
            }

            // 2. Keep clean personal space from all other crewmates
            for (int i = 0; i < ActiveCrew.Count; i++)
            {
                var other = ActiveCrew[i];
                if (other == null || other == this) continue;
                Vector3 away = Flatten(transform.position) - Flatten(other.transform.position);
                float cDist = away.magnitude;
                if (cDist > 0.001f && cDist < 2.35f)
                {
                    float weight = Mathf.InverseLerp(2.35f, 1.0f, cDist) * 2.0f;
                    steer += away.normalized * weight;
                }
            }

            Vector3 flatSteer = Flatten(steer);
            Vector3 checkDir = flatSteer.sqrMagnitude > 0.001f ? flatSteer.normalized : desiredDir;

            // 3. Forward SphereCast wall/prop detection so NPCs smoothly walk around buildings/rocks
            Vector3 chestOrigin = transform.position + Vector3.up * 1.45f;
            if (Physics.SphereCast(chestOrigin, 0.56f, checkDir, out RaycastHit hit, 2.5f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider != null && !hit.collider.transform.IsChildOf(transform))
                {
                    Vector3 n = Flatten(hit.normal);
                    if (n.sqrMagnitude > 0.001f)
                    {
                        n.Normalize();
                        Vector3 tangentA = new Vector3(-n.z, 0f, n.x);
                        Vector3 tangentB = -tangentA;
                        Vector3 chosenTangent = Vector3.Dot(tangentA, desiredDir) >= Vector3.Dot(tangentB, desiredDir)
                            ? tangentA
                            : tangentB;
                        steer = Vector3.Lerp(checkDir, chosenTangent + n * 0.35f, 0.85f);
                    }
                }
            }

            steer.y = 0f;
            return steer.sqrMagnitude > 0.001f ? steer.normalized : desiredDir;
        }

        private void EnforcePersonalSpace()
        {
            const float minPersonSep = 1.42f;
            Vector3 push = Vector3.zero;

            if (playerTarget != null)
            {
                Vector3 away = Flatten(transform.position) - Flatten(playerTarget.position);
                float d = away.magnitude;
                if (d < minPersonSep)
                {
                    Vector3 dir = d > 0.001f ? away / d : transform.right;
                    push += dir * ((minPersonSep - d) * 0.65f);
                }
            }

            for (int i = 0; i < ActiveCrew.Count; i++)
            {
                var other = ActiveCrew[i];
                if (other == null || other == this) continue;
                Vector3 away = Flatten(transform.position) - Flatten(other.transform.position);
                float d = away.magnitude;
                if (d < minPersonSep)
                {
                    Vector3 dir = d > 0.001f ? away / d : (i % 2 == 0 ? Vector3.right : Vector3.forward);
                    push += dir * ((minPersonSep - d) * 0.50f);
                }
            }

            if (push.sqrMagnitude > 0.0001f)
                _cc.Move(push);
        }

        private void FaceToward(Vector3 worldPos)
        {
            Vector3 look = Flatten(worldPos) - Flatten(transform.position);
            if (look.sqrMagnitude < 0.001f) return;
            Quaternion targetRot = Quaternion.LookRotation(look.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * turnSpeed);
        }

        private void SetAnimatorSpeed(float target)
        {
            if (animator == null) return;
            _animSpeed = Mathf.Lerp(_animSpeed, target, Time.deltaTime * 8f);
            animator.SetFloat(HashSpeed, _animSpeed);
            animator.SetBool(HashGrounded, true);
        }

        public void RespondToPlayerWave()
        {
            if (_waveCooldown > 0.5f) return;
            _waveCooldown = 4f;
            _pauseTimer = Mathf.Max(_pauseTimer, 1.8f);
            if (playerTarget != null) FaceToward(playerTarget.position);
            if (animator != null) animator.SetTrigger(HashWave);
        }

        private static Vector3 Flatten(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
