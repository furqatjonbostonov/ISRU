using UnityEngine;

namespace MarsOutpost.World3D
{
    /// <summary>
    /// Renders Mars's real moons (fast-moving potato-shaped Phobos & distant Deimos)
    /// plus glowing cyan Earth ("Pale Blue Dot") high across the Jezero Crater sky dome.
    /// </summary>
    public class MarsNightSkyObjects : MonoBehaviour
    {
        private Transform _phobos;
        private Transform _deimos;
        private Transform _earthBeacon;
        private Renderer _earthRend;
        private float _phobosAngle = 0.4f;
        private float _deimosAngle = 1.9f;
        private bool _built;

        public Transform EarthBeaconTransform => _earthBeacon;

        public void EnsureBuilt()
        {
            if (_built) return;
            _built = true;

            _phobos = CreateBody("PhobosMoon", new Vector3(11.5f, 7.6f, 8.8f), new Color(0.76f, 0.70f, 0.64f), 0.35f);
            _deimos = CreateBody("DeimosMoon", new Vector3(4.8f, 4.2f, 4.5f), new Color(0.86f, 0.84f, 0.80f), 0.45f);
            _earthBeacon = CreateBody("EarthPaleBlueDot", new Vector3(3.8f, 3.8f, 3.8f), new Color(0.28f, 0.78f, 1.0f), 3.4f);
            _earthRend = _earthBeacon != null ? _earthBeacon.GetComponent<Renderer>() : null;
        }

        private void Start()
        {
            EnsureBuilt();
        }

        public void UpdateSkyPositions(float solNormalizedTime, bool telescopeMode)
        {
            if (!_built) EnsureBuilt();

            Vector3 origin = Vector3.zero;
            float nightVisibility = Mathf.SmoothStep(0.35f, 1f, Mathf.InverseLerp(0.45f, 0.76f, solNormalizedTime));
            if (telescopeMode) nightVisibility = 1f;

            // Phobos orbits Mars rapidly west-to-east (~3x per Sol visually compressed for gameplay awe)
            _phobosAngle += Time.deltaTime * 0.055f;
            if (_phobos != null)
            {
                float r = 215f;
                float y = 78f + Mathf.Sin(_phobosAngle) * 58f;
                _phobos.position = origin + new Vector3(Mathf.Cos(_phobosAngle) * r, y, Mathf.Sin(_phobosAngle) * 145f);
                _phobos.Rotate(Vector3.up, Time.deltaTime * 12f, Space.Self);
            }

            // Deimos drifts slowly higher on the opposite arc
            _deimosAngle += Time.deltaTime * 0.018f;
            if (_deimos != null)
            {
                float r = 240f;
                float y = 112f + Mathf.Cos(_deimosAngle) * 44f;
                _deimos.position = origin + new Vector3(Mathf.Sin(_deimosAngle) * r, y, Mathf.Cos(_deimosAngle) * r * 0.72f);
            }

            // Earth ("Pale Blue Dot") glows cleanly in evening / telescope dark sky
            if (_earthBeacon != null)
            {
                float bob = Mathf.Sin(Time.time * 0.35f) * 3f;
                _earthBeacon.position = new Vector3(-72f, 118f + bob, 165f);
                float scale = (telescopeMode ? 5.2f : 3.4f) * (0.92f + 0.08f * Mathf.Sin(Time.time * 2.8f));
                _earthBeacon.localScale = Vector3.one * scale;

                if (_earthRend != null && _earthRend.material != null && _earthRend.material.HasProperty("_EmissionColor"))
                {
                    _earthRend.material.EnableKeyword("_EMISSION");
                    float glow = (telescopeMode ? 5.5f : 2.6f) * nightVisibility;
                    _earthRend.material.SetColor("_EmissionColor", new Color(0.28f, 0.78f, 1f) * glow);
                }
            }
        }

        private Transform CreateBody(string name, Vector3 scale, Color col, float emissive)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            go.transform.SetParent(transform, false);
            go.transform.localScale = scale;
            var c = go.GetComponent<Collider>();
            if (c != null) Destroy(c);

            var r = go.GetComponent<Renderer>();
            if (r != null)
            {
                var mat = new Material(Shader.Find("Standard"));
                mat.color = col;
                mat.SetFloat("_Glossiness", 0.2f);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", col * emissive);
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return go.transform;
        }
    }
}
