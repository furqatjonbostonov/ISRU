using System.Collections.Generic;
using UnityEngine;

namespace MarsOutpost.World3D
{
    public class OutpostPowerConduits : MonoBehaviour
    {
        private class ConduitLine
        {
            public LineRenderer line;
            public Material lineMat;
            public Vector3[] points;
            public Transform[] orbs;
            public Material[] orbMats;
            public float[] phase;
        }

        private readonly List<ConduitLine> _conduits = new List<ConduitLine>();
        private float _pulseSpeed = 0.55f;
        private Color _activeColor = new Color(0.16f, 0.85f, 0.98f, 0.85f);

        public void Initialize()
        {
            if (_conduits.Count > 0) return;

            var solar = GameObject.Find("Module_SolarField");
            var habitat = GameObject.Find("Module_Habitat");
            var greenhouse = GameObject.Find("Module_Greenhouse");
            var shield = GameObject.Find("Module_ShieldTower");
            var comms = GameObject.Find("Module_CommsLab");

            Vector3 hubPos = new Vector3(0f, MarsTerrainBuilder.SampleHeight(0f, 12f) + 0.14f, 12f);
            Vector3 solarPos = solar != null ? solar.transform.position : new Vector3(-28f, MarsTerrainBuilder.SampleHeight(-28f, 14f), 14f);

            var shader = Shader.Find("Sprites/Default");
            if (shader == null) return;

            CreateConduit("Conduit_SolarToHub", solarPos, hubPos, shader);
            if (habitat != null) CreateConduit("Conduit_HubToHabitat", hubPos, habitat.transform.position, shader);
            if (greenhouse != null) CreateConduit("Conduit_HubToGreenhouse", hubPos, greenhouse.transform.position, shader);
            if (shield != null) CreateConduit("Conduit_HubToShield", hubPos, shield.transform.position, shader);
            if (comms != null) CreateConduit("Conduit_HubToComms", hubPos, comms.transform.position, shader);
        }

        public void ConnectCustomModule(Transform target)
        {
            if (target == null) return;
            var shader = Shader.Find("Sprites/Default");
            if (shader == null) return;
            Vector3 hubPos = new Vector3(0f, MarsTerrainBuilder.SampleHeight(0f, 12f) + 0.14f, 12f);
            CreateConduit("Conduit_Custom_" + target.name, hubPos, target.position, shader);
        }

        private void CreateConduit(string name, Vector3 a, Vector3 b, Shader shader)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);

            const int segs = 14;
            var pts = new Vector3[segs + 1];
            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                Vector3 p = Vector3.Lerp(a, b, t);
                p.y = MarsTerrainBuilder.SampleHeight(p.x, p.z) + 0.16f;
                pts[i] = p;
            }

            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = pts.Length;
            lr.SetPositions(pts);
            lr.startWidth = 0.14f;
            lr.endWidth = 0.14f;
            lr.numCapVertices = 3;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            var mat = new Material(shader);
            mat.color = _activeColor;
            lr.material = mat;

            const int orbCount = 2;
            var orbs = new Transform[orbCount];
            var orbMats = new Material[orbCount];
            var phases = new float[orbCount];

            for (int i = 0; i < orbCount; i++)
            {
                var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                orb.name = "PulseOrb_" + i;
                orb.transform.SetParent(go.transform, false);
                orb.transform.localScale = Vector3.one * 0.34f;
                var col = orb.GetComponent<Collider>();
                if (col != null) Destroy(col);

                var mr = orb.GetComponent<MeshRenderer>();
                var oMat = new Material(Shader.Find("Unlit/Color") ?? shader);
                oMat.color = Color.white;
                mr.material = oMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                orbs[i] = orb.transform;
                orbMats[i] = oMat;
                phases[i] = i / (float)orbCount;
            }

            _conduits.Add(new ConduitLine
            {
                line = lr,
                lineMat = mat,
                points = pts,
                orbs = orbs,
                orbMats = orbMats,
                phase = phases
            });
        }

        public void UpdateConduits(float power, float solarDust, bool isBunker)
        {
            if (isBunker)
            {
                _activeColor = new Color(0.22f, 0.62f, 0.98f, 0.80f);
                _pulseSpeed = 0.42f;
            }
            else if (power < 28f || solarDust > 60f)
            {
                float flicker = 0.55f + 0.45f * Mathf.Sin(Time.time * 12f);
                _activeColor = new Color(0.98f, 0.32f, 0.16f, 0.72f * flicker);
                _pulseSpeed = 0.22f;
            }
            else
            {
                _activeColor = Color.Lerp(
                    new Color(0.95f, 0.72f, 0.18f, 0.85f),
                    new Color(0.18f, 0.94f, 0.78f, 0.88f),
                    Mathf.Clamp01((power - 25f) / 65f));
                _pulseSpeed = Mathf.Lerp(0.35f, 0.85f, Mathf.Clamp01(power / 100f));
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < _conduits.Count; i++)
            {
                var c = _conduits[i];
                if (c.lineMat != null) c.lineMat.color = _activeColor;
                if (c.line != null)
                {
                    c.line.startColor = _activeColor;
                    c.line.endColor = _activeColor;
                }

                for (int o = 0; o < c.orbs.Length; o++)
                {
                    c.phase[o] = (c.phase[o] + _pulseSpeed * dt) % 1f;
                    Vector3 pos = SamplePolyline(c.points, c.phase[o]);
                    c.orbs[o].position = pos + Vector3.up * 0.08f;
                    if (c.orbMats[o] != null)
                    {
                        c.orbMats[o].color = Color.Lerp(_activeColor, Color.white, 0.45f);
                    }
                }
            }
        }

        private static Vector3 SamplePolyline(Vector3[] pts, float t)
        {
            if (pts == null || pts.Length == 0) return Vector3.zero;
            if (pts.Length == 1) return pts[0];
            float scaled = Mathf.Clamp01(t) * (pts.Length - 1);
            int idx = Mathf.Min(pts.Length - 2, Mathf.FloorToInt(scaled));
            float frac = scaled - idx;
            return Vector3.Lerp(pts[idx], pts[idx + 1], frac);
        }
    }
}
