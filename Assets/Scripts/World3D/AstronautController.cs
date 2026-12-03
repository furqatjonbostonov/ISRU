using System;
using UnityEngine;
using UnityEngine.EventSystems;
using MarsOutpost.Core;
using MarsOutpost.Gameplay;

namespace MarsOutpost.World3D
{
    /// <summary>
    /// Hybrid kid-friendly Astronaut controller:
    /// - WASD / Arrow Keys + Space (Mars 0.38g low-gravity jump!)
    /// - Left-click ground to walk there, or left-click any 3D outpost module to walk up and inspect it!
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class AstronautController : MonoBehaviour
    {
        [Header("Movement (Mars 0.38g)")]
        public float moveSpeed = 9.8f;
        public float turnSpeed = 12f;
        public float marsGravity = -5.4f; // Snappy 0.38g feel
        public float jumpSpeed = 6.2f;
        public float interactRadius = 6.8f;

        [Header("Visual Juice")]
        public Transform visualRoot;
        public Animator animator;
        public GameObject[] heroModels;
        public Animator[] heroAnimators;
        public ParticleSystem footDustParticles;
        public Transform clickMarker;

        public ModuleInteractable NearbyModule { get; private set; }
        public FieldLandmarkInteractable NearbyLandmark { get; private set; }
        public AirlockDoorInteractable NearbyDoor { get; private set; }
        public InteriorWorkstation NearbyWorkstation { get; private set; }
        public CrystalScanTarget NearbyCrystal { get; private set; }
        public OutdoorEngineeringTarget NearbyEngineering { get; private set; }
        public bool IsMoving { get; private set; }
        public float SpeedMultiplier { get; set; } = 1f;

        public event Action<ModuleType> OnInspectRequested;
        public event Action<FieldLandmarkInteractable> OnLandmarkRequested;
        public event Action<AirlockDoorInteractable> OnDoorToggled;
        public event Action<InteriorWorkstation> OnWorkstationUsed;
        public event Action<CrystalScanTarget> OnCrystalScanRequested;
        public event Action<OutdoorEngineeringTarget> OnEngineeringRequested;
        public event Action OnJumpTriggered;
        public event Action OnFootstep;
        public event Action OnWavePerformed;

        private CharacterController _cc;
        private Vector3 _velocity;
        private bool _hasClickTarget;
        private Vector3 _clickTarget;
        private ModuleInteractable _pendingModule;
        private FieldLandmarkInteractable _pendingLandmark;
        private AirlockDoorInteractable _pendingDoor;
        private InteriorWorkstation _pendingWorkstation;
        private CrystalScanTarget _pendingCrystal;
        private OutdoorEngineeringTarget _pendingEngineering;
        private ModuleInteractable[] _allModules;
        private FieldLandmarkInteractable[] _allLandmarks;
        private AirlockDoorInteractable[] _allDoors;
        private InteriorWorkstation[] _allWorkstations;
        private CrystalScanTarget[] _allCrystals;
        private OutdoorEngineeringTarget[] _allEngineering;
        private CrewAstronautAI[] _allCrew;
        private float _walkBobPhase;
        private float _animSpeed;
        private float _markerTimer;
        private float _stepTimer;
        private bool _controlsEnabled;
        private bool _fpVisualHidden;
        private HybridCameraController _camCtrl;
        private Vector3 _autoMoveCheckPos;
        private float _autoMoveStuckTimer;

        private static readonly int HashSpeed = Animator.StringToHash("Speed");
        private static readonly int HashGrounded = Animator.StringToHash("IsGrounded");
        private static readonly int HashJump = Animator.StringToHash("Jump");
        private static readonly int HashWave = Animator.StringToHash("Wave");
        private OutpostResourceSystem _res;

        private void Awake()
        {
            _cc = GetComponent<CharacterController>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
        }

        private void Start()
        {
            _res = FindObjectOfType<OutpostResourceSystem>();
            _allModules = FindObjectsOfType<ModuleInteractable>();
            _allLandmarks = FindObjectsOfType<FieldLandmarkInteractable>();
            _allDoors = FindObjectsOfType<AirlockDoorInteractable>();
            _allWorkstations = FindObjectsOfType<InteriorWorkstation>();
            _allCrystals = FindObjectsOfType<CrystalScanTarget>();
            _allEngineering = FindObjectsOfType<OutdoorEngineeringTarget>();
            _allCrew = FindObjectsOfType<CrewAstronautAI>();
            if (Camera.main != null) _camCtrl = Camera.main.GetComponent<HybridCameraController>();
            if (clickMarker != null) clickMarker.gameObject.SetActive(false);
        }

        public void SetFirstPersonVisualHidden(bool hidden)
        {
            if (_fpVisualHidden == hidden) return;
            _fpVisualHidden = hidden;

            Transform root = visualRoot != null ? visualRoot : transform;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (footDustParticles != null && r.transform == footDustParticles.transform) continue;
                if (clickMarker != null && r.transform.IsChildOf(clickMarker)) continue;
                r.enabled = !hidden;
            }
        }

        public void SelectHero(int heroIndex, bool triggerWave)
        {
            if (heroModels == null || heroModels.Length == 0) return;
            heroIndex = Mathf.Clamp(heroIndex, 0, heroModels.Length - 1);
            for (int i = 0; i < heroModels.Length; i++)
            {
                if (heroModels[i] != null)
                    heroModels[i].SetActive(i == heroIndex);
            }

            if (heroAnimators != null && heroIndex < heroAnimators.Length && heroAnimators[heroIndex] != null)
                animator = heroAnimators[heroIndex];
            else if (heroModels[heroIndex] != null)
                animator = heroModels[heroIndex].GetComponent<Animator>();

            if (triggerWave && animator != null)
            {
                animator.SetFloat(HashSpeed, 0f);
                animator.SetBool(HashGrounded, true);
                animator.SetTrigger(HashWave);
            }
        }

        public void SetControlsEnabled(bool enabled)
        {
            _controlsEnabled = enabled;
            if (!enabled)
            {
                _hasClickTarget = false;
                _pendingModule = null;
                _pendingLandmark = null;
            }
        }

        public void CancelAutoMove()
        {
            _hasClickTarget = false;
            _pendingModule = null;
            _pendingLandmark = null;
            _pendingDoor = null;
            _pendingWorkstation = null;
            _pendingCrystal = null;
            _pendingEngineering = null;
        }

        private void Update()
        {
            if (!_controlsEnabled)
            {
                AnimateIdle();
                return;
            }

            HandleClickToMove();
            HandleMovement();
            UpdateNearestDoor();
            UpdateNearestWorkstation();
            UpdateNearestCrystal();
            UpdateNearestEngineering();
            UpdateNearestModule();
            UpdateNearestLandmark();
            HandleKeyboardInteract();
            UpdateClickMarker();
        }

        private void HandleClickToMove()
        {
            if (!Input.GetMouseButtonDown(0)) return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

            var cam = Camera.main;
            if (cam == null) return;

            Ray ray = cam.ScreenPointToRay(Input.mousePosition);
            RaycastHit[] allHits = Physics.RaycastAll(ray, 220f);
            if (allHits != null && allHits.Length > 0)
            {
                Array.Sort(allHits, (a, b) => a.distance.CompareTo(b.distance));
                RaycastHit hit = default;
                bool found = false;
                for (int i = 0; i < allHits.Length; i++)
                {
                    if (allHits[i].collider == null) continue;
                    if (allHits[i].collider.transform.IsChildOf(transform)) continue;
                    hit = allHits[i];
                    found = true;
                    break;
                }
                if (!found) return;
                var door = hit.collider.GetComponentInParent<AirlockDoorInteractable>();
                if (door != null)
                {
                    float d = Vector3.Distance(Flatten(transform.position), Flatten(door.transform.position));
                    if (d <= interactRadius)
                    {
                        door.ToggleDoor();
                        OnDoorToggled?.Invoke(door);
                        return;
                    }
                    _pendingDoor = door;
                    _pendingWorkstation = null;
                    _pendingModule = null;
                    _pendingLandmark = null;
                    _clickTarget = door.GetBestApproachPoint(transform.position);
                    _hasClickTarget = true;
                    ShowClickMarker(_clickTarget);
                    return;
                }

                var ws = hit.collider.GetComponentInParent<InteriorWorkstation>();
                if (ws != null)
                {
                    float d = Vector3.Distance(Flatten(transform.position), Flatten(ws.transform.position));
                    if (d <= 5.5f)
                    {
                        if (animator != null) animator.SetTrigger(HashWave);
                        OnWorkstationUsed?.Invoke(ws);
                        return;
                    }
                    _pendingWorkstation = ws;
                    _pendingDoor = null;
                    _pendingModule = null;
                    _pendingLandmark = null;
                    _clickTarget = ws.GetApproachPoint();
                    _hasClickTarget = true;
                    ShowClickMarker(_clickTarget);
                    return;
                }

                var mod = hit.collider.GetComponentInParent<ModuleInteractable>();
                if (mod != null)
                {
                    // If already right next to module, open directly; otherwise walk there!
                    float d = Vector3.Distance(Flatten(transform.position), Flatten(mod.transform.position));
                    if (d <= interactRadius + 1.2f)
                    {
                        OnInspectRequested?.Invoke(mod.moduleType);
                        return;
                    }

                    _pendingModule = mod;
                    _pendingLandmark = null;
                    _pendingDoor = null;
                    _pendingWorkstation = null;
                    _clickTarget = mod.GetApproachPoint();
                    _hasClickTarget = true;
                    ShowClickMarker(_clickTarget);
                    return;
                }

                var lm = hit.collider.GetComponentInParent<FieldLandmarkInteractable>();
                if (lm != null)
                {
                    float d = Vector3.Distance(Flatten(transform.position), Flatten(lm.transform.position));
                    if (d <= interactRadius + 1.2f)
                    {
                        if (animator != null) animator.SetTrigger(HashWave);
                        OnLandmarkRequested?.Invoke(lm);
                        return;
                    }

                    _pendingLandmark = lm;
                    _pendingModule = null;
                    _pendingDoor = null;
                    _pendingWorkstation = null;
                    _clickTarget = lm.GetApproachPoint();
                    _hasClickTarget = true;
                    ShowClickMarker(_clickTarget);
                    return;
                }

                var crys = hit.collider.GetComponentInParent<CrystalScanTarget>();
                if (crys != null)
                {
                    float d = Vector3.Distance(Flatten(transform.position), Flatten(crys.transform.position));
                    if (d <= interactRadius + 1.0f)
                    {
                        if (animator != null) animator.SetTrigger(HashWave);
                        OnCrystalScanRequested?.Invoke(crys);
                        return;
                    }
                    CancelAutoMove();
                    _pendingCrystal = crys;
                    _clickTarget = crys.GetApproachPoint();
                    _hasClickTarget = true;
                    ShowClickMarker(_clickTarget);
                    return;
                }

                var eng = hit.collider.GetComponentInParent<OutdoorEngineeringTarget>();
                if (eng != null)
                {
                    float d = Vector3.Distance(Flatten(transform.position), Flatten(eng.transform.position));
                    if (d <= interactRadius + 1.0f)
                    {
                        if (animator != null) animator.SetTrigger(HashWave);
                        OnEngineeringRequested?.Invoke(eng);
                        return;
                    }
                    CancelAutoMove();
                    _pendingEngineering = eng;
                    _clickTarget = eng.GetApproachPoint();
                    _hasClickTarget = true;
                    ShowClickMarker(_clickTarget);
                    return;
                }

                // Walk to clicked Mars ground or indoor deck floor
                CancelAutoMove();
                _clickTarget = hit.point;
                _hasClickTarget = true;
                ShowClickMarker(_clickTarget);
            }
        }

        private void HandleMovement()
        {
            Vector2 touchMove = TouchControlBridge.MoveAxis;
            float h = Mathf.Clamp(Input.GetAxisRaw("Horizontal") + touchMove.x, -1f, 1f);
            float v = Mathf.Clamp(Input.GetAxisRaw("Vertical") + touchMove.y, -1f, 1f);

            Vector3 moveDir = Vector3.zero;
            bool inFirstPerson = HybridCameraController.IsFirstPersonStatic;
            bool rightMouseLook = Input.GetMouseButton(1) || Input.GetMouseButton(2);

            if (inFirstPerson && !rightMouseLook && Mathf.Abs(h) > 0.05f)
            {
                if (_camCtrl == null && Camera.main != null)
                    _camCtrl = Camera.main.GetComponent<HybridCameraController>();
                if (_camCtrl != null)
                    _camCtrl.RotateFirstPersonYaw(h * 92f * Time.deltaTime);
            }

            if (Mathf.Abs(v) > 0.05f || (Mathf.Abs(h) > 0.05f && (!inFirstPerson || rightMouseLook)))
            {
                // Manual WASD overrides click-to-move
                CancelAutoMove();

                var cam = Camera.main;
                Vector3 fwd = cam != null ? cam.transform.forward : Vector3.forward;
                Vector3 right = cam != null ? cam.transform.right : Vector3.right;
                fwd.y = 0f;
                right.y = 0f;
                fwd.Normalize();
                right.Normalize();

                float strafeH = (inFirstPerson && !rightMouseLook) ? 0f : h;
                moveDir = (fwd * v + right * strafeH);
                if (moveDir.sqrMagnitude > 0.001f) moveDir.Normalize();
            }
            else if (_hasClickTarget)
            {
                Vector3 toTarget = _clickTarget - transform.position;
                toTarget.y = 0f;
                float dist = toTarget.magnitude;

                if (_pendingDoor != null && Vector3.Distance(Flatten(transform.position), Flatten(_pendingDoor.transform.position)) <= 5.5f)
                {
                    var dr = _pendingDoor;
                    CancelAutoMove();
                    dr.OpenDoor();
                    OnDoorToggled?.Invoke(dr);
                }
                else if (_pendingWorkstation != null && Vector3.Distance(Flatten(transform.position), Flatten(_pendingWorkstation.transform.position)) <= 4.6f)
                {
                    var ws = _pendingWorkstation;
                    CancelAutoMove();
                    if (animator != null) animator.SetTrigger(HashWave);
                    OnWorkstationUsed?.Invoke(ws);
                }
                else if (_pendingModule != null && Vector3.Distance(Flatten(transform.position), Flatten(_pendingModule.transform.position)) <= interactRadius)
                {
                    var modType = _pendingModule.moduleType;
                    CancelAutoMove();
                    if (animator != null) animator.SetTrigger(HashWave);
                    OnInspectRequested?.Invoke(modType);
                }
                else if (_pendingLandmark != null && Vector3.Distance(Flatten(transform.position), Flatten(_pendingLandmark.transform.position)) <= interactRadius)
                {
                    var lm = _pendingLandmark;
                    CancelAutoMove();
                    if (animator != null) animator.SetTrigger(HashWave);
                    OnLandmarkRequested?.Invoke(lm);
                }
                else if (_pendingCrystal != null && Vector3.Distance(Flatten(transform.position), Flatten(_pendingCrystal.transform.position)) <= interactRadius)
                {
                    var crys = _pendingCrystal;
                    CancelAutoMove();
                    if (animator != null) animator.SetTrigger(HashWave);
                    OnCrystalScanRequested?.Invoke(crys);
                }
                else if (_pendingEngineering != null && Vector3.Distance(Flatten(transform.position), Flatten(_pendingEngineering.transform.position)) <= interactRadius)
                {
                    var eng = _pendingEngineering;
                    CancelAutoMove();
                    if (animator != null) animator.SetTrigger(HashWave);
                    OnEngineeringRequested?.Invoke(eng);
                }
                else if (dist <= 0.45f)
                {
                    CancelAutoMove();
                }
                else
                {
                    moveDir = toTarget.normalized;
                }
            }

            IsMoving = moveDir.sqrMagnitude > 0.01f;

            if (IsMoving)
            {
                Quaternion targetRot = Quaternion.LookRotation(moveDir, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * turnSpeed);
            }

            // Mars low-gravity jump
            if (_cc.isGrounded)
            {
                if (_velocity.y < 0f) _velocity.y = -1.5f;
                if (Input.GetKeyDown(KeyCode.Space) || TouchControlBridge.ConsumeJump())
                {
                    _velocity.y = jumpSpeed;
                    if (animator != null) animator.SetTrigger(HashJump);
                    OnJumpTriggered?.Invoke();
                    if (footDustParticles != null) footDustParticles.Emit(10);
                }
                if (Input.GetKeyDown(KeyCode.F))
                {
                    if (animator != null) animator.SetTrigger(HashWave);
                    TryGreetNearbyCrew();
                }
            }

            _velocity.y += marsGravity * Time.deltaTime;

            float effSpeed = moveSpeed * Mathf.Clamp(SpeedMultiplier, 0.55f, 1.55f);
            Vector3 totalMove = moveDir * effSpeed + new Vector3(0f, _velocity.y, 0f);
            _cc.Move(totalMove * Time.deltaTime);

            // Prevent overlapping any crewmate capsule even during tight turns or jumps
            if (_allCrew != null)
            {
                const float minCrewDist = 1.38f;
                for (int i = 0; i < _allCrew.Length; i++)
                {
                    var cm = _allCrew[i];
                    if (cm == null) continue;
                    Vector3 away = Flatten(transform.position) - Flatten(cm.transform.position);
                    float d = away.magnitude;
                    if (d < minCrewDist && Mathf.Abs(transform.position.y - cm.transform.position.y) < 2.6f)
                    {
                        Vector3 pushDir = d > 0.001f ? away / d : transform.right;
                        _cc.Move(pushDir * ((minCrewDist - d) * 0.75f));
                    }
                }
            }

            // Stop auto-walk cleanly if blocked by a solid wall or closed airlock
            if (_hasClickTarget)
            {
                if (Vector3.Distance(Flatten(transform.position), Flatten(_autoMoveCheckPos)) > 0.28f)
                {
                    _autoMoveCheckPos = transform.position;
                    _autoMoveStuckTimer = 0f;
                }
                else
                {
                    _autoMoveStuckTimer += Time.deltaTime;
                    if (_autoMoveStuckTimer > 0.70f)
                    {
                        _autoMoveStuckTimer = 0f;
                        CancelAutoMove();
                    }
                }
            }
            else
            {
                _autoMoveCheckPos = transform.position;
                _autoMoveStuckTimer = 0f;
            }

            // Keep inside walkable Jezero crater basin (r <= 78m)
            Vector2 flatPos = new Vector2(transform.position.x, transform.position.z);
            if (flatPos.magnitude > 78f)
            {
                flatPos = flatPos.normalized * 78f;
                _cc.enabled = false;
                transform.position = new Vector3(flatPos.x, transform.position.y, flatPos.y);
                _cc.enabled = true;
            }

            AnimateWalk(IsMoving, _cc.isGrounded);
        }

        private void AnimateWalk(bool moving, bool grounded)
        {
            if (animator != null)
            {
                float targetSpeed = moving ? (Input.GetKey(KeyCode.LeftControl) ? 0.42f : 1.0f) : 0f;
                _animSpeed = Mathf.Lerp(_animSpeed, targetSpeed, Time.deltaTime * 11f);
                animator.SetFloat(HashSpeed, _animSpeed);
                animator.SetBool(HashGrounded, grounded);

                if (visualRoot != null)
                {
                    visualRoot.localPosition = Vector3.zero;
                    visualRoot.localRotation = Quaternion.identity;
                }

                if (moving && grounded)
                {
                    if (footDustParticles != null && !footDustParticles.isPlaying)
                        footDustParticles.Play();

                    _stepTimer -= Time.deltaTime;
                    if (_stepTimer <= 0f)
                    {
                        _stepTimer = Input.GetKey(KeyCode.LeftControl) ? 0.44f : 0.31f;
                        OnFootstep?.Invoke();
                    }
                }
                else
                {
                    _stepTimer = 0.08f;
                    if (footDustParticles != null && footDustParticles.isPlaying)
                        footDustParticles.Stop(false, ParticleSystemStopBehavior.StopEmitting);
                }
                return;
            }

            if (visualRoot == null) return;

            if (moving && grounded)
            {
                _walkBobPhase += Time.deltaTime * 11f;
                float bob = Mathf.Abs(Mathf.Sin(_walkBobPhase)) * 0.14f;
                float roll = Mathf.Sin(_walkBobPhase) * 6f;
                visualRoot.localPosition = new Vector3(0f, bob, 0f);
                visualRoot.localRotation = Quaternion.Euler(4f, 0f, roll);

                if (footDustParticles != null && !footDustParticles.isPlaying)
                    footDustParticles.Play();
            }
            else
            {
                AnimateIdle();
                if (footDustParticles != null && footDustParticles.isPlaying)
                    footDustParticles.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        private void AnimateIdle()
        {
            if (animator != null)
            {
                _animSpeed = Mathf.Lerp(_animSpeed, 0f, Time.deltaTime * 10f);
                animator.SetFloat(HashSpeed, _animSpeed);
                animator.SetBool(HashGrounded, true);
                if (visualRoot != null)
                {
                    visualRoot.localPosition = Vector3.zero;
                    visualRoot.localRotation = Quaternion.identity;
                }
                return;
            }

            if (visualRoot == null) return;
            float breathe = Mathf.Sin(Time.time * 2.2f) * 0.025f;
            visualRoot.localPosition = Vector3.Lerp(visualRoot.localPosition, new Vector3(0f, breathe, 0f), Time.deltaTime * 8f);
            visualRoot.localRotation = Quaternion.Lerp(visualRoot.localRotation, Quaternion.identity, Time.deltaTime * 8f);
        }

        private void UpdateNearestModule()
        {
            if (_allModules == null) return;

            ModuleInteractable closest = null;
            float bestDist = interactRadius;

            foreach (var m in _allModules)
            {
                if (m == null) continue;
                float d = Vector3.Distance(Flatten(transform.position), Flatten(m.transform.position));
                if (d < bestDist)
                {
                    bestDist = d;
                    closest = m;
                }
            }

            if (NearbyModule != closest)
            {
                if (NearbyModule != null && NearbyModule.visual != null)
                    NearbyModule.visual.SetHighlighted(false);

                NearbyModule = closest;

                if (NearbyModule != null && NearbyModule.visual != null)
                    NearbyModule.visual.SetHighlighted(true);
            }
        }

        private void UpdateNearestDoor()
        {
            if (_allDoors == null) return;
            AirlockDoorInteractable closest = null;
            float best = 5.4f;
            foreach (var dr in _allDoors)
            {
                if (dr == null) continue;
                float d = Vector3.Distance(Flatten(transform.position), Flatten(dr.transform.position));
                if (d < best)
                {
                    best = d;
                    closest = dr;
                }
            }
            NearbyDoor = closest;
        }

        private void UpdateNearestWorkstation()
        {
            if (_allWorkstations == null) return;
            InteriorWorkstation closest = null;
            float best = 4.8f;
            foreach (var ws in _allWorkstations)
            {
                if (ws == null) continue;
                float d = Vector3.Distance(Flatten(transform.position), Flatten(ws.transform.position));
                if (d < best)
                {
                    best = d;
                    closest = ws;
                }
            }
            if (NearbyWorkstation != closest)
            {
                if (NearbyWorkstation != null) NearbyWorkstation.SetHighlighted(false);
                NearbyWorkstation = closest;
                if (NearbyWorkstation != null) NearbyWorkstation.SetHighlighted(true);
            }
        }

        private void UpdateNearestLandmark()
        {
            if (_allLandmarks == null) return;

            FieldLandmarkInteractable closest = null;
            float bestDist = interactRadius;

            foreach (var lm in _allLandmarks)
            {
                if (lm == null) continue;
                float d = Vector3.Distance(Flatten(transform.position), Flatten(lm.transform.position));
                if (d < bestDist)
                {
                    bestDist = d;
                    closest = lm;
                }
            }

            if (NearbyLandmark != closest)
            {
                if (NearbyLandmark != null) NearbyLandmark.SetHighlighted(false);
                NearbyLandmark = closest;
                if (NearbyLandmark != null) NearbyLandmark.SetHighlighted(true);
            }
        }

        private void UpdateNearestCrystal()
        {
            if (_allCrystals == null) return;

            CrystalScanTarget closest = null;
            float bestDist = interactRadius;

            foreach (var c in _allCrystals)
            {
                if (c == null) continue;
                float d = Vector3.Distance(Flatten(transform.position), Flatten(c.transform.position));
                if (d < bestDist)
                {
                    bestDist = d;
                    closest = c;
                }
            }

            if (NearbyCrystal != closest)
            {
                if (NearbyCrystal != null) NearbyCrystal.SetHighlighted(false);
                NearbyCrystal = closest;
                if (NearbyCrystal != null) NearbyCrystal.SetHighlighted(true);
            }
        }

        private void UpdateNearestEngineering()
        {
            if (_allEngineering == null) return;

            OutdoorEngineeringTarget closest = null;
            float bestDist = interactRadius;

            foreach (var eng in _allEngineering)
            {
                if (eng == null) continue;
                float d = Vector3.Distance(Flatten(transform.position), Flatten(eng.transform.position));
                if (d < bestDist)
                {
                    bestDist = d;
                    closest = eng;
                }
            }

            if (NearbyEngineering != closest)
            {
                if (NearbyEngineering != null) NearbyEngineering.SetHighlighted(false);
                NearbyEngineering = closest;
                if (NearbyEngineering != null) NearbyEngineering.SetHighlighted(true);
            }
        }

        private void TryGreetNearbyCrew()
        {
            if (_allCrew == null) _allCrew = FindObjectsOfType<CrewAstronautAI>();
            bool greeted = false;
            foreach (var c in _allCrew)
            {
                if (c == null) continue;
                if (Vector3.Distance(Flatten(transform.position), Flatten(c.transform.position)) <= 7.5f)
                {
                    c.RespondToPlayerWave();
                    greeted = true;
                }
            }
            if (greeted) OnWavePerformed?.Invoke();
        }

        private void HandleKeyboardInteract()
        {
            if (Input.GetKeyDown(KeyCode.E) || TouchControlBridge.ConsumeAction())
                TriggerContextInteract();
        }

        public void TriggerContextInteract()
        {

            if (NearbyDoor != null)
            {
                NearbyDoor.ToggleDoor();
                OnDoorToggled?.Invoke(NearbyDoor);
            }
            else if (NearbyWorkstation != null)
            {
                if (animator != null) animator.SetTrigger(HashWave);
                OnWorkstationUsed?.Invoke(NearbyWorkstation);
            }
            else if (NearbyEngineering != null)
            {
                if (animator != null) animator.SetTrigger(HashWave);
                OnEngineeringRequested?.Invoke(NearbyEngineering);
            }
            else if (NearbyCrystal != null)
            {
                if (animator != null) animator.SetTrigger(HashWave);
                OnCrystalScanRequested?.Invoke(NearbyCrystal);
            }
            else if (NearbyModule != null)
                OnInspectRequested?.Invoke(NearbyModule.moduleType);
            else if (NearbyLandmark != null)
            {
                if (animator != null) animator.SetTrigger(HashWave);
                OnLandmarkRequested?.Invoke(NearbyLandmark);
            }
        }

        public string GetActiveInteractPrompt()
        {
            if (NearbyDoor != null) return NearbyDoor.GetPromptLabel();
            if (NearbyWorkstation != null) return NearbyWorkstation.GetPromptLabel();
            if (NearbyEngineering != null)
            {
                if (_res == null) _res = FindObjectOfType<OutpostResourceSystem>();
                return NearbyEngineering.GetPromptLabel(_res);
            }
            if (NearbyCrystal != null) return NearbyCrystal.GetPromptLabel();
            return null;
        }

        private void ShowClickMarker(Vector3 pos)
        {
            if (clickMarker == null) return;
            clickMarker.position = pos + Vector3.up * 0.12f;
            clickMarker.gameObject.SetActive(true);
            _markerTimer = 1.2f;
        }

        private void UpdateClickMarker()
        {
            if (clickMarker == null || !clickMarker.gameObject.activeSelf) return;
            _markerTimer -= Time.deltaTime;
            clickMarker.Rotate(0f, 120f * Time.deltaTime, 0f);
            if (_markerTimer <= 0f || !_hasClickTarget)
                clickMarker.gameObject.SetActive(false);
        }

        private static Vector3 Flatten(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
