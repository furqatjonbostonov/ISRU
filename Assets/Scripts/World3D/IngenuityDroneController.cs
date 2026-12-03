using UnityEngine;

namespace MarsOutpost.World3D
{
    /// <summary>
    /// Procedural 3D NASA Ingenuity Mars Helicopter with dual counter-rotating rotors,
    /// autonomous Jezero Crater recon flight circuit, rotor-wash Martian dust VFX,
    /// and aerial Drone FPV tracking target for the camera controller.
    /// </summary>
    public class IngenuityDroneController : MonoBehaviour
    {
        public float patrolSpeed = 0.24f;
        public float hoverAltitude = 11.5f;

        private Transform _droneBody;
        private Transform _upperRotor;
        private Transform _lowerRotor;
        private Light _reconLight;
        private Renderer _navBeacon;
        private ParticleSystem _rotorDust;
        private Vector3 _padPos;

        private float _flightAngle;
        private float _stateTimer = 2.0f;
        private float _hoverBlend;
        private bool _airborne = true;
        private bool _built;

        public Transform DroneTransform => _droneBody != null ? _droneBody : transform;
        public float AltitudeAgl { get; private set; }
        public float RotorRpm { get; private set; }
        public bool IsAirborne => _hoverBlend > 0.08f;

        public void InitializeDrone(Vector3 padWorldXZ)
        {
            if (_built) return;
            _built = true;

            float groundY = MarsTerrainBuilder.SampleHeight(padWorldXZ.x, padWorldXZ.z);
            _padPos = new Vector3(padWorldXZ.x, groundY + 0.06f, padWorldXZ.z);

            BuildHelipad(_padPos);
            BuildDroneModel(_padPos);
        }

        private void Start()
        {
            if (!_built)
                InitializeDrone(new Vector3(-15f, 0f, -15f));
        }

        private void BuildHelipad(Vector3 center)
        {
            var pad = new GameObject("IngenuityHelipad");
            pad.transform.SetParent(transform, false);
            pad.transform.position = center;

            var baseDisk = CreatePart(PrimitiveType.Cylinder, "PadBase", pad.transform, Vector3.zero, new Vector3(3.4f, 0.08f, 3.4f), new Color(0.16f, 0.19f, 0.24f));
            DestroyCollider(baseDisk);

            var rim = CreatePart(PrimitiveType.Cylinder, "PadRing", pad.transform, new Vector3(0f, 0.04f, 0f), new Vector3(2.9f, 0.05f, 2.9f), new Color(0.95f, 0.62f, 0.14f), 0.7f);
            DestroyCollider(rim);

            var inner = CreatePart(PrimitiveType.Cylinder, "PadInner", pad.transform, new Vector3(0f, 0.055f, 0f), new Vector3(2.45f, 0.055f, 2.45f), new Color(0.11f, 0.14f, 0.20f));
            DestroyCollider(inner);

            // Clean gold 'H' landing stripes
            DestroyCollider(CreatePart(PrimitiveType.Cube, "H_Left", pad.transform, new Vector3(-0.42f, 0.09f, 0f), new Vector3(0.20f, 0.02f, 1.30f), new Color(0.98f, 0.80f, 0.25f), 0.9f));
            DestroyCollider(CreatePart(PrimitiveType.Cube, "H_Right", pad.transform, new Vector3(0.42f, 0.09f, 0f), new Vector3(0.20f, 0.02f, 1.30f), new Color(0.98f, 0.80f, 0.25f), 0.9f));
            DestroyCollider(CreatePart(PrimitiveType.Cube, "H_Mid", pad.transform, new Vector3(0f, 0.09f, 0f), new Vector3(0.84f, 0.02f, 0.20f), new Color(0.98f, 0.80f, 0.25f), 0.9f));
        }

        private void BuildDroneModel(Vector3 startPos)
        {
            var root = new GameObject("IngenuityMarsHelicopter");
            root.transform.SetParent(transform, false);
            root.transform.position = startPos + Vector3.up * 0.45f;
            _droneBody = root.transform;

            // Golden Kapton foil fuselage box
            DestroyCollider(CreatePart(PrimitiveType.Cube, "GoldFoilBody", root.transform, Vector3.zero, new Vector3(0.58f, 0.40f, 0.58f), new Color(0.94f, 0.68f, 0.16f), 0.25f));
            // Carbon mast & top solar panel wing
            DestroyCollider(CreatePart(PrimitiveType.Cylinder, "RotorMast", root.transform, new Vector3(0f, 0.42f, 0f), new Vector3(0.10f, 0.34f, 0.10f), new Color(0.15f, 0.17f, 0.21f)));
            DestroyCollider(CreatePart(PrimitiveType.Cube, "SolarPanel", root.transform, new Vector3(0f, 0.80f, 0f), new Vector3(0.96f, 0.05f, 0.46f), new Color(0.14f, 0.22f, 0.48f), 0.2f));

            // 4 Carbon landing legs
            for (int i = 0; i < 4; i++)
            {
                float a = (45f + i * 90f) * Mathf.Deg2Rad;
                var leg = CreatePart(PrimitiveType.Cylinder, $"Leg_{i}", root.transform,
                    new Vector3(Mathf.Cos(a) * 0.40f, -0.26f, Mathf.Sin(a) * 0.40f),
                    new Vector3(0.055f, 0.36f, 0.055f), new Color(0.18f, 0.20f, 0.24f));
                leg.transform.localRotation = Quaternion.Euler(Mathf.Sin(a) * 32f, 0f, -Mathf.Cos(a) * 32f);
                DestroyCollider(leg);
            }

            // Dual counter-rotating coaxial rotor blades
            var upHub = new GameObject("UpperRotor");
            upHub.transform.SetParent(root.transform, false);
            upHub.transform.localPosition = new Vector3(0f, 0.68f, 0f);
            DestroyCollider(CreatePart(PrimitiveType.Cube, "BladeU", upHub.transform, Vector3.zero, new Vector3(2.85f, 0.03f, 0.18f), new Color(0.20f, 0.22f, 0.26f)));
            _upperRotor = upHub.transform;

            var lowHub = new GameObject("LowerRotor");
            lowHub.transform.SetParent(root.transform, false);
            lowHub.transform.localPosition = new Vector3(0f, 0.54f, 0f);
            DestroyCollider(CreatePart(PrimitiveType.Cube, "BladeL", lowHub.transform, Vector3.zero, new Vector3(2.85f, 0.03f, 0.18f), new Color(0.24f, 0.26f, 0.30f)));
            _lowerRotor = lowHub.transform;

            // Flashing green recon LED & downward spotlight
            var led = CreatePart(PrimitiveType.Sphere, "NavBeacon", root.transform, new Vector3(0f, 0.22f, 0.31f), Vector3.one * 0.14f, new Color(0.25f, 1f, 0.55f), 2.2f);
            DestroyCollider(led);
            _navBeacon = led.GetComponent<Renderer>();

            var spotGo = new GameObject("ReconSpotLight");
            spotGo.transform.SetParent(root.transform, false);
            spotGo.transform.localPosition = new Vector3(0f, -0.22f, 0f);
            spotGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            _reconLight = spotGo.AddComponent<Light>();
            _reconLight.type = LightType.Spot;
            _reconLight.color = new Color(0.45f, 0.92f, 1f);
            _reconLight.range = 24f;
            _reconLight.spotAngle = 44f;
            _reconLight.intensity = 2.6f;

            // Rotor-wash dust puff near ground
            var dustGo = new GameObject("RotorWashDust");
            dustGo.transform.SetParent(transform, false);
            _rotorDust = dustGo.AddComponent<ParticleSystem>();
            var main = _rotorDust.main;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = 0.7f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 3.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.65f);
            main.startColor = new Color(0.84f, 0.46f, 0.28f, 0.45f);
            var shape = _rotorDust.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.8f;
            var em = _rotorDust.emission;
            em.enabled = false;

            var rend = dustGo.GetComponent<ParticleSystemRenderer>();
            if (rend != null)
            {
                rend.renderMode = ParticleSystemRenderMode.Billboard;
                var tex = new Texture2D(32, 32, TextureFormat.RGBA32, false);
                tex.wrapMode = TextureWrapMode.Clamp;
                for (int y = 0; y < 32; y++)
                {
                    for (int x = 0; x < 32; x++)
                    {
                        float d = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(x, y), new Vector2(15.5f, 15.5f)) / 15.5f);
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, d * d));
                    }
                }
                tex.Apply();
                var mat = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Standard"));
                mat.mainTexture = tex;
                mat.color = Color.white;
                rend.sharedMaterial = mat;
            }
        }

        private void Update()
        {
            if (!_built || _droneBody == null) return;

            _stateTimer -= Time.deltaTime;
            if (_stateTimer <= 0f)
            {
                _airborne = !_airborne;
                _stateTimer = _airborne ? 24f : 5.5f;
            }

            _hoverBlend = Mathf.MoveTowards(_hoverBlend, _airborne ? 1f : 0f, Time.deltaTime * 0.42f);

            // High-RPM coaxial Mars rotor spin (2,537 RPM authentic Ingenuity feel)
            float spinSpeed = Mathf.Lerp(120f, 2400f, Mathf.SmoothStep(0f, 1f, _hoverBlend));
            RotorRpm = Mathf.Lerp(0f, 2537f, _hoverBlend);
            if (_upperRotor != null) _upperRotor.Rotate(Vector3.up, spinSpeed * Time.deltaTime, Space.Self);
            if (_lowerRotor != null) _lowerRotor.Rotate(Vector3.up, -spinSpeed * Time.deltaTime, Space.Self);

            if (_airborne || _hoverBlend > 0.02f)
                _flightAngle += patrolSpeed * Time.deltaTime * _hoverBlend;

            // Figure-8 Jezero crater patrol loop around outpost
            float rx = Mathf.Sin(_flightAngle) * 28f;
            float rz = Mathf.Sin(_flightAngle * 2f) * 18f - 4f;
            float patrolGround = MarsTerrainBuilder.SampleHeight(rx, rz);
            Vector3 patrolPos = new Vector3(rx, patrolGround + hoverAltitude + Mathf.Sin(Time.time * 1.9f) * 0.55f, rz);
            Vector3 landedPos = _padPos + Vector3.up * 0.48f;

            Vector3 prevPos = _droneBody.position;
            Vector3 targetPos = Vector3.Lerp(landedPos, patrolPos, Mathf.SmoothStep(0f, 1f, _hoverBlend));
            _droneBody.position = Vector3.Lerp(_droneBody.position, targetPos, Time.deltaTime * 3.5f);

            Vector3 vel = (_droneBody.position - prevPos) / Mathf.Max(0.001f, Time.deltaTime);
            vel.y = 0f;
            if (vel.sqrMagnitude > 0.15f)
            {
                Quaternion targetYaw = Quaternion.LookRotation(vel.normalized, Vector3.up);
                Quaternion tilt = Quaternion.Euler(Mathf.Clamp(vel.magnitude * 1.4f, 0f, 14f), 0f, 0f);
                _droneBody.rotation = Quaternion.Slerp(_droneBody.rotation, targetYaw * tilt, Time.deltaTime * 4f);
            }

            float gHere = MarsTerrainBuilder.SampleHeight(_droneBody.position.x, _droneBody.position.z);
            AltitudeAgl = Mathf.Max(0f, _droneBody.position.y - gHere - 0.45f);

            // Emit subtle red Martian dust when taking off or landing close to ground
            if (_rotorDust != null && _hoverBlend > 0.05f && AltitudeAgl < 3.4f)
            {
                _rotorDust.transform.position = new Vector3(_droneBody.position.x, gHere + 0.12f, _droneBody.position.z);
                if (Random.value < Time.deltaTime * 14f)
                    _rotorDust.Emit(2);
            }

            if (_reconLight != null)
                _reconLight.intensity = Mathf.Lerp(0.4f, 3.0f, _hoverBlend);

            if (_navBeacon != null && _navBeacon.material != null && _navBeacon.material.HasProperty("_EmissionColor"))
            {
                float blink = Mathf.Sin(Time.time * 6f) > 0f ? 2.2f : 0.25f;
                _navBeacon.material.EnableKeyword("_EMISSION");
                _navBeacon.material.SetColor("_EmissionColor", new Color(0.25f, 1f, 0.55f) * blink);
            }
        }

        private static GameObject CreatePart(PrimitiveType kind, string name, Transform parent, Vector3 localPos, Vector3 scale, Color col, float emissive = 0f)
        {
            var go = GameObject.CreatePrimitive(kind);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            if (r != null)
            {
                var mat = new Material(Shader.Find("Standard"));
                mat.color = col;
                mat.SetFloat("_Glossiness", 0.55f);
                if (emissive > 0.01f)
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", col * emissive);
                }
                r.sharedMaterial = mat;
            }
            return go;
        }

        private static void DestroyCollider(GameObject go)
        {
            var c = go.GetComponent<Collider>();
            if (c != null) Destroy(c);
        }
    }
}
