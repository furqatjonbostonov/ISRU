using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace MarsOutpost.World3D
{
    /// <summary>
    /// Live 3D rotating showcase stage displaying all 4 selectable Human Astronauts
    /// on illuminated Mars pedestals during Cadet Registration. Clicking a 3D astronaut
    /// or its UI card spotlights it, steps it forward, and triggers a lively wave/walk cycle.
    /// </summary>
    public class HeroShowcaseStage : MonoBehaviour
    {
        public Transform[] heroSpinners = new Transform[4];
        public Animator[] heroAnimators = new Animator[4];
        public Renderer[] padRings = new Renderer[4];
        public Collider[] hitColliders = new Collider[4];
        public Light selectionSpotlight;

        public Vector3[] baseLocalPositions = new Vector3[4];
        public Color[] heroAccentColors = new Color[4];

        public int SelectedIndex { get; private set; }
        public event Action<int> OnHeroClicked3D;

        private float _animCycleTimer;
        private int _waveIdx;

        private static readonly int HashSpeed = Animator.StringToHash("Speed");
        private static readonly int HashWave = Animator.StringToHash("Wave");

        public void SetShowcaseActive(bool active)
        {
            gameObject.SetActive(active);
            if (active)
            {
                SelectHero(SelectedIndex, triggerWave: true);
            }
        }

        public void SelectHero(int index, bool triggerWave = true)
        {
            SelectedIndex = Mathf.Clamp(index, 0, 3);
            if (triggerWave && heroAnimators != null && SelectedIndex < heroAnimators.Length && heroAnimators[SelectedIndex] != null)
            {
                heroAnimators[SelectedIndex].SetTrigger(HashWave);
            }
            UpdatePedestalHighlights();
        }

        private void OnEnable()
        {
            UpdatePedestalHighlights();
        }

        private void Update()
        {
            if (!gameObject.activeInHierarchy) return;

            HandleDirect3DClick();
            AnimateShowcaseModels();
        }

        private void HandleDirect3DClick()
        {
            if (!Input.GetMouseButtonDown(0)) return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

            var cam = Camera.main;
            if (cam == null) return;

            Ray ray = cam.ScreenPointToRay(Input.mousePosition);
            if (Physics.Raycast(ray, out RaycastHit hit, 120f))
            {
                for (int i = 0; i < hitColliders.Length; i++)
                {
                    if (hitColliders[i] == null) continue;
                    if (hit.collider == hitColliders[i] || hit.transform.IsChildOf(heroSpinners[i]))
                    {
                        SelectHero(i, triggerWave: true);
                        OnHeroClicked3D?.Invoke(i);
                        return;
                    }
                }
            }
        }

        private void AnimateShowcaseModels()
        {
            _animCycleTimer += Time.deltaTime;
            bool triggerPeriodicWave = false;
            if (_animCycleTimer >= 2.8f)
            {
                _animCycleTimer = 0f;
                _waveIdx = (_waveIdx + 1) % 4;
                triggerPeriodicWave = true;
            }

            for (int i = 0; i < 4; i++)
            {
                if (heroSpinners == null || i >= heroSpinners.Length || heroSpinners[i] == null) continue;
                bool selected = (i == SelectedIndex);

                // Turntable spin: selected hero turns gracefully so the cadet inspects all suit angles
                float spinSpeed = selected ? 34f : 18f;
                heroSpinners[i].Rotate(Vector3.up, spinSpeed * Time.deltaTime, Space.Self);

                // Step the selected hero proudly forward and enlarge slightly
                if (baseLocalPositions != null && i < baseLocalPositions.Length)
                {
                    Vector3 targetLocal = baseLocalPositions[i] + (selected ? new Vector3(0f, 0.14f, 0.95f) : Vector3.zero);
                    heroSpinners[i].localPosition = Vector3.Lerp(heroSpinners[i].localPosition, targetLocal, Time.deltaTime * 6f);
                }

                float targetScale = selected ? 1.14f : 0.94f;
                heroSpinners[i].localScale = Vector3.Lerp(heroSpinners[i].localScale, Vector3.one * targetScale, Time.deltaTime * 6f);

                if (heroAnimators != null && i < heroAnimators.Length && heroAnimators[i] != null)
                {
                    // Gentle walk/jog preview for selected hero + active showcase cadence on peers
                    float targetSpeed = selected ? 0.48f : (0.18f + 0.08f * Mathf.Sin(Time.time * 1.4f + i));
                    heroAnimators[i].SetFloat(HashSpeed, targetSpeed);

                    if (triggerPeriodicWave && i == _waveIdx && !selected)
                        heroAnimators[i].SetTrigger(HashWave);
                }
            }

            if (selectionSpotlight != null && heroSpinners != null && SelectedIndex < heroSpinners.Length && heroSpinners[SelectedIndex] != null)
            {
                Vector3 targetSpot = heroSpinners[SelectedIndex].position + new Vector3(0f, 4.6f, 0.4f);
                selectionSpotlight.transform.position = Vector3.Lerp(selectionSpotlight.transform.position, targetSpot, Time.deltaTime * 8f);
            }
        }

        private void UpdatePedestalHighlights()
        {
            if (padRings == null) return;
            for (int i = 0; i < padRings.Length; i++)
            {
                if (padRings[i] == null || padRings[i].sharedMaterial == null) continue;
                bool selected = (i == SelectedIndex);
                Color col = (heroAccentColors != null && i < heroAccentColors.Length)
                    ? heroAccentColors[i]
                    : new Color(0.25f, 0.80f, 1f);

                var mat = padRings[i].material;
                mat.color = selected ? col : col * 0.42f;
                if (mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", col * (selected ? 2.6f : 0.65f));
                }
            }
        }
    }
}
